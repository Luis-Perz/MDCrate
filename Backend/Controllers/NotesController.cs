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
    private readonly ImageStore _images;
    private readonly UserManager<IdentityUser> _users;

    public NotesController(AppDbContext db, MarkdownNotes storage, ImageStore images, UserManager<IdentityUser> users)
    {
        _db = db;
        _storage = storage;
        _images = images;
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

        // 6.3: the tag filter was case-sensitive, so "?tag=work" missed notes
        // tagged "Work". Match on the name's lowercase form instead — that's
        // plain SQL (LOWER(name) = LOWER(@tag)), so it still translates to the
        // database, and no schema change or migration is needed.
        if (!string.IsNullOrWhiteSpace(tag))
        {
            var tagLower = tag.Trim().ToLowerInvariant();
            query = query.Where(n => n.Tags.Any(nt => nt.Tag != null && nt.Tag.Name.ToLower() == tagLower));
        }

        // LIKE ignores case for A-Z on SQLite; Contains() does not.
        if (!string.IsNullOrWhiteSpace(q))
        {
            var escaped = q.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            query = query.Where(n =>
                EF.Functions.Like(n.Title, pattern, "\\") ||
                (n.Description != null && EF.Functions.Like(n.Description, pattern, "\\")));
        }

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

        // Report a missing file. Showing it as empty risks someone saving over it.
        var path = _storage.FullPath(note.FileName);
        if (!System.IO.File.Exists(path))
            return Problem("This note's file is missing from the storage folder.", statusCode: 500);

        var content = await _storage.ReadAsync(path, ct);

        return new NoteContentResponse(note.Id, note.Title, note.Description,
            note.Created, note.Modified,
            note.Tags.Where(nt => nt.Tag != null).Select(nt => nt.Tag!.Name).ToList(), content);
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

            note.FileName = _storage.FileNameForId(note.Id);
            await _storage.WriteAsync(_storage.FullPath(note.FileName), request.Content, ct);

            await ApplyTagsAsync(note, request.Tags, ct);
            await _db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
        }
        catch
        {
            // Not ct: cleanup has to run even if the browser disconnected.
            await transaction.RollbackAsync(CancellationToken.None);
            // Rollback removed the DB row; remove the file if it was written.
            _storage.Delete(_storage.FullPath(note.FileName));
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
            await _storage.WriteAsync(_storage.FullPath(note.FileName), request.Content, ct);

        if (request.Tags is not null)
            await ApplyTagsAsync(note, request.Tags, ct);

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // DELETE /api/notes/{id} — removes DB row (cascades tag links), the .md file
    // and any images only this note used
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var note = await FindOwned(id, ct);
        if (note is null) return NotFound();

        var path = _storage.FullPath(note.FileName);
        var links = System.IO.File.Exists(path)
            ? ImageStore.FindLinks(await _storage.ReadAsync(path, ct))
            : [];

        // Row first: if the database fails, the note is still intact.
        _db.Notes.Remove(note);
        await _db.SaveChangesAsync(ct);
        _storage.Delete(path);

        await DeleteUnusedImagesAsync(links);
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
            .Where(t => t.NoteTags.Any(nt => nt.Note!.OwnerId == userId))
            .OrderBy(t => t.Name)
            .Select(t => new TagResponse(
                t.Id,
                t.Name,
                t.NoteTags.Count(nt => nt.Note!.OwnerId == userId)))
            .ToListAsync(ct);
        return tags;
    }

    // --- helpers ---

    private async Task<Note?> FindOwned(int id, CancellationToken ct) =>
        await _db.Notes
            .Include(n => n.Tags).ThenInclude(nt => nt.Tag)
            .FirstOrDefaultAsync(n => n.Id == id && n.OwnerId == CurrentUserId, ct);

    // Delete these images, except any that the user's other notes still link to.
    private async Task DeleteUnusedImagesAsync(HashSet<string> names)
    {
        if (names.Count == 0) return;

        var userId = CurrentUserId;
        var otherNotes = await _db.Notes.Where(n => n.OwnerId == userId).Select(n => n.FileName).ToListAsync();
        foreach (var fileName in otherNotes)
        {
            var path = _storage.FullPath(fileName);
            if (!System.IO.File.Exists(path)) return; // can't tell what it uses, so keep everything
            names.ExceptWith(ImageStore.FindLinks(await _storage.ReadAsync(path)));
        }

        var unused = await _db.Images.Where(i => i.OwnerId == userId && names.Contains(i.FileName)).ToListAsync();
        _db.Images.RemoveRange(unused);
        await _db.SaveChangesAsync();
        foreach (var image in unused)
            System.IO.File.Delete(_images.FullPath(image.FileName));
    }

    // Replace the note's tag set with the given names, creating missing tags.
    //
    // 6.4: casing is normalized here. Before, "Work" and "work" each became a
    // distinct row (the unique index is case-sensitive), so the same tag could
    // show up twice in the sidebar. Now names are trimmed and lower-cased on
    // the way in — both the lookup for existing tags and the name of any new
    // tag — so only one spelling ("work") is ever stored.
    private async Task ApplyTagsAsync(Note note, string[]? tagNames, CancellationToken ct)
    {
        if (tagNames is null) return;

        // 6.4: normalize casing first, then dedup. Before this, dedup ran with
        // OrdinalIgnoreCase, so only ONE of "Work"/"work" made it through — but
        // which one was kept depended on input order, and the stored row kept
        // the caller's casing. Two different spellings still became two rows.
        var normalized = tagNames
            .Select(t => t.Trim().ToLowerInvariant())
            .Where(t => t.Length > 0)
            .Distinct()
            .ToArray();

        if (normalized.Length == 0)
        {
            note.Tags.Clear();
            return;
        }

        var existing = _db.Tags.Where(t => normalized.Contains(t.Name));
        var found = await existing.ToListAsync(ct);

        foreach (var name in normalized)
        {
            if (found.Any(t => t.Name == name)) continue;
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
            n.Tags.Where(nt => nt.Tag != null).Select(nt => nt.Tag!.Name).ToList());
}