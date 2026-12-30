using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MDCrate.Tests;

/// <summary>
/// Runs the real app in memory with its own database, notes folder and keys in a
/// temp directory, so tests never touch your real data or each other's.
/// </summary>
public sealed class TestApp(bool allowRegistration = true) : WebApplicationFactory<Program>
{
    public const string AdminName = "admin";
    public const string Password = "Passw0rd123";

    private readonly string _root =
        Directory.CreateTempSubdirectory("mdcrate-tests-").FullName;

    public string NotesFolder => Path.Combine(_root, "notes");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection",
            $"Data Source={Path.Combine(_root, "test.db")};Pooling=False");
        builder.UseSetting("Notes:StoragePath", NotesFolder);
        builder.UseSetting("Notes:AdminUsername", AdminName);
        builder.UseSetting("Notes:AdminPassword", Password);
        builder.UseSetting("Notes:AllowRegistration", allowRegistration.ToString());
        builder.UseSetting("DataProtection:KeyPath", Path.Combine(_root, "keys"));
    }

    public async Task<ApiClient> SignInAsync(string username = AdminName)
    {
        var api = new ApiClient(CreateClient());
        var response = await api.Http.PostAsJsonAsync("/api/auth/login",
            new { username, password = Password });
        response.EnsureSuccessStatusCode();
        await api.RefreshCsrfTokenAsync();
        return api;
    }

    public async Task<ApiClient> RegisterAsync(string username)
    {
        var api = new ApiClient(CreateClient());
        var response = await api.Http.PostAsJsonAsync("/api/auth/register",
            new { username, password = Password });
        response.EnsureSuccessStatusCode();
        await api.RefreshCsrfTokenAsync();
        return api;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}

/// <summary>A signed-in browser: keeps cookies and sends the CSRF token.</summary>
public sealed class ApiClient(HttpClient http)
{
    private const string TokenHeader = "X-XSRF-TOKEN";

    public HttpClient Http { get; } = http;

    // Any GET hands out a fresh token in the XSRF-TOKEN cookie, like in the real app.
    public async Task RefreshCsrfTokenAsync()
    {
        var response = await Http.GetAsync("/api/auth/me");
        var cookie = response.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("XSRF-TOKEN="));
        var token = Uri.UnescapeDataString(cookie.Split(';')[0]["XSRF-TOKEN=".Length..]);

        Http.DefaultRequestHeaders.Remove(TokenHeader);
        Http.DefaultRequestHeaders.Add(TokenHeader, token);
    }

    public void ForgetCsrfToken() => Http.DefaultRequestHeaders.Remove(TokenHeader);

    public async Task<int> CreateNoteAsync(string title, string content = "text",
        string? description = null, params string[] tags)
    {
        var response = await Http.PostAsJsonAsync("/api/notes", new { title, description, content, tags });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<NoteDto>())!.Id;
    }

    public async Task<NoteDto> GetNoteAsync(int id) =>
        (await Http.GetFromJsonAsync<NoteDto>($"/api/notes/{id}/content"))!;

    public async Task<List<NoteDto>> ListAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<NoteDto>>($"/api/notes{query}"))!;
}

public record NoteDto(int Id, string Title, string? Description, List<string> Tags, string? Content);
