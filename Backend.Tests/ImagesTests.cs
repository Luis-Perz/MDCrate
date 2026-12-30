using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;

namespace MDCrate.Tests;

public class ImagesTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    [Fact]
    public async Task An_uploaded_image_can_be_viewed_by_its_owner_only()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var bob = await app.RegisterAsync("bob");

        var path = await UploadAsync(admin, Png);
        var mine = await admin.Http.GetAsync($"/api/{path}");
        var bobs = await bob.Http.GetAsync($"/api/{path}");
        var signedOut = await app.CreateClient().GetAsync($"/api/{path}");

        Assert.Equal("image/png", mine.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await mine.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, bobs.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    [Fact]
    public async Task Files_that_only_claim_to_be_images_are_rejected()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();

        var html = await PostAsync(admin, Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
        var svg = await PostAsync(admin, Encoding.UTF8.GetBytes("<svg onload='alert(1)'/>"));
        var empty = await PostAsync(admin, []);

        Assert.Equal(HttpStatusCode.BadRequest, html.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Empty(Directory.GetFiles(ImagesFolder(app)));
    }

    [Fact]
    public async Task Deleting_a_note_deletes_its_images_unless_another_note_uses_them()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var shared = await UploadAsync(admin, Png);
        var single = await UploadAsync(admin, Png);
        var first = await admin.CreateNoteAsync("First", $"![a]({shared}) ![b]({single})");
        var second = await admin.CreateNoteAsync("Second", $"![a]({shared})");

        (await admin.Http.DeleteAsync($"/api/notes/{first}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync($"/api/{single}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.Http.GetAsync($"/api/{shared}")).StatusCode);

        (await admin.Http.DeleteAsync($"/api/notes/{second}")).EnsureSuccessStatusCode();
        Assert.Empty(Directory.GetFiles(ImagesFolder(app)));
    }

    [Fact]
    public async Task Linking_to_someone_elses_image_cannot_delete_it()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        var bob = await app.RegisterAsync("bob");
        var path = await UploadAsync(admin, Png);
        var bobsNote = await bob.CreateNoteAsync("Sneaky", $"![x]({path})");

        (await bob.Http.DeleteAsync($"/api/notes/{bobsNote}")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await admin.Http.GetAsync($"/api/{path}")).StatusCode);
    }

    private static string ImagesFolder(TestApp app) => Path.Combine(app.NotesFolder, "images");

    private static async Task<HttpResponseMessage> PostAsync(ApiClient api, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { file, "file", "photo.png" } };
        return await api.Http.PostAsync("/api/images", form);
    }

    private static async Task<string> UploadAsync(ApiClient api, byte[] bytes)
    {
        var response = await PostAsync(api, bytes);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ImageDto>())!.Path;
    }

    private record ImageDto(string Path);
}
