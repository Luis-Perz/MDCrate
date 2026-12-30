namespace MDCrate.DataModels.Models;
using System.ComponentModel.DataAnnotations;

public class Note
{
    public int Id { get; set; }

    [MaxLength(128)]
    public required string OwnerId { get; set; }

    [MaxLength(256)]
    public required string Title { get; set; }

    [MaxLength(512)]
    public required string FileName { get; set; }

    [MaxLength(2048)]
    public string? Description { get; set; }

    public DateTime Created { get; set; }
    public DateTime Modified { get; set; }
    public List<NoteTag> Tags { get; set; } = new();
}
/// <summary>Records who uploaded an image, so only they can see it.</summary>
public class NoteImage
{
    public int Id { get; set; }

    [MaxLength(128)]
    public required string OwnerId { get; set; }

    [MaxLength(64)]
    public required string FileName { get; set; }

    public DateTime Created { get; set; }
}

public class NoteTag
{
    public int NoteId { get; set; }
    public Note? Note { get; set; }
    public int TagId { get; set; }
    public Tag? Tag { get; set; }
}

public class Tag
{
    public int Id { get; set; }
    [MaxLength(128)]
    public required string Name { get; set; }
    public List<NoteTag> NoteTags { get; set; } = [];
}