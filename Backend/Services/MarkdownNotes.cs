namespace MDCrate.Services;
public class MarkdownNotes
{
    public string Root { get; }

    public MarkdownNotes(IConfiguration config)
    {
        var configured = config["Notes:StoragePath"];
        Root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "notes")
            : configured);
        Directory.CreateDirectory(Root);
    }
    public string PathForId(int noteId) =>
        Path.Combine(Root, $"note-{noteId:D6}.md");

    public string? SafePath(string userSuppliedPath)
    {
        var full = Path.GetFullPath(Path.Combine(Root, userSuppliedPath));
        return full.StartsWith(Root + Path.DirectorySeparatorChar) ? full : null;
    }

    public async Task<string> ReadAsync(string path, CancellationToken ct = default) =>
        await File.ReadAllTextAsync(path, ct);

    public async Task WriteAsync(string path, string content, CancellationToken ct = default) =>
        await File.WriteAllTextAsync(path, content, ct);

    public void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}