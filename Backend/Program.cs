using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MDCrate.DataModels.Data;
using MDCrate.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));


builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

builder.Services
    .AddIdentityCore<IdentityUser>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    options.LoginPath = "/api/auth/login";
});

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 10;
    options.Password.RequireNonAlphanumeric = false;
});

builder.Services.AddAntiforgery();
builder.Services.AddAuthorization();

builder.Services.AddSingleton<MarkdownNotes>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    var config = app.Configuration;

    if (!await userManager.Users.AnyAsync())
    {
        var username = config["Notes:AdminUsername"];
        var password = config["Notes:AdminPassword"];

        if (!string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password))
        {
            var admin = new IdentityUser { UserName = username, Email = $"{username}@localhost" };
            var result = await userManager.CreateAsync(admin, password);
            if (result.Succeeded)
                app.Logger.LogInformation("Created first-run admin account '{Username}'.", username);
            else
                app.Logger.LogError("First-run admin creation failed: {Errors}",
                    string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        else
        {
            app.Logger.LogWarning("No users exist and Notes:AdminUsername/Password are not set. " +
                                  "Set them (user-secrets or env vars) and restart to create the admin.");
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

var clientPath = Path.Combine(app.Environment.ContentRootPath, "client", "dist");
if (!app.Environment.IsDevelopment() && Directory.Exists(clientPath))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (!app.Environment.IsDevelopment() && Directory.Exists(clientPath))
{
    app.MapFallback("/api/{*path}", (string path) =>
    {
        app.Logger.LogWarning("Unknown API endpoint: /api/{Path}", path);
        return Results.NotFound(new { message = $"Unknown endpoint: /api/{path}" });
    });

    app.MapFallback(context =>
    {
        context.Response.Redirect("/index.html");
        return Task.CompletedTask;
    });
}

app.Run();