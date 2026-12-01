using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Infrastructure.Persistence;

namespace PersephonesSentinel.Infrastructure.Backups;

/// <summary>
/// Consistent SQLite + original photos backup and verified atomic restore (PS-DA-001..007, PS-RU-017, QS-09, ADR 0004).
/// </summary>
public sealed partial class BackupManager : IBackupManager
{
    private const string CurrentFormatVersion = "1.0";
    private const int MaxZipEntries = 20_000;
    private const long MaxManifestBytes = 16L * 1024L * 1024L;
    private static readonly SemaphoreSlim OperationLock = new(1, 1);

    private static readonly JsonSerializerOptions ManifestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SentinelDbContext _dbContext;
    private readonly CareHistoryExportService _exportService;
    private readonly BackupOptions _backupOptions;
    private readonly PhotoMediaOptions _mediaOptions;
    private readonly IClock _clock;
    private readonly ILogger<BackupManager> _logger;
    private readonly string _connectionString;
    private readonly string _backupRootFullPath;
    private readonly string _backupRootWithSep;
    private readonly string _photoRootFullPath;

    public BackupManager(
        SentinelDbContext dbContext,
        CareHistoryExportService exportService,
        BackupOptions backupOptions,
        PhotoMediaOptions mediaOptions,
        IConfiguration configuration,
        IClock clock,
        ILogger<BackupManager> logger)
    {
        _dbContext = dbContext;
        _exportService = exportService;
        _backupOptions = backupOptions;
        _mediaOptions = mediaOptions;
        _clock = clock;
        _logger = logger;
        _connectionString = configuration["Sentinel:Database:ConnectionString"] ?? "Data Source=data/sentinel.db";

        var configuredBackupRoot = string.IsNullOrWhiteSpace(backupOptions.BackupRoot)
            ? "data/backups"
            : backupOptions.BackupRoot.Trim();
        _backupRootFullPath = Path.GetFullPath(configuredBackupRoot);
        _backupRootWithSep = _backupRootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? _backupRootFullPath
            : _backupRootFullPath + Path.DirectorySeparatorChar;

        var configuredPhotoRoot = string.IsNullOrWhiteSpace(mediaOptions.StorageRoot)
            ? "data/photos"
            : mediaOptions.StorageRoot.Trim();
        _photoRootFullPath = Path.GetFullPath(configuredPhotoRoot);
    }

    public async Task<BackupArchiveInfoDto> CreateBackupAsync(CancellationToken cancellationToken)
    {
        await OperationLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_backupRootFullPath);
            var nowUtc = _clock.UtcNow;
            var fileName = $"sentinel-backup-{nowUtc:yyyyMMdd-HHmmss}Z.zip";
            var finalArchivePath = ResolveSafeBackupPath(fileName);

            // Avoid same-second collision by advancing timestamp until unique
            while (File.Exists(finalArchivePath))
            {
                nowUtc = nowUtc.AddSeconds(1);
                fileName = $"sentinel-backup-{nowUtc:yyyyMMdd-HHmmss}Z.zip";
                finalArchivePath = ResolveSafeBackupPath(fileName);
            }

            var stagingDir = Path.Combine(_backupRootFullPath, ".staging", $"backup-{Guid.NewGuid():N}");
            Directory.CreateDirectory(stagingDir);

            try
            {
                // 1) Consistent SQLite snapshot via VACUUM INTO (WAL-safe, atomic)
                var snapshotDbPath = Path.Combine(stagingDir, "database.sqlite");
                await CreateSqliteSnapshotAsync(snapshotDbPath, cancellationToken);

                // 2) Portable care history export.json (never includes secrets/password hashes)
                var exportPayload = await _exportService.BuildJsonExportAsync(cancellationToken);
                var exportJsonBytes = JsonSerializer.SerializeToUtf8Bytes(exportPayload, ManifestJsonOptions);

                // 3) Read referenced original photos directly from the frozen snapshot DB (eliminates TOCTOU drift)
                var snapshotPhotos = await ReadPhotoMetadataFromSqliteAsync(snapshotDbPath, cancellationToken);

                var appliedMigrations = await _dbContext.Database.GetAppliedMigrationsAsync(cancellationToken);
                var latestMigration = appliedMigrations.LastOrDefault() ?? "unknown";

                var tempArchivePath = Path.Combine(stagingDir, fileName);
                var fileManifest = new Dictionary<string, BackupManifestFileEntry>(StringComparer.Ordinal);
                var includedPhotos = 0;

                using (var archive = ZipFile.Open(tempArchivePath, ZipArchiveMode.Create))
                {
                    await AddFileToArchiveAsync(archive, snapshotDbPath, "database.sqlite", fileManifest, cancellationToken);
                    await AddBytesToArchiveAsync(archive, exportJsonBytes, "export.json", fileManifest, cancellationToken);

                    var photoRootWithSep = _photoRootFullPath.EndsWith(Path.DirectorySeparatorChar)
                        ? _photoRootFullPath
                        : _photoRootFullPath + Path.DirectorySeparatorChar;

                    foreach (var (photoId, storageKey, _) in snapshotPhotos)
                    {
                        var normalizedKey = storageKey.Replace('\\', '/').TrimStart('/');
                        if (normalizedKey.Contains("..", StringComparison.Ordinal))
                        {
                            throw new DomainValidationException($"Ungültiger Fotospeicherpfad in Datenbank für Foto '{photoId}'.");
                        }

                        var sourcePath = Path.GetFullPath(Path.Combine(_photoRootFullPath, normalizedKey.Replace('/', Path.DirectorySeparatorChar)));
                        if (!sourcePath.StartsWith(photoRootWithSep, StringComparison.Ordinal) || !File.Exists(sourcePath))
                        {
                            throw new DomainValidationException(
                                $"Konsistenzfehler beim Backup: Originaldatei für Foto '{photoId}' fehlt auf dem Datenträger (PS-DA-005).");
                        }

                        var entryName = $"photos/{normalizedKey}";
                        await AddFileToArchiveAsync(archive, sourcePath, entryName, fileManifest, cancellationToken);
                        includedPhotos++;
                    }

                    var manifest = new BackupManifest(
                        CurrentFormatVersion,
                        nowUtc,
                        "1.0.0",
                        latestMigration,
                        includedPhotos,
                        fileManifest);

                    var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, ManifestJsonOptions);
                    var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                    await using var manifestStream = manifestEntry.Open();
                    await manifestStream.WriteAsync(manifestBytes, cancellationToken);
                }

                File.Move(tempArchivePath, finalArchivePath, overwrite: true);
                EnforceRetention();

                var info = new FileInfo(finalArchivePath);
                return new BackupArchiveInfoDto(
                    fileName,
                    info.Length,
                    nowUtc,
                    includedPhotos,
                    CurrentFormatVersion,
                    $"/api/v1/backups/{Uri.EscapeDataString(fileName)}");
            }
            finally
            {
                TryDeleteDirectory(stagingDir);
            }
        }
        finally
        {
            OperationLock.Release();
        }
    }

    public Task<IReadOnlyList<BackupArchiveInfoDto>> ListBackupsAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_backupRootFullPath))
        {
            return Task.FromResult<IReadOnlyList<BackupArchiveInfoDto>>([]);
        }

        var results = new List<BackupArchiveInfoDto>();
        foreach (var path in Directory.EnumerateFiles(_backupRootFullPath, "sentinel-backup-*.zip"))
        {
            var name = Path.GetFileName(path);
            if (!BackupFileNameRegex().IsMatch(name))
            {
                continue;
            }

            var info = new FileInfo(path);
            var manifest = TryReadManifestSummary(path);
            results.Add(new BackupArchiveInfoDto(
                name,
                info.Length,
                manifest?.CreatedAtUtc ?? info.CreationTimeUtc,
                manifest?.PhotoCount,
                manifest?.FormatVersion,
                $"/api/v1/backups/{Uri.EscapeDataString(name)}"));
        }

        var ordered = results
            .OrderByDescending(b => b.CreatedAtUtc)
            .ThenByDescending(b => b.FileName, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult<IReadOnlyList<BackupArchiveInfoDto>>(ordered);
    }

    public Task<Stream?> OpenBackupReadStreamAsync(string fileName, CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafeBackupPath(fileName);
        try
        {
            Stream stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                64 * 1024,
                useAsync: true);
            return Task.FromResult<Stream?>(stream);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task DeleteBackupAsync(string fileName, CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafeBackupPath(fileName);
        if (!File.Exists(fullPath))
        {
            throw new EntityNotFoundException("Backup", fileName);
        }

        File.Delete(fullPath);
        return Task.CompletedTask;
    }

    public async Task<RestoreBackupResultDto> RestoreFromArchiveAsync(
        Stream archiveStream,
        CancellationToken cancellationToken)
    {
        var liveDbPath = ResolveLiveSqlitePath();

        await OperationLock.WaitAsync(cancellationToken);
        Directory.CreateDirectory(_backupRootFullPath);
        var stagingDir = Path.Combine(_backupRootFullPath, ".staging", $"restore-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDir);

        try
        {
            var maxArchiveBytes = _backupOptions.GetEffectiveMaxRestoreBytes();
            var uploadedZipPath = Path.Combine(stagingDir, "uploaded.zip");
            await CopyBoundedToFileAsync(archiveStream, uploadedZipPath, maxArchiveBytes, cancellationToken);

            var extractDir = Path.Combine(stagingDir, "extracted");
            Directory.CreateDirectory(extractDir);
            ExtractZipSafely(uploadedZipPath, extractDir, maxArchiveBytes * 2);

            // 1) Read & validate manifest.json (bounded size)
            var manifestPath = Path.Combine(extractDir, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                throw new DomainValidationException("Ungültiges Backup-Archiv: manifest.json fehlt.");
            }

            if (new FileInfo(manifestPath).Length > MaxManifestBytes)
            {
                throw new DomainValidationException("Ungültiges Backup-Manifest: Datei zu groß.");
            }

            BackupManifest? manifest;
            await using (var manifestStream = File.OpenRead(manifestPath))
            {
                manifest = await JsonSerializer.DeserializeAsync<BackupManifest>(manifestStream, ManifestJsonOptions, cancellationToken);
            }

            if (manifest is null
                || !string.Equals(manifest.FormatVersion, CurrentFormatVersion, StringComparison.Ordinal)
                || manifest.Files is null
                || !manifest.Files.ContainsKey("database.sqlite"))
            {
                throw new DomainValidationException("Ungültiges oder nicht unterstütztes Backup-Manifest.");
            }

            // 2) Verify SHA-256 checksum of EVERY file listed in manifest BEFORE touching live data (PS-RU-017, QS-09)
            var extractRootWithSep = extractDir.EndsWith(Path.DirectorySeparatorChar)
                ? extractDir
                : extractDir + Path.DirectorySeparatorChar;

            var verifiedPhotos = new List<(string RelativeOriginalKey, string StagedFilePath, string ActualSha256)>();
            foreach (var (relativeEntry, expected) in manifest.Files)
            {
                if (expected is null
                    || string.IsNullOrWhiteSpace(expected.Sha256)
                    || expected.Sha256.Length != 64
                    || !expected.Sha256.All(Uri.IsHexDigit)
                    || string.IsNullOrWhiteSpace(relativeEntry)
                    || relativeEntry.Contains("..", StringComparison.Ordinal)
                    || relativeEntry.StartsWith('/')
                    || relativeEntry.StartsWith('\\'))
                {
                    throw new DomainValidationException("Ungültiger Dateieintrag im Backup-Manifest.");
                }

                var stagedFile = Path.GetFullPath(Path.Combine(extractDir, relativeEntry.Replace('/', Path.DirectorySeparatorChar)));
                if (!stagedFile.StartsWith(extractRootWithSep, StringComparison.Ordinal) || !File.Exists(stagedFile))
                {
                    throw new DomainValidationException($"Backup unvollständig: Datei '{relativeEntry}' fehlt.");
                }

                var actualSha = await ComputeSha256HexAsync(stagedFile, cancellationToken);
                if (!string.Equals(actualSha, expected.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new DomainValidationException($"Integritätsprüfung fehlgeschlagen (SHA-256-Abweichung bei '{relativeEntry}').");
                }

                if (relativeEntry.StartsWith("photos/originals/", StringComparison.Ordinal))
                {
                    var keyUnderPhotos = relativeEntry["photos/".Length..];
                    verifiedPhotos.Add((keyUnderPhotos, stagedFile, actualSha));
                }
            }

            // 3) Verify staged SQLite database integrity, Sentinel schema, and DB-to-photo cross-consistency before swap
            var stagedDbPath = Path.Combine(extractDir, "database.sqlite");
            await VerifySqliteIntegrityAndSchemaAsync(stagedDbPath, verifiedPhotos, cancellationToken);

            // 4) Atomic swap with WAL checkpoint & rollback safety net
            var rollbackDir = Path.Combine(stagingDir, "rollback");
            Directory.CreateDirectory(rollbackDir);
            var rollbackDb = Path.Combine(rollbackDir, "previous.sqlite");
            var liveOriginalsDir = Path.Combine(_photoRootFullPath, "originals");
            var liveThumbnailsDir = Path.Combine(_photoRootFullPath, "thumbnails");
            var rollbackOriginalsDir = Path.Combine(rollbackDir, "originals");

            await CheckpointLiveWalAsync(liveDbPath, cancellationToken);
            await _dbContext.Database.CloseConnectionAsync();
            SqliteConnection.ClearAllPools();

            var hadPreviousDb = File.Exists(liveDbPath);
            var hadPreviousOriginals = Directory.Exists(liveOriginalsDir);

            try
            {
                if (hadPreviousDb)
                {
                    File.Copy(liveDbPath, rollbackDb, overwrite: true);
                }

                if (hadPreviousOriginals)
                {
                    CopyDirectory(liveOriginalsDir, rollbackOriginalsDir);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(liveDbPath)!);
                TryDeleteFile($"{liveDbPath}-wal");
                TryDeleteFile($"{liveDbPath}-shm");
                File.Copy(stagedDbPath, liveDbPath, overwrite: true);

                // Replace originals atomically from verified backup entries
                if (Directory.Exists(liveOriginalsDir))
                {
                    Directory.Delete(liveOriginalsDir, recursive: true);
                }
                Directory.CreateDirectory(liveOriginalsDir);
                var photoRootWithSep = _photoRootFullPath.EndsWith(Path.DirectorySeparatorChar)
                    ? _photoRootFullPath
                    : _photoRootFullPath + Path.DirectorySeparatorChar;

                foreach (var (relativeKey, stagedPhotoPath, _) in verifiedPhotos)
                {
                    var destPath = Path.GetFullPath(Path.Combine(_photoRootFullPath, relativeKey.Replace('/', Path.DirectorySeparatorChar)));
                    if (!destPath.StartsWith(photoRootWithSep, StringComparison.Ordinal))
                    {
                        throw new DomainValidationException("Ungültiger Zielpfad bei Fotowiederherstellung.");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                    File.Copy(stagedPhotoPath, destPath, overwrite: true);
                }

                // Clear stale thumbnails so they regenerate lazily from restored originals
                TryDeleteDirectory(liveThumbnailsDir);
                Directory.CreateDirectory(liveThumbnailsDir);

                SqliteConnection.ClearAllPools();
                await _dbContext.Database.MigrateAsync(CancellationToken.None);
                await EnableSqlitePragmasAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Backup restore failed during swap; attempting rollback");
                SqliteConnection.ClearAllPools();
                if (hadPreviousDb && File.Exists(rollbackDb))
                {
                    TryDeleteFile($"{liveDbPath}-wal");
                    TryDeleteFile($"{liveDbPath}-shm");
                    File.Copy(rollbackDb, liveDbPath, overwrite: true);
                }

                TryDeleteDirectory(liveOriginalsDir);
                if (hadPreviousOriginals && Directory.Exists(rollbackOriginalsDir))
                {
                    CopyDirectory(rollbackOriginalsDir, liveOriginalsDir);
                }

                throw;
            }

            return new RestoreBackupResultDto(
                manifest.FormatVersion,
                manifest.CreatedAtUtc,
                verifiedPhotos.Count,
                manifest.Files.Count,
                _clock.UtcNow);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
            OperationLock.Release();
        }
    }

    private async Task CreateSqliteSnapshotAsync(string destinationPath, CancellationToken cancellationToken)
    {
        var liveDbPath = ResolveLiveSqlitePath();
        var connBuilder = new SqliteConnectionStringBuilder { DataSource = liveDbPath, Mode = SqliteOpenMode.ReadWrite };
        await using var conn = new SqliteConnection(connBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "VACUUM INTO $dest;";
        cmd.Parameters.AddWithValue("$dest", destinationPath);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnableSqlitePragmasAsync(CancellationToken cancellationToken)
    {
        var connection = _dbContext.Database.GetDbConnection();
        if (connection is SqliteConnection sqliteConnection)
        {
            if (sqliteConnection.State != System.Data.ConnectionState.Open)
            {
                await sqliteConnection.OpenAsync(cancellationToken);
            }

            await using var cmd = sqliteConnection.CreateCommand();
            cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL;";
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task CheckpointLiveWalAsync(string liveDbPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(liveDbPath))
        {
            return;
        }

        try
        {
            var connBuilder = new SqliteConnectionStringBuilder { DataSource = liveDbPath, Mode = SqliteOpenMode.ReadWrite };
            await using var conn = new SqliteConnection(connBuilder.ConnectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        catch
        {
            // Best-effort WAL flush prior to rollback snapshot.
        }
    }

    private static async Task<List<(string Id, string StorageKey, string Sha256Hex)>> ReadPhotoMetadataFromSqliteAsync(
        string sqlitePath,
        CancellationToken cancellationToken)
    {
        var results = new List<(string, string, string)>();
        var connBuilder = new SqliteConnectionStringBuilder { DataSource = sqlitePath, Mode = SqliteOpenMode.ReadOnly };
        await using var conn = new SqliteConnection(connBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'PlantPhotos';";
        var hasTable = Convert.ToInt64(await checkCmd.ExecuteScalarAsync(cancellationToken)) > 0;
        if (!hasTable)
        {
            return results;
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, StorageKey, Sha256Hex FROM PlantPhotos ORDER BY Id;";
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return results;
    }

    private static async Task VerifySqliteIntegrityAndSchemaAsync(
        string sqlitePath,
        IReadOnlyList<(string RelativeOriginalKey, string StagedFilePath, string ActualSha256)> verifiedPhotos,
        CancellationToken cancellationToken)
    {
        try
        {
            var connBuilder = new SqliteConnectionStringBuilder { DataSource = sqlitePath, Mode = SqliteOpenMode.ReadOnly };
            await using var conn = new SqliteConnection(connBuilder.ConnectionString);
            await conn.OpenAsync(cancellationToken);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = (await cmd.ExecuteScalarAsync(cancellationToken))?.ToString();
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainValidationException("Die SQLite-Datenbank im Backup-Archiv ist beschädigt.");
            }

            await using var schemaCmd = conn.CreateCommand();
            schemaCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory';";
            if (Convert.ToInt64(await schemaCmd.ExecuteScalarAsync(cancellationToken)) == 0)
            {
                throw new DomainValidationException("Die SQLite-Datenbank im Backup-Archiv enthält kein gültiges Sentinel-Schema.");
            }

            var dbPhotos = await ReadPhotoMetadataFromSqliteAsync(sqlitePath, cancellationToken);
            var archivePhotoMap = verifiedPhotos.ToDictionary(
                p => p.RelativeOriginalKey.Replace('\\', '/'),
                p => p.ActualSha256,
                StringComparer.OrdinalIgnoreCase);

            foreach (var (photoId, storageKey, expectedSha) in dbPhotos)
            {
                var key = storageKey.Replace('\\', '/').TrimStart('/');
                if (!archivePhotoMap.TryGetValue(key, out var actualSha)
                    || !string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new DomainValidationException(
                        $"Konsistenzprüfung fehlgeschlagen: Foto '{photoId}' aus der Datenbank fehlt oder weicht im Archiv ab (PS-DA-005).");
                }
            }
        }
        catch (DomainValidationException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new DomainValidationException("Die SQLite-Datenbank im Backup-Archiv konnte nicht geöffnet werden.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
        }
    }

    private string ResolveLiveSqlitePath()
    {
        var builder = new SqliteConnectionStringBuilder(_connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource)
            || string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("Backup/Restore erfordert eine dateibasierte SQLite-Datenbank.");
        }

        return Path.GetFullPath(builder.DataSource);
    }

    private string ResolveSafeBackupPath(string fileName)
    {
        var trimmed = (fileName ?? string.Empty).Trim();
        if (!BackupFileNameRegex().IsMatch(trimmed))
        {
            throw new DomainValidationException("Ungültiger Backup-Dateiname.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_backupRootFullPath, trimmed));
        if (!fullPath.StartsWith(_backupRootWithSep, StringComparison.Ordinal))
        {
            throw new DomainValidationException("Ungültiger Backup-Speicherpfad.");
        }

        return fullPath;
    }

    private void EnforceRetention()
    {
        var keep = _backupOptions.GetEffectiveRetentionCount();
        var files = Directory.EnumerateFiles(_backupRootFullPath, "sentinel-backup-*.zip")
            .Where(p => BackupFileNameRegex().IsMatch(Path.GetFileName(p)))
            .OrderByDescending(p => Path.GetFileName(p), StringComparer.Ordinal)
            .ToList();

        foreach (var stale in files.Skip(keep))
        {
            TryDeleteFile(stale);
        }
    }

    private static BackupManifest? TryReadManifestSummary(string zipPath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.GetEntry("manifest.json");
            if (entry is null || entry.Length > 2 * 1024 * 1024)
            {
                return null;
            }

            using var stream = entry.Open();
            return JsonSerializer.Deserialize<BackupManifest>(stream, ManifestJsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static async Task AddFileToArchiveAsync(
        ZipArchive archive,
        string sourcePath,
        string entryName,
        IDictionary<string, BackupManifestFileEntry> manifest,
        CancellationToken cancellationToken)
    {
        var info = new FileInfo(sourcePath);
        var sha = await ComputeSha256HexAsync(sourcePath, cancellationToken);
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        await using var source = File.OpenRead(sourcePath);
        await using var dest = entry.Open();
        await source.CopyToAsync(dest, cancellationToken);
        manifest[entryName] = new BackupManifestFileEntry(info.Length, sha);
    }

    private static async Task AddBytesToArchiveAsync(
        ZipArchive archive,
        byte[] data,
        string entryName,
        IDictionary<string, BackupManifestFileEntry> manifest,
        CancellationToken cancellationToken)
    {
        var sha = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        await using var dest = entry.Open();
        await dest.WriteAsync(data, cancellationToken);
        manifest[entryName] = new BackupManifestFileEntry(data.LongLength, sha);
    }

    private static async Task<string> ComputeSha256HexAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task CopyBoundedToFileAsync(
        Stream source,
        string destinationPath,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        await using var dest = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        var buffer = new byte[81920];
        long total = 0;

        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new DomainValidationException(
                    $"Das Backup-Archiv überschreitet das maximale Wiederherstellungslimit von {maxBytes / (1024L * 1024L)} MB.");
            }

            await dest.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        if (total == 0)
        {
            throw new DomainValidationException("Das hochgeladene Backup-Archiv ist leer.");
        }
    }

    private static void ExtractZipSafely(string zipPath, string destinationDir, long maxTotalUncompressedBytes)
    {
        var destRootFull = Path.GetFullPath(destinationDir);
        var destRootWithSep = destRootFull.EndsWith(Path.DirectorySeparatorChar)
            ? destRootFull
            : destRootFull + Path.DirectorySeparatorChar;

        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            if (archive.Entries.Count > MaxZipEntries)
            {
                throw new DomainValidationException("Das Backup-Archiv enthält zu viele Einträge.");
            }

            long totalExtracted = 0;
            var buffer = new byte[81920];
            var seenEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in archive.Entries)
            {
                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.EndsWith('/'))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(normalized)
                    || normalized.Contains("..", StringComparison.Ordinal)
                    || normalized.StartsWith('/')
                    || !seenEntries.Add(normalized))
                {
                    throw new DomainValidationException("Unsicherer oder doppelter Pfad im Backup-Archiv erkannt.");
                }

                var targetPath = Path.GetFullPath(Path.Combine(destRootFull, normalized.Replace('/', Path.DirectorySeparatorChar)));
                if (!targetPath.StartsWith(destRootWithSep, StringComparison.Ordinal))
                {
                    throw new DomainValidationException("Unsicherer Pfad im Backup-Archiv erkannt.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                using var input = entry.Open();
                using var output = File.Create(targetPath);

                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    totalExtracted += read;
                    if (totalExtracted > maxTotalUncompressedBytes)
                    {
                        throw new DomainValidationException("Entpackte Backup-Größe überschreitet das Sicherheitslimit.");
                    }

                    output.Write(buffer, 0, read);
                }
            }
        }
        catch (DomainValidationException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            throw new DomainValidationException("Die hochgeladene Datei ist kein gültiges ZIP-Archiv.");
        }
    }

    private static void CopyDirectory(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, file);
            var target = Path.Combine(destinationDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    [GeneratedRegex(@"^sentinel-backup-\d{8}-\d{6}Z\.zip$", RegexOptions.CultureInvariant)]
    private static partial Regex BackupFileNameRegex();

    private sealed record BackupManifest(
        string FormatVersion,
        DateTimeOffset CreatedAtUtc,
        string AppVersion,
        string LatestMigration,
        int PhotoCount,
        Dictionary<string, BackupManifestFileEntry> Files);

    private sealed record BackupManifestFileEntry(
        long SizeBytes,
        string Sha256);
}
