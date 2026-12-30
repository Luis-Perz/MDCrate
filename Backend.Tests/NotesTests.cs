using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MDCrate.Tests;

public class NotesTests
{
    [Fact]
    public async Task Signed_out_visitors_cannot_list_notes()
    {
        using var app = new TestApp();

        var response = await app.CreateClient().GetAsync("/api/notes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Users_cannot_reach_each_others_notes()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var bob = await app.RegisterAsync("bob");
        var id = await admin.CreateNoteAsync("Private", "secret", null, "work");

        var responses = new[]
        {
            await bob.Http.GetAsync($"/api/notes/{id}"),
            await bob.Http.GetAsync($"/api/notes/{id}/content"),
            await bob.Http.PutAsJsonAsync($"/api/notes/{id}", new { content = "hacked" }),
            await bob.Http.DeleteAsync($"/api/notes/{id}"),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty(await bob.ListAsync());
        Assert.Equal("[]", await bob.Http.GetStringAsync("/api/notes/tags"));
        Assert.Equal("secret", (await admin.GetNoteAsync(id)).Content);
    }

    [Fact]
    public async Task Notes_are_saved_as_markdown_files_and_removed_on_delete()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();

        var id = await admin.CreateNoteAsync("Shopping", "# Milk");
        var file = Assert.Single(Directory.GetFiles(app.NotesFolder));
        Assert.Equal("# Milk", await File.ReadAllTextAsync(file));

        (await admin.Http.DeleteAsync($"/api/notes/{id}")).EnsureSuccessStatusCode();
        Assert.Empty(Directory.GetFiles(app.NotesFolder));
    }

    [Fact]
    public async Task A_missing_file_is_an_error_not_an_empty_note()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var id = await admin.CreateNoteAsync("Lost");
        File.Delete(Directory.GetFiles(app.NotesFolder).Single());

        var response = await admin.Http.GetAsync($"/api/notes/{id}/content");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task Search_ignores_capitals_and_treats_wildcards_as_text()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        await admin.CreateNoteAsync("Docker setup", description: "100% done");
        await admin.CreateNoteAsync("Groceries");

        Assert.Equal("Docker setup", Assert.Single(await admin.ListAsync("?q=docker")).Title);
        Assert.Equal("Docker setup", Assert.Single(await admin.ListAsync("?q=%25")).Title);
    }

    [Fact]
    public async Task Tags_that_differ_only_by_capitals_are_the_same_tag()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        await admin.CreateNoteAsync("One", tags: ["Work", "work "]);
        await admin.CreateNoteAsync("Two", tags: "WORK");

        var notes = await admin.ListAsync("?tag=work");

        Assert.Equal(2, notes.Count);
        Assert.All(notes, n => Assert.Equal("work", Assert.Single(n.Tags)));
    }

    [Fact]
    public async Task A_description_can_be_cleared()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var id = await admin.CreateNoteAsync("Note", description: "old");

        (await admin.Http.PutAsJsonAsync($"/api/notes/{id}", new { description = "" }))
            .EnsureSuccessStatusCode();

        Assert.Equal("", (await admin.GetNoteAsync(id)).Description);
    }

    [Fact]
    public async Task A_title_is_required()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();

        var response = await admin.Http.PostAsJsonAsync("/api/notes", new { title = "", content = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
