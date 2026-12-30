namespace MDCrate.Services;

public class MarkdownNotes
{
    public string Root { get; }

    public MarkdownNotes(IConfiguration config)
    {
        var configured = config["Notes:StoragePath"];
        if (string.IsNullOrWhiteSpace(configured))
            throw new InvalidOperationException("Set Notes:StoragePath to the folder where notes should be saved.");

        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configured));
        Directory.CreateDirectory(Root);
    }

    // Only the file name goes in the database, so the folder can move.
    public string FileNameForId(int noteId) => $"note-{noteId:D6}.md";

    // GetFileName drops any folder part. That blocks path traversal and also
    // handles older rows that stored a full path.
    public string FullPath(string fileName) =>
        Path.Combine(Root, Path.GetFileName(fileName));

    public async Task<string> ReadAsync(string path, CancellationToken ct = default) =>
        await File.ReadAllTextAsync(path, ct);

    // Write to a temp file, then swap it in, so an interrupted save
    // can't leave a half-written note.
    public async Task WriteAsync(string path, string content, CancellationToken ct = default)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temp, content, ct);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
