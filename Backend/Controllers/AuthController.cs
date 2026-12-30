using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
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

        var user = await _userManager.FindByNameAsync(username);
        if (user is null)
            return Unauthorized();

        var result = await _signInManager.PasswordSignInAsync(
            user, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
            return Ok(new { message = "Signed in", isAdmin = IsConfiguredAdmin(user.UserName) });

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
        var username = request.Username?.Trim();

        // If the first-run admin exists, don't let anyone else create it or a
        // name that differs only by case ("Admin" vs "admin").
        if (AdminUsername is not null &&
            username?.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase) == true)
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

    [HttpPost("logout")]
    [AllowAnonymous]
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
            isAdmin = IsConfiguredAdmin(_userManager.GetUserName(User)),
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

        return Ok(new { message = "Password changed" });
    }

    // GET /api/auth/users — admin only; list non-admin accounts
    [Authorize]
    [HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        if (!IsAdmin(User))
            return Forbid();

        var adminUsername = AdminUsername;

        var users = await _userManager.Users
            .Where(u => u.UserName != adminUsername)
            .OrderBy(u => u.UserName)
            .Select(u => new { username = u.UserName })
            .ToListAsync();

        return Ok(users);
    }

    // POST /api/auth/users/reset-password — admin only; set a new password for another account
    [Authorize]
    [HttpPost("users/reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        if (!IsAdmin(User))
            return Forbid();

        if (request.Username.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new
            {
                errors = new[]
                {
                    "The admin account's password can't be reset here. Sign in as the admin and use 'Change password'."
                }
            });

        var user = await _userManager.FindByNameAsync(request.Username);
        if (user is null)
            return NotFound(new { errors = new[] { "User not found." } });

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

    private bool IsConfiguredAdmin(string? username) =>
        !string.IsNullOrEmpty(AdminUsername) &&
        username?.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase) == true;

    private bool IsAdmin(ClaimsPrincipal principal)
    {
        var username = _userManager.GetUserName(principal);
        return IsConfiguredAdmin(username);
    }
}