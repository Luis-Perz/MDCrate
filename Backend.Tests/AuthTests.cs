using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MDCrate.Tests;

public class AuthTests
{
    [Fact]
    public async Task Admin_can_sign_in()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();

        var me = await admin.Http.GetFromJsonAsync<MeDto>("/api/auth/me");

        Assert.Equal(TestApp.AdminName, me!.Username);
        Assert.True(me.IsAdmin);
    }

    [Fact]
    public async Task Failed_login_does_not_reveal_whether_the_username_exists()
    {
        using var app = new TestApp();
        var http = app.CreateClient();

        var wrongPassword = await http.PostAsJsonAsync("/api/auth/login",
            new { username = TestApp.AdminName, password = "wrong" });
        var unknownUser = await http.PostAsJsonAsync("/api/auth/login",
            new { username = "nobody", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal(await wrongPassword.Content.ReadAsStringAsync(),
            await unknownUser.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Requests_without_a_csrf_token_are_rejected()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        admin.ForgetCsrfToken();

        var response = await admin.Http.PostAsJsonAsync("/api/notes",
            new { title = "Forged", content = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await admin.ListAsync());
    }

    [Fact]
    public async Task Logging_out_works_without_a_csrf_token()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();
        admin.ForgetCsrfToken();

        var logout = await admin.Http.PostAsync("/api/auth/logout", null);
        var me = await admin.Http.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Changing_your_password_keeps_you_signed_in()
    {
        using var app = new TestApp();
        var admin = await app.SignInAsync();

        var change = await admin.Http.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = TestApp.Password, newPassword = "NewPassw0rd" });
        var me = await admin.Http.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Regular_users_cannot_use_admin_endpoints()
    {
        using var app = new TestApp();
        var bob = await app.RegisterAsync("bob");

        var list = await bob.Http.GetAsync("/api/auth/users");
        var reset = await bob.Http.PostAsJsonAsync("/api/auth/users/reset-password",
            new { username = TestApp.AdminName, newPassword = "Hijacked123" });

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reset.StatusCode);
    }

    [Fact]
    public async Task Registration_can_be_turned_off()
    {
        using var app = new TestApp(allowRegistration: false);

        var response = await app.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { username = "bob", password = TestApp.Password });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private record MeDto(string Username, bool IsAdmin);
}
