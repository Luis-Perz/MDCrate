using System.ComponentModel.DataAnnotations;

namespace MDCrate.DTOs;

public record CreateNoteRequest(
    [Required, MaxLength(256)] string Title,
    [MaxLength(2048)] string? Description,
    [MaxLength(500_000)] string Content,
    [MaxLength(64)] string[]? Tags);

public record UpdateNoteRequest(
    [MinLength(1), MaxLength(256)] string? Title,
    [MaxLength(2048)] string? Description,
    [MaxLength(500_000)] string? Content,
    [MaxLength(64)] string[]? Tags);
public record NoteResponse(
    int Id,
    string Title,
    string? Description,
    DateTime Created,
    DateTime Modified,
    List<string> Tags);

public record NoteContentResponse(
    int Id,
    string Title,
    string? Description,
    DateTime Created,
    DateTime Modified,
    List<string> Tags,
    string Content);

public record TagResponse(int Id, string Name, int Count);