namespace PersephonesSentinel.Application.Auth;

public sealed record AuthStatusDto(
    string AuthMode,
    bool IsAuthRequired,
    bool IsAuthenticated,
    string? Username,
    string? DisplayName,
    bool HasConfiguredUser,
    bool RequiresSetupToken = false);

public sealed record SetupAdminRequest(
    string Username,
    string? DisplayName,
    string Password);

public sealed record LoginRequest(
    string Username,
    string Password);

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword);

public sealed record AuthenticatedUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    string SecurityStamp);
