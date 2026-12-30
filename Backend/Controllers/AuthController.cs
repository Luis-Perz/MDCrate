using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace MDCrate.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IConfiguration _config;

    public AuthController(SignInManager<IdentityUser> signInManager,
        UserManager<IdentityUser> userManager,
        IConfiguration config)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _config = config;
    }

    public record LoginRequest([Required][StringLength(128, MinimumLength = 1)] string Username,
        [Required][StringLength(128, MinimumLength = 1)] string Password);

    public record RegisterRequest([Required][StringLength(128, MinimumLength = 1)] string Username,
        [Required][StringLength(128, MinimumLength = 1)] string Password);

    public record ChangePasswordRequest(
        [Required][StringLength(128, MinimumLength = 1)] string CurrentPassword,
        [Required][StringLength(128, MinimumLength = 1)] string NewPassword);

    public record ResetPasswordRequest(
        [Required][StringLength(128, MinimumLength = 1)] string Username,
        [Required][StringLength(128, MinimumLength = 1)] string NewPassword);

    //POST
    [HttpPost("login")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        // Ignore leading/trailing whitespace so "admin" and "admin " are the same account.
        var username = request.Username?.Trim();
        if (string.IsNullOrEmpty(username))
            return Unauthorized();

        var user = await _userManager.FindByNameAsync(username);
        if (user is null) return Unauthorized("Invalid username or password.");

        var result = await _signInManager.PasswordSignInAsync(
            user, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
            return Ok(new { message = "Signed in", isAdmin = await _userManager.IsInRoleAsync(user, "Admin") });

        if (result.IsLockedOut)
            return Unauthorized("Account temporarily locked. Try again later.");

        return Unauthorized("Invalid username or password.");
    }

    //POST
    [HttpPost("register")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        // 4.2: registration is off unless explicitly enabled.
        if (!_config.GetValue("Notes:AllowRegistration", false))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { errors = new[] { "Registration is turned off." } });

        var username = request.Username?.Trim();
        if (string.IsNullOrEmpty(username))
            return BadRequest(new { errors = new[] { "Username is required." } });

        // If the first-run admin exists, don't let anyone else create it or a
        // name that differs only by case ("Admin" vs "admin").
        if (AdminUsername is not null &&
            username.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { errors = new[] { "That username is taken." } });
        }

        var existing = await _userManager.FindByNameAsync(username);
        if (existing is not null)
            return BadRequest(new { errors = new[] { "That username is taken." } });

        var user = new IdentityUser { UserName = username };
        var result = await _userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToArray() });

        // Sign the new user in straight away.
        await _signInManager.SignInAsync(user, isPersistent: false);

        return Ok(new { message = "Account created", isAdmin = false });
    }

    // Lets the frontend know whether to show the "Create an account" button.
    // No rate limit: sharing the login limit would use up login attempts.
    [HttpGet("registration-status")]
    [AllowAnonymous]
    public IActionResult RegistrationStatus()
    {
        return Ok(new { allowed = _config.GetValue("Notes:AllowRegistration", false) });
    }

    // No CSRF check, so logging out still works after the session has ended.
    [HttpPost("logout")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Ok(new { message = "Signed Out" });
    }

    // GET
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            username = _userManager.GetUserName(User),
            isAdmin = User.IsInRole("Admin"),
        });
    }

    // POST /api/auth/change-password — the signed-in user changes their own password
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        var result = await _userManager.ChangePasswordAsync(
            user, request.CurrentPassword, request.NewPassword);

        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToArray() });

        // 2.5: changing the password invalidates the current session by default;
        // refresh the sign-in cookie so the user stays signed in.
        await _signInManager.RefreshSignInAsync(user);

        return Ok(new { message = "Password changed" });
    }

    // GET /api/auth/users — admin only; list non-admin accounts
    [Authorize(Roles = "Admin")]
    [HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        var adminIds = (await _userManager.GetUsersInRoleAsync("Admin")).Select(u => u.Id).ToList();

        var users = await _userManager.Users
            .Where(u => !adminIds.Contains(u.Id))
            .OrderBy(u => u.UserName)
            .Select(u => new { username = u.UserName })
            .ToListAsync();

        return Ok(users);
    }

    // POST /api/auth/users/reset-password — admin only; set a new password for another account
    [Authorize(Roles = "Admin")]
    [HttpPost("users/reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var user = await _userManager.FindByNameAsync(request.Username);
        if (user is null)
            return NotFound(new { errors = new[] { "User not found." } });

        if (await _userManager.IsInRoleAsync(user, "Admin"))
            return BadRequest(new { errors = new[] { "Admins must use 'Change password'." } });

        // Generate a real reset token (no email needed) and use it to set the new password.
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);

        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToArray() });

        // Clear any lockout so the user can sign in with the new password right away.
        await _userManager.SetLockoutEndDateAsync(user, null);

        return Ok(new { message = $"Password reset for {user.UserName}" });
    }

    // --- helpers ---

    private string? AdminUsername => _config["Notes:AdminUsername"];
}