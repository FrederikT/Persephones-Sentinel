using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

/// <summary>
/// User account entity supporting single-user V1.0 auth while keeping multi-user extensibility (PS-SC-001, PS-SC-002, ADR 0003).
/// </summary>
public sealed class UserAccount
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 64;
    public const int MaxDisplayNameLength = 120;
    public const int MaxPasswordHashLength = 256;

    private UserAccount()
    {
    }

    public Guid Id { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string SecurityStamp { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? LastLoginAtUtc { get; private set; }

    public static UserAccount Create(
        string username,
        string? displayName,
        string passwordHash,
        DateTimeOffset nowUtc)
    {
        var normalizedUsername = NormalizeUsername(username);
        var normalizedDisplayName = NormalizeDisplayName(displayName, normalizedUsername);
        var normalizedHash = NormalizePasswordHash(passwordHash);
        var utc = nowUtc.ToUniversalTime();

        return new UserAccount
        {
            Id = Guid.NewGuid(),
            Username = normalizedUsername,
            DisplayName = normalizedDisplayName,
            PasswordHash = normalizedHash,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            IsActive = true,
            CreatedAtUtc = utc,
            UpdatedAtUtc = utc,
            LastLoginAtUtc = null
        };
    }

    public void RecordLogin(DateTimeOffset nowUtc)
    {
        var utc = nowUtc.ToUniversalTime();
        if (string.IsNullOrWhiteSpace(SecurityStamp))
        {
            SecurityStamp = Guid.NewGuid().ToString("N");
        }

        LastLoginAtUtc = utc;
        UpdatedAtUtc = utc;
    }

    public void ChangePasswordHash(string newPasswordHash, DateTimeOffset nowUtc)
    {
        PasswordHash = NormalizePasswordHash(newPasswordHash);
        SecurityStamp = Guid.NewGuid().ToString("N");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public static string NormalizeUsername(string username)
    {
        var trimmed = (username ?? string.Empty).Trim().ToLowerInvariant();
        if (trimmed.Length < MinUsernameLength || trimmed.Length > MaxUsernameLength)
        {
            throw new DomainValidationException(
                $"Der Benutzername muss zwischen {MinUsernameLength} und {MaxUsernameLength} Zeichen lang sein.");
        }

        foreach (var c in trimmed)
        {
            if (!(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-'))
            {
                throw new DomainValidationException(
                    "Der Benutzername darf nur Buchstaben (a–z), Ziffern sowie '.', '_' und '-' enthalten.");
            }
        }

        return trimmed;
    }

    private static string NormalizeDisplayName(string? displayName, string fallbackUsername)
    {
        var trimmed = displayName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return fallbackUsername;
        }

        if (trimmed.Length > MaxDisplayNameLength)
        {
            throw new DomainValidationException($"Der Anzeigename darf maximal {MaxDisplayNameLength} Zeichen enthalten.");
        }

        return trimmed;
    }

    private static string NormalizePasswordHash(string hash)
    {
        var trimmed = (hash ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > MaxPasswordHashLength)
        {
            throw new DomainValidationException("Ungültiger Passwort-Hash.");
        }

        return trimmed;
    }
}
