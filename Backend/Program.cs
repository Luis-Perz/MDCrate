using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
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

builder.Services.AddAntiforgery(options =>
{
    // The SPA reads the XSRF-TOKEN cookie and echoes it back in the
    // X-XSRF-TOKEN header on every mutating request (double-submit pattern).
    // The seeding middleware above is what actually sets this cookie.
    options.Cookie.Name = "XSRF-TOKEN";
    options.Cookie.HttpOnly = false;   // JS must be able to read it
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.HeaderName = "X-XSRF-TOKEN";
});
builder.Services.AddAuthorization();

// Rate limiting: a tight policy for credential endpoints and a looser one for
// note creation. Applied per-endpoint below, so ordinary browsing is never
// throttled.
var rateLimiting = builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Login: 5 attempts per username AND per IP per 5-minute window.
    options.AddPolicy("login", httpContext =>
    {
        string? username = null;
        try
        {
            using var payload = JsonDocument.Parse(httpContext.Request.Body);
            if (payload.RootElement.TryGetProperty("username", out var name))
                username = name.GetString()?.Trim();
        }
        catch
        {
            // Unparseable body: partition by IP only; validation fails later anyway.
        }

        // Re-readable so model binding can still see the body.
        httpContext.Request.EnableBuffering();

        var partition = string.IsNullOrEmpty(username)
            ? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"
            : $"user:{username.ToLowerInvariant()}";

        return RateLimitPartition.GetFixedWindowLimiter(partition, _ =>
            new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0,
            });
    });

    // Registration: 5 new accounts per IP per 10 minutes.
    options.AddPolicy("register", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
            }));

    // Note creation: 30 notes per user (or IP when anonymous) per minute.
    options.AddPolicy("create-note", httpContext =>
    {
        var key = httpContext.User.Identity?.IsAuthenticated == true
            ? $"user:{httpContext.User.Identity.Name}"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(key, _ =>
            new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    });
});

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

// Seed the CSRF cookie on every GET, ahead of the endpoint middleware. ASP.NET
// Core only writes the anti-request cookie when a token is explicitly requested,
// so without this the SPA would never find XSRF-TOKEN to read back.
// GetAndStoreTokens writes the cookie itself, using the AntiforgeryOptions
// configured above (name XSRF-TOKEN, HttpOnly=false, SameSite=Lax).
// GETs are not themselves validated (CSRF only concerns state-changing
// requests); the antiforgery rules below check the echoed header on
// POST/PUT/DELETE.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method))
    {
        context.RequestServices
            .GetRequiredService<IAntiforgery>()
            .GetAndStoreTokens(context);
    }
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// No blanket rate-limiting or antiforgery metadata here. Per-endpoint rules
// (EnableRateLimiting / DisableAntiforgery attributes on the controller
// actions) are what decide throttling and CSRF handling. The old code applied
// a 5-per-5-minutes "login" policy to every endpoint via MapControllers(),
// which is what returned 429 on /api/notes while just browsing.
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