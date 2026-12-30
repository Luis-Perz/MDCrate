using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MDCrate.DataModels.Data;
using MDCrate.DataModels.Models;
using MDCrate.Services;

namespace MDCrate.Controllers;

[ApiController]
[Authorize]
[Route("api/images")]
public class ImagesController(AppDbContext db, ImageStore images, UserManager<IdentityUser> users) : ControllerBase
{
    public record ImageResponse(string Path);

    private string CurrentUserId => users.GetUserId(User)!;

    // POST /api/images — returns the path to use in the note's Markdown
    [HttpPost]
    [EnableRateLimiting("upload-image")]
    [RequestSizeLimit(ImageStore.MaxBytes + 1024 * 1024)] // room for the form around the file
    public async Task<ActionResult<ImageResponse>> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length > ImageStore.MaxBytes)
            return BadRequest(new { errors = new[] { "Images can be up to 20 MB." } });

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        var extension = ImageStore.DetectExtension(bytes);
        if (extension is null)
            return BadRequest(new { errors = new[] { "Only JPEG, PNG, GIF and WebP images can be added." } });

        var image = new NoteImage
        {
            OwnerId = CurrentUserId,
            FileName = ImageStore.NewFileName(extension),
            Created = DateTime.UtcNow,
        };
        var path = images.FullPath(image.FileName);

        try
        {
            await System.IO.File.WriteAllBytesAsync(path, bytes, ct);
            db.Images.Add(image);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            System.IO.File.Delete(path);
            throw;
        }

        return new ImageResponse($"images/{image.FileName}");
    }

    // GET /api/images/{name} — only for the user who uploaded it
    [HttpGet("{name}")]
    public async Task<IActionResult> Get(string name, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var image = await db.Images.AsNoTracking()
            .FirstOrDefaultAsync(i => i.FileName == name && i.OwnerId == userId, ct);
        if (image is null) return NotFound();

        var path = images.FullPath(image.FileName);
        if (!System.IO.File.Exists(path)) return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, ImageStore.ContentType(image.FileName));
    }
}
