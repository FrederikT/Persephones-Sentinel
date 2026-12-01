using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Auth;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly SecurityOptions _securityOptions;

    public AuthController(AuthService authService, SecurityOptions securityOptions)
    {
        _authService = authService;
        _securityOptions = securityOptions;
    }

    [HttpGet("status")]
    [ProducesResponseType<AuthStatusDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthStatusDto>> GetStatus(CancellationToken cancellationToken = default)
    {
        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        var username = User.FindFirstValue(ClaimTypes.Name);
        var displayName = User.FindFirstValue("display_name") ?? username;
        var status = await _authService.GetStatusAsync(isAuthenticated, username, displayName, cancellationToken);
        return Ok(status);
    }

    [HttpPost("setup")]
    [EnableRateLimiting("auth")]
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType<AuthenticatedUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthenticatedUserDto>> SetupInitialUser(
        [FromBody] SetupAdminRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_securityOptions.SetupToken))
        {
            var provided = Request.Headers["X-Setup-Token"].FirstOrDefault() ?? string.Empty;
            var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(_securityOptions.SetupToken.Trim()));
            var actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided.Trim()));
            if (!CryptographicOperations.FixedTimeEquals(expectedHash, actualHash))
            {
                return Problem(
                    title: "Setup-Token erforderlich",
                    detail: "Für die Ersteinrichtung ist ein gültiger X-Setup-Token-Header erforderlich.",
                    statusCode: StatusCodes.Status403Forbidden);
            }
        }

        var user = await _authService.SetupInitialUserAsync(request, cancellationToken);
        await SignInAsync(user);
        return Created("/api/v1/auth/status", user);
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType<AuthenticatedUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthenticatedUserDto>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _authService.AuthenticateAsync(request, cancellationToken);
        if (user is null)
        {
            await Task.Delay(250, cancellationToken);
            return Problem(
                title: "Anmeldung fehlgeschlagen",
                detail: "Ungültige Anmeldedaten.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        await SignInAsync(user);
        return Ok(user);
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpPost("change-password")]
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (User.Identity?.IsAuthenticated != true || !Guid.TryParse(userIdRaw, out var userId))
        {
            return Problem(
                title: "Authentifizierung erforderlich",
                detail: "Bitte zuerst anmelden, um das Passwort zu ändern.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var updatedUser = await _authService.ChangePasswordAsync(userId, request, cancellationToken);
        // Refresh caller's session cookie with the new rotated SecurityStamp (old cookies become invalid immediately)
        await SignInAsync(updatedUser);
        return NoContent();
    }

    private async Task SignInAsync(AuthenticatedUserDto user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString("D")),
            new(ClaimTypes.Name, user.Username),
            new("display_name", user.DisplayName),
            new("security_stamp", user.SecurityStamp)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });
    }
}
