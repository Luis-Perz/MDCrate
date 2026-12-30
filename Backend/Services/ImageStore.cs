using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MDCrate.Services;

/// <summary>
/// Saves note images in an "images" folder next to the .md files. Notes link to
/// them as images/&lt;name&gt;, so the links also work in other Markdown apps.
/// </summary>
public partial class ImageStore
{
    public const int MaxBytes = 20 * 1024 * 1024;

    private readonly string _folder;

    public ImageStore(MarkdownNotes notes)
    {
        _folder = Path.Combine(notes.Root, "images");
        Directory.CreateDirectory(_folder);
    }

    // GetFileName drops any folder part, which blocks path traversal.
    public string FullPath(string fileName) => Path.Combine(_folder, Path.GetFileName(fileName));

    // Random, so names can't be guessed and uploads never overwrite each other.
    public static string NewFileName(string extension) =>
        Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)) + extension;

    // Go by the file's first bytes, not its name or the type the browser claims.
    // SVG is left out on purpose, because it can contain scripts.
    public static string? DetectExtension(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith<byte>([0xFF, 0xD8, 0xFF])) return ".jpg";
        if (bytes.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ".png";
        if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)) return ".gif";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    public static string ContentType(string fileName) => Path.GetExtension(fileName) switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        _ => "application/octet-stream",
    };

    /// <summary>The names of the uploaded images that a note links to.</summary>
    public static HashSet<string> FindLinks(string markdown) =>
        ImageLink().Matches(markdown).Select(m => m.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"images/([0-9a-f]{16}\.(?:jpg|png|gif|webp))")]
    private static partial Regex ImageLink();
}
