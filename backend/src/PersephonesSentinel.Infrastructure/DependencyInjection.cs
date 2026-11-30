using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Infrastructure.Persistence;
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

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IPlantRepository, PlantRepository>();
        services.AddScoped<PlantService>();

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
