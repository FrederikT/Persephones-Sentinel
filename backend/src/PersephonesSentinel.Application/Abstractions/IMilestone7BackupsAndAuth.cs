using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public sealed class SecurityOptions
{
    public const string SectionName = "Sentinel:Security";
    public const int DefaultSessionHours = 24;

    public string AuthMode { get; set; } = "Required";
    public bool RequireHttpsCookie { get; set; } = true;
    public bool TrustDockerProxy { get; set; } = false;
    public int SessionHours { get; set; } = DefaultSessionHours;
    public string? SetupToken { get; set; }
    public string? BootstrapAdminUsername { get; set; }
    public string? BootstrapAdminPassword { get; set; }

    public bool IsAuthRequired => string.Equals(AuthMode, "Required", StringComparison.OrdinalIgnoreCase);
    public bool IsLocalTrusted => string.Equals(AuthMode, "LocalTrusted", StringComparison.OrdinalIgnoreCase);

    public int GetEffectiveSessionHours() => Math.Clamp(SessionHours, 1, 720);
}

public sealed class BackupOptions
{
    public const string SectionName = "Sentinel:Backups";
    public const int DefaultIntervalHours = 24;
    public const int DefaultRetentionCount = 14;
    public const int DefaultMaxRestoreArchiveSizeMb = 250;
    public const int MaxAllowedRestoreArchiveSizeMb = 250;

    public string BackupRoot { get; set; } = "data/backups";
    public bool AutoBackupEnabled { get; set; } = true;
    public int IntervalHours { get; set; } = DefaultIntervalHours;
    public int RetentionCount { get; set; } = DefaultRetentionCount;
    public int MaxRestoreArchiveSizeMb { get; set; } = DefaultMaxRestoreArchiveSizeMb;

    public int GetEffectiveIntervalHours() => Math.Clamp(IntervalHours, 1, 720);
    public int GetEffectiveRetentionCount() => Math.Clamp(RetentionCount, 1, 365);
    public long GetEffectiveMaxRestoreBytes() => Math.Clamp(MaxRestoreArchiveSizeMb, 10, MaxAllowedRestoreArchiveSizeMb) * 1024L * 1024L;
}

public interface IPasswordHasher
{
    string HashPassword(string plainPassword);
    bool VerifyPassword(string plainPassword, string storedHash);
}

public interface IUserAccountRepository
{
    Task<int> CountAsync(CancellationToken cancellationToken);
    Task<UserAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken);
    Task<UserAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(UserAccount account, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IBackupManager
{
    Task<BackupArchiveInfoDto> CreateBackupAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BackupArchiveInfoDto>> ListBackupsAsync(CancellationToken cancellationToken);
    Task<Stream?> OpenBackupReadStreamAsync(string fileName, CancellationToken cancellationToken);
    Task DeleteBackupAsync(string fileName, CancellationToken cancellationToken);
    Task<RestoreBackupResultDto> RestoreFromArchiveAsync(Stream archiveStream, CancellationToken cancellationToken);
}
