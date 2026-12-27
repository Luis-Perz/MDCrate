using Microsoft.EntityFrameworkCore;
using MDCrate.DataModels.Models;

namespace MDCrate.DataModels.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<NoteTag> NoteTags => Set<NoteTag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Note 1→N NoteTag: deleting a note deletes its tag assignments
        modelBuilder.Entity<Note>()
            .HasMany(n => n.Tags)
            .WithOne(nt => nt.Note)
            .HasForeignKey(nt => nt.NoteId)
            .OnDelete(DeleteBehavior.Cascade);

        // Tag 1→N NoteTag: deleting a tag removes it from all notes
        modelBuilder.Entity<Tag>()
            .HasMany(t => t.NoteTags)
            .WithOne(nt => nt.Tag)
            .HasForeignKey(nt => nt.TagId)
            .OnDelete(DeleteBehavior.Cascade);

        // Composite primary key: (NoteId, TagId) — a tag can't be
        // attached to the same note twice, enforced by the database
        modelBuilder.Entity<NoteTag>()
            .HasKey(nt => new { nt.NoteId, nt.TagId });

        // Tag names are unique, e.g. you can't have two tags called "work"
        modelBuilder.Entity<Tag>()
            .HasIndex(t => t.Name)
            .IsUnique();

        // Your security boundary is per-user filtering by OwnerId,
        // so index it — every query will filter on this column
        modelBuilder.Entity<Note>()
            .HasIndex(n => n.OwnerId);
    }
}