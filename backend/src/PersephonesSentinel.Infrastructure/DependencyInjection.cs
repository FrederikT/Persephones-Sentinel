using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Auth;
using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.Fertilizers;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Notifications;
using PersephonesSentinel.Application.Photos;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Sensors;
using PersephonesSentinel.Application.Species;
using PersephonesSentinel.Application.Tasks;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Infrastructure.Backups;
using PersephonesSentinel.Infrastructure.Media;
using PersephonesSentinel.Infrastructure.Notifications;
using PersephonesSentinel.Infrastructure.Persistence;
using PersephonesSentinel.Infrastructure.Security;
using PersephonesSentinel.Infrastructure.Time;

namespace PersephonesSentinel.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSentinelInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration["Sentinel:Database:ConnectionString"]
            ?? "Data Source=data/sentinel.db";

        EnsureSqliteDirectoryExists(connectionString);

        services.AddDbContext<SentinelDbContext>(options =>
            options.UseSqlite(connectionString, sqlite =>
                sqlite.MigrationsAssembly(typeof(SentinelDbContext).Assembly.FullName)));

        var sensorSection = configuration.GetSection(SensorOptions.SectionName);
        var sensorOptions = new SensorOptions
        {
            IngestEnabled = bool.TryParse(sensorSection["IngestEnabled"], out var ingestEnabled) && ingestEnabled,
            IngestApiKey = sensorSection["IngestApiKey"],
            AllowUnauthenticatedIngest = bool.TryParse(sensorSection["AllowUnauthenticatedIngest"], out var allowUnauth) && allowUnauth,
            RetentionDays = int.TryParse(sensorSection["RetentionDays"], out var retentionDays) ? retentionDays : 365
        };
        services.AddSingleton(sensorOptions);

        var mediaSection = configuration.GetSection(PhotoMediaOptions.SectionName);
        var mediaOptions = new PhotoMediaOptions
        {
            StorageRoot = string.IsNullOrWhiteSpace(mediaSection["StorageRoot"])
                ? "data/photos"
                : mediaSection["StorageRoot"]!,
            MaxUploadSizeMb = int.TryParse(mediaSection["MaxUploadSizeMb"], out var maxUploadMb)
                ? maxUploadMb
                : PhotoMediaOptions.DefaultMaxUploadSizeMb
        };
        services.AddSingleton(mediaOptions);

        var securitySection = configuration.GetSection(SecurityOptions.SectionName);
        var securityOptions = new SecurityOptions
        {
            AuthMode = string.IsNullOrWhiteSpace(securitySection["AuthMode"])
                ? "Required"
                : securitySection["AuthMode"]!.Trim(),
            RequireHttpsCookie = !bool.TryParse(securitySection["RequireHttpsCookie"], out var reqHttps) || reqHttps,
            TrustDockerProxy = bool.TryParse(securitySection["TrustDockerProxy"], out var trustProxy) && trustProxy,
            SessionHours = int.TryParse(securitySection["SessionHours"], out var sessionHours)
                ? sessionHours
                : SecurityOptions.DefaultSessionHours,
            SetupToken = securitySection["SetupToken"],
            BootstrapAdminUsername = securitySection["BootstrapAdminUsername"],
            BootstrapAdminPassword = securitySection["BootstrapAdminPassword"]
        };
        services.AddSingleton(securityOptions);

        var backupSection = configuration.GetSection(BackupOptions.SectionName);
        var backupOptions = new BackupOptions
        {
            BackupRoot = string.IsNullOrWhiteSpace(backupSection["BackupRoot"])
                ? "data/backups"
                : backupSection["BackupRoot"]!.Trim(),
            AutoBackupEnabled = !bool.TryParse(backupSection["AutoBackupEnabled"], out var autoBackup) || autoBackup,
            IntervalHours = int.TryParse(backupSection["IntervalHours"], out var intervalHours)
                ? intervalHours
                : BackupOptions.DefaultIntervalHours,
            RetentionCount = int.TryParse(backupSection["RetentionCount"], out var retentionCount)
                ? retentionCount
                : BackupOptions.DefaultRetentionCount,
            MaxRestoreArchiveSizeMb = int.TryParse(backupSection["MaxRestoreArchiveSizeMb"], out var maxRestoreMb)
                ? maxRestoreMb
                : BackupOptions.DefaultMaxRestoreArchiveSizeMb
        };
        services.AddSingleton(backupOptions);

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IPlantRepository, PlantRepository>();
        services.AddScoped<ISpeciesProfileRepository, SpeciesProfileRepository>();
        services.AddScoped<IContainerRepository, ContainerRepository>();
        services.AddScoped<IFertilizerRepository, FertilizerRepository>();
        services.AddScoped<ICareEventRepository, CareEventRepository>();
        services.AddScoped<IManualCheckRepository, ManualCheckRepository>();
        services.AddScoped<ISensorRepository, SensorRepository>();
        services.AddScoped<ICareTaskSnoozeRepository, CareTaskSnoozeRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IPlantPhotoRepository, PlantPhotoRepository>();
        services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        services.AddScoped<INotificationChannel, WebhookNotificationChannel>();
        services.AddScoped<PlantService>();
        services.AddScoped<SpeciesProfileService>();
        services.AddScoped<ContainerService>();
        services.AddScoped<FertilizerService>();
        services.AddScoped<CareEventService>();
        services.AddScoped<ManualCheckService>();
        services.AddScoped<SensorService>();
        services.AddScoped<CareTaskService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<PhotoService>();
        services.AddScoped<AuthService>();
        services.AddScoped<CareHistoryExportService>();
        services.AddScoped<IBackupManager, BackupManager>();

        return services;
    }

    public static async Task InitializeDatabaseAsync(
        IServiceProvider serviceProvider,
        bool applyMigrations,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SentinelDbContext>();

        if (applyMigrations)
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        var connection = dbContext.Database.GetDbConnection();
        if (connection is SqliteConnection sqliteConnection)
        {
            if (sqliteConnection.State != System.Data.ConnectionState.Open)
            {
                await sqliteConnection.OpenAsync(cancellationToken);
            }

            await using var cmd = sqliteConnection.CreateCommand();
            cmd.CommandText = "PRAGMA foreign_keys = ON;";
            await cmd.ExecuteNonQueryAsync(cancellationToken);

            var builder = new SqliteConnectionStringBuilder(sqliteConnection.ConnectionString);
            if (!string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
            {
                await using var walCmd = sqliteConnection.CreateCommand();
                walCmd.CommandText = "PRAGMA journal_mode = WAL;";
                await walCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await SeedLocalSpeciesCatalogAsync(dbContext, cancellationToken);
        await SeedBootstrapAdminIfConfiguredAsync(scope.ServiceProvider, dbContext, cancellationToken);
    }

    private static async Task SeedBootstrapAdminIfConfiguredAsync(
        IServiceProvider serviceProvider,
        SentinelDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var securityOptions = serviceProvider.GetRequiredService<SecurityOptions>();
        if (string.IsNullOrWhiteSpace(securityOptions.BootstrapAdminUsername)
            || string.IsNullOrWhiteSpace(securityOptions.BootstrapAdminPassword))
        {
            return;
        }

        if (await dbContext.UserAccounts.AnyAsync(cancellationToken))
        {
            return;
        }

        AuthService.ValidatePassword(securityOptions.BootstrapAdminPassword);
        var hasher = serviceProvider.GetRequiredService<IPasswordHasher>();
        var clock = serviceProvider.GetRequiredService<IClock>();
        var hash = hasher.HashPassword(securityOptions.BootstrapAdminPassword);
        var admin = UserAccount.Create(securityOptions.BootstrapAdminUsername, "Administrator", hash, clock.UtcNow);
        await dbContext.UserAccounts.AddAsync(admin, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedLocalSpeciesCatalogAsync(
        SentinelDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var existingBotanicalNames = await dbContext.SpeciesProfiles
            .AsNoTracking()
            .Select(s => s.BotanicalName.ToLower())
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(existingBotanicalNames, StringComparer.OrdinalIgnoreCase);
        var toAdd = LocalSpeciesSeedCatalog.CreateSeedProfiles()
            .Where(seed => !existingSet.Contains(seed.BotanicalName))
            .ToList();

        if (toAdd.Count > 0)
        {
            await dbContext.SpeciesProfiles.AddRangeAsync(toAdd, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static void EnsureSqliteDirectoryExists(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fullPath = Path.GetFullPath(builder.DataSource);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
