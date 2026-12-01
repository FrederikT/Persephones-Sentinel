using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Auth;

public sealed class AuthService
{
    public const int MinPasswordLength = 10;
    public const int MaxPasswordLength = 128;

    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    // Valid-format PBKDF2 dummy hash used to equalize timing when a username does not exist
    private const string DummyPbkdf2Hash =
        "pbkdf2-sha256$310000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    private readonly IUserAccountRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SecurityOptions _securityOptions;
    private readonly IClock _clock;

    public AuthService(
        IUserAccountRepository userRepository,
        IPasswordHasher passwordHasher,
        SecurityOptions securityOptions,
        IClock clock)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _securityOptions = securityOptions;
        _clock = clock;
    }

    public async Task<AuthStatusDto> GetStatusAsync(
        bool isAuthenticated,
        string? username,
        string? displayName,
        CancellationToken cancellationToken)
    {
        var userCount = await _userRepository.CountAsync(cancellationToken);
        return new AuthStatusDto(
            _securityOptions.AuthMode,
            _securityOptions.IsAuthRequired,
            isAuthenticated || _securityOptions.IsLocalTrusted,
            isAuthenticated ? username : null,
            isAuthenticated ? displayName : null,
            userCount > 0,
            !string.IsNullOrWhiteSpace(_securityOptions.SetupToken));
    }

    public async Task<AuthenticatedUserDto> SetupInitialUserAsync(
        SetupAdminRequest request,
        CancellationToken cancellationToken)
    {
        await SetupGate.WaitAsync(cancellationToken);
        try
        {
            var existingCount = await _userRepository.CountAsync(cancellationToken);
            if (existingCount > 0)
            {
                throw new DomainConflictException("Ein Benutzerkonto ist bereits eingerichtet.");
            }

            ValidatePassword(request.Password);
            var hash = _passwordHasher.HashPassword(request.Password);
            var account = UserAccount.Create(request.Username, request.DisplayName, hash, _clock.UtcNow);
            account.RecordLogin(_clock.UtcNow);

            await _userRepository.AddAsync(account, cancellationToken);
            await _userRepository.SaveChangesAsync(cancellationToken);

            return new AuthenticatedUserDto(account.Id, account.Username, account.DisplayName, account.SecurityStamp);
        }
        finally
        {
            SetupGate.Release();
        }
    }

    public async Task<AuthenticatedUserDto?> AuthenticateAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username)
            || string.IsNullOrWhiteSpace(request.Password)
            || request.Password.Length > MaxPasswordLength)
        {
            return null;
        }

        string normalized;
        try
        {
            normalized = UserAccount.NormalizeUsername(request.Username);
        }
        catch (DomainValidationException)
        {
            return null;
        }

        var account = await _userRepository.GetByUsernameAsync(normalized, cancellationToken);
        if (account is null || !account.IsActive)
        {
            // Run dummy verification to mitigate username-enumeration timing side-channels
            _ = _passwordHasher.VerifyPassword(request.Password, DummyPbkdf2Hash);
            return null;
        }

        if (!_passwordHasher.VerifyPassword(request.Password, account.PasswordHash))
        {
            return null;
        }

        account.RecordLogin(_clock.UtcNow);
        await _userRepository.SaveChangesAsync(cancellationToken);

        return new AuthenticatedUserDto(account.Id, account.Username, account.DisplayName, account.SecurityStamp);
    }

    public async Task<AuthenticatedUserDto> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var account = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (account is null || !account.IsActive)
        {
            throw new EntityNotFoundException("Benutzerkonto", userId);
        }

        if (string.IsNullOrWhiteSpace(request.CurrentPassword)
            || request.CurrentPassword.Length > MaxPasswordLength
            || !_passwordHasher.VerifyPassword(request.CurrentPassword, account.PasswordHash))
        {
            throw new DomainValidationException("Das aktuelle Passwort ist nicht korrekt.");
        }

        ValidatePassword(request.NewPassword);
        var newHash = _passwordHasher.HashPassword(request.NewPassword);
        account.ChangePasswordHash(newHash, _clock.UtcNow);
        await _userRepository.SaveChangesAsync(cancellationToken);

        return new AuthenticatedUserDto(account.Id, account.Username, account.DisplayName, account.SecurityStamp);
    }

    public async Task<bool> ValidateSessionStampAsync(
        Guid userId,
        string? securityStamp,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(securityStamp))
        {
            return false;
        }

        var account = await _userRepository.GetByIdAsync(userId, cancellationToken);
        return account is not null
            && account.IsActive
            && string.Equals(account.SecurityStamp, securityStamp, StringComparison.Ordinal);
    }

    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password)
            || password.Length < MinPasswordLength
            || password.Length > MaxPasswordLength)
        {
            throw new DomainValidationException(
                $"Das Passwort muss zwischen {MinPasswordLength} und {MaxPasswordLength} Zeichen lang sein und darf nicht nur aus Leerzeichen bestehen.");
        }
    }
}
