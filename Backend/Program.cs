using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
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
    .AddRoles<IdentityRole>()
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
    // The middleware after UseAuthentication() is what actually sets this cookie.
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.HeaderName = "X-XSRF-TOKEN";
});
// 4.1: keep the data-protection keys on disk. Without them every restart (or
// container recreation) invalidates all sign-in cookies. The path comes from
// config so it works both inside Docker (/data/keys) and in development.
// Keep this folder private — the keys can be used to forge logins.
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(
        builder.Configuration["DataProtection:KeyPath"] ?? "keys"));

builder.Services.AddAuthorization();

// Rate limiting: a tight policy for credential endpoints and a looser one for
// note creation. Applied per-endpoint below, so ordinary browsing is never
// throttled.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Per IP. Identity's lockout already limits attempts per account.
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0,
            }));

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

builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddOpenApi();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;

    // From 1.3: create or update the database on startup, so a fresh install
    // doesn't crash with "no such table: AspNetUsers".
    await services.GetRequiredService<AppDbContext>().Database.MigrateAsync();

    var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

    if (!await roleManager.RoleExistsAsync("Admin"))
        await roleManager.CreateAsync(new IdentityRole("Admin"));

    if ((await userManager.GetUsersInRoleAsync("Admin")).Count == 0)
    {
        var username = app.Configuration["Notes:AdminUsername"];
        var password = app.Configuration["Notes:AdminPassword"];

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            app.Logger.LogWarning("No admin exists. Set Notes:AdminUsername and Notes:AdminPassword, then restart.");
        }
        else if (await userManager.FindByNameAsync(username) is not null)
        {
            // Never promote an account someone else may have registered.
            app.Logger.LogError("Can't create admin '{Username}': that name is already registered.", username);
        }
        else
        {
            var admin = new IdentityUser { UserName = username, Email = $"{username}@localhost" };
            var result = await userManager.CreateAsync(admin, password);
            if (result.Succeeded)
                result = await userManager.AddToRoleAsync(admin, "Admin");

            if (result.Succeeded)
                app.Logger.LogInformation("Created admin account '{Username}'.", username);
            else
                app.Logger.LogError("Admin creation failed: {Errors}",
                    string.Join("; ", result.Errors.Select(e => e.Description)));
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
    var clientFiles = new PhysicalFileProvider(clientPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = clientFiles });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = clientFiles });
}

app.UseAuthentication();

// Seed the CSRF cookie on every GET. The token is tied to the signed-in user,
// so this runs after UseAuthentication(). The SPA reads the cookie and echoes
// it back in the X-XSRF-TOKEN header on mutating requests.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method))
    {
        var tokens = context.RequestServices
            .GetRequiredService<IAntiforgery>()
            .GetAndStoreTokens(context);

        context.Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!,
            new CookieOptions { HttpOnly = false, SameSite = SameSiteMode.Lax });
    }
    await next();
});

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

    app.MapFallbackToFile("index.html", new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(clientPath)
    });
}

app.Run();