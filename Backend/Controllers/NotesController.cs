using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MDCrate.DataModels.Data;
using MDCrate.DataModels.Models;
using MDCrate.DTOs;
using MDCrate.Services;

namespace MDCrate.Controllers;

[ApiController]
[Authorize]
[Route("api/notes")]
public class NotesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly MarkdownNotes _storage;
    private readonly UserManager<IdentityUser> _users;

    public NotesController(AppDbContext db, MarkdownNotes storage, UserManager<IdentityUser> users)
    {
        _db = db;
        _storage = storage;
        _users = users;
    }


    private string CurrentUserId => _users.GetUserId(User)!;
    
    [HttpGet]
    public async Task<ActionResult<List<NoteResponse>>> List(
        [FromQuery] string? tag, [FromQuery] string? q, CancellationToken ct)
    {
        var userId = CurrentUserId;

        var query = _db.Notes
            .Where(n => n.OwnerId == userId)
            .Include(n => n.Tags).ThenInclude(nt => nt.Tag)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(tag))
            query = query.Where(n => n.Tags.Any(nt => nt.Tag != null && nt.Tag.Name == tag));

        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(n =>
                n.Title.Contains(q) ||
                (n.Description != null && n.Description.Contains(q)));

        var notes = await query
            .OrderByDescending(n => n.Modified)
            .Select(n => ToResponse(n))
            .ToListAsync(ct);

        return notes;
    }
    
    [HttpGet("{id:int}")]
    public async Task<ActionResult<NoteResponse>> Get(int id, CancellationToken ct)
    {
        var note = await FindOwned(id, ct);
        if (note is null) return NotFound();
        return ToResponse(note);
    }

    [HttpGet("{id:int}/content")]
    public async Task<ActionResult<NoteContentResponse>> GetContent(int id, CancellationToken ct)
    {
        var note = await FindOwned(id, ct);
        if (note is null) return NotFound();

        var content = "";
        var path = _storage.SafePath(note.FileName);
        if (path is not null && System.IO.File.Exists(path))
            content = await _storage.ReadAsync(path, ct);

        return new NoteContentResponse(note.Id, note.Title, note.Description,
            note.Created, note.Modified, note.Tags.Select(nt => nt.Tag!.Name).ToList(), content);
    }


    [HttpPost]
    [EnableRateLimiting("create-note")]
    public async Task<ActionResult<NoteResponse>> Create(CreateNoteRequest request, CancellationToken ct)
    {
        var note = new Note
        {
            OwnerId = CurrentUserId,
            Title = request.Title,
            Description = request.Description,
            FileName = "pending",
            Created = DateTime.UtcNow,
            Modified = DateTime.UtcNow,
        };

        // Wrap the DB insert and the .md file write in one transaction: if either
        // step fails, the other is undone too, so a "pending" row pointing at a
        // missing file never survives.
        using var transaction = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            _db.Notes.Add(note);
            await _db.SaveChangesAsync(ct); // fills in note.Id

            note.FileName = _storage.PathForId(note.Id);
            await _storage.WriteAsync(note.FileName, request.Content, ct);

            await ApplyTagsAsync(note, request.Tags, ct);
            await _db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            // Rollback removed the DB row; remove the file if it was written.
            var path = _storage.SafePath(note.FileName);
            if (path is not null) _storage.Delete(path);
            throw;
        }

        return CreatedAtAction(nameof(Get), new { id = note.Id }, ToResponse(note));
    }

    // PUT /api/notes/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateNoteRequest request, CancellationToken ct)
    {
        var note = await FindOwned(id, ct);
        if (note is null) return NotFound();

        if (request.Title is not null) note.Title = request.Title;
        if (request.Description is not null) note.Description = request.Description;
        note.Modified = DateTime.UtcNow;

        if (request.Content is not null)
        {
            var path = _storage.SafePath(note.FileName);
            if (path is null) return BadRequest("Note file path is invalid.");
            await _storage.WriteAsync(path, request.Content, ct);
        }

        if (request.Tags is not null)
            await ApplyTagsAsync(note, request.Tags, ct);

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // DELETE /api/notes/{id} — removes DB row (cascades tag links) and the .md file
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var note = await FindOwned(id, ct);
        if (note is null) return NotFound();

        var path = _storage.SafePath(note.FileName);
        if (path is not null) _storage.Delete(path);

        _db.Notes.Remove(note);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // GET /api/notes/count — just the number of notes the user owns, for the sidebar.
    // CountAsync sends a COUNT query instead of loading every note.
    [HttpGet("count")]
    public async Task<ActionResult<int>> Count(CancellationToken ct)
    {
        var userId = CurrentUserId;
        return await _db.Notes.CountAsync(n => n.OwnerId == userId, ct);
    }

    // GET /api/notes/tags — this user's tags with note counts, for the sidebar
    [HttpGet("tags")]
    public async Task<ActionResult<List<TagResponse>>> Tags(CancellationToken ct)
    {
        var userId = CurrentUserId;
        var tags = await _db.Tags
            .Where(t => t.NoteTags.Any(nt => nt.Note.OwnerId == userId))
            .OrderBy(t => t.Name)
            .Select(t => new TagResponse(
                t.Id,
                t.Name,
                t.NoteTags.Count(nt => nt.Note.OwnerId == userId)))
            .ToListAsync(ct);
        return tags;
    }

    // --- helpers ---

    private async Task<Note?> FindOwned(int id, CancellationToken ct) =>
        await _db.Notes
            .Include(n => n.Tags).ThenInclude(nt => nt.Tag)
            .FirstOrDefaultAsync(n => n.Id == id && n.OwnerId == CurrentUserId, ct);

    // Replace the note's tag set with the given names, creating missing tags.
    private async Task ApplyTagsAsync(Note note, string[]? tagNames, CancellationToken ct)
    {
        if (tagNames is null) return;

        var existing = _db.Tags.Where(t => tagNames.Contains(t.Name));
        var found = await existing.ToListAsync(ct);

        foreach (var name in tagNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (found.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            var tag = new Tag { Name = name };
            _db.Tags.Add(tag);
            found.Add(tag);
        }

        note.Tags.Clear();
        foreach (var tag in found)
            note.Tags.Add(new NoteTag { Tag = tag });
    }

    private static NoteResponse ToResponse(Note n) =>
        new(n.Id, n.Title, n.Description, n.Created, n.Modified,
            n.Tags.Select(nt => nt.Tag!.Name).ToList());
}