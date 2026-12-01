using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Auth;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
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
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType<AuthenticatedUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthenticatedUserDto>> SetupInitialUser(
        [FromBody] SetupAdminRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _authService.SetupInitialUserAsync(request, cancellationToken);
        await SignInAsync(user);
        return Created("/api/v1/auth/status", user);
    }

    [HttpPost("login")]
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
            // Small constant delay on failed login to slow brute-force attempts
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

        await _authService.ChangePasswordAsync(userId, request, cancellationToken);
        return NoContent();
    }

    private async Task SignInAsync(AuthenticatedUserDto user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString("D")),
            new(ClaimTypes.Name, user.Username),
            new("display_name", user.DisplayName)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });
    }
}
