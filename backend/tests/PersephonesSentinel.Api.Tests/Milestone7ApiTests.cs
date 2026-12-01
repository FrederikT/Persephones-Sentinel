using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using PersephonesSentinel.Application.Auth;
using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Application.Photos;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Infrastructure.Security;
using SkiaSharp;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone7ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly List<string> _tempFiles = [];
    private readonly List<string> _tempDirs = [];

    private WebApplicationFactory<Program> CreateFactory(string authMode = "LocalTrusted", int retentionCount = 14)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m7-test-{Guid.NewGuid():N}.db");
        var photoDir = Path.Combine(Path.GetTempPath(), $"sentinel-m7-photos-{Guid.NewGuid():N}");
        var backupDir = Path.Combine(Path.GetTempPath(), $"sentinel-m7-backups-{Guid.NewGuid():N}");
        _tempFiles.Add(dbPath);
        _tempDirs.Add(photoDir);
        _tempDirs.Add(backupDir);

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Notifications:SchedulerEnabled", "false");
                builder.UseSetting("Sentinel:Backups:AutoBackupEnabled", "false");
                builder.UseSetting("Sentinel:Backups:BackupRoot", backupDir);
                builder.UseSetting("Sentinel:Backups:RetentionCount", retentionCount.ToString());
                builder.UseSetting("Sentinel:Media:StorageRoot", photoDir);
                builder.UseSetting("Sentinel:Security:AuthMode", authMode);
                builder.UseSetting("Sentinel:Security:RequireHttpsCookie", "false");
            });
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var path in _tempFiles)
        {
            TryDeleteFile(path);
            TryDeleteFile($"{path}-wal");
            TryDeleteFile($"{path}-shm");
        }

        foreach (var dir in _tempDirs)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
            catch
            {
                // Ignore temp cleanup locks.
            }
        }
    }

    [Fact]
    public async Task BackupAndRestore_FullRoundtrip_OnFreshInstance_AndRejectsTamperedArchive_QS_09_PS_RU_017()
    {
        // --- Instance A: populate plant (with moss pole), waterings, and photo ---
        byte[] backupZipBytes;
        Guid plantId;
        Guid photoId;
        byte[] originalPngBytes = CreateTestPngBytes(320, 240);

        await using (var factoryA = CreateFactory())
        {
            var clientA = factoryA.CreateClient();

            var created = await (await clientA.PostAsJsonAsync(
                "/api/v1/plants",
                new CreatePlantRequest("Monstera Backup", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, "Wertvolle Pflanze", HasMossPole: true, MossPoleSubstrateType: SubstrateType.SphagnumMoss, MossPoleCheckIntervalDays: 3),
                JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
            Assert.NotNull(created);
            plantId = created.Id;

            await clientA.PostAsJsonAsync($"/api/v1/plants/{plantId}/waterings", new RecordWateringRequest(null, 250, "Topf", CareTarget.Pot), JsonOptions);
            await clientA.PostAsJsonAsync($"/api/v1/plants/{plantId}/waterings", new RecordWateringRequest(null, 100, "Stab", CareTarget.MossPole), JsonOptions);

            using var photoForm = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(originalPngBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            photoForm.Add(fileContent, "file", "monstera.png");
            photoForm.Add(new StringContent("Backup-Foto"), "notes");
            var photoRes = await clientA.PostAsync($"/api/v1/plants/{plantId}/photos", photoForm);
            Assert.Equal(HttpStatusCode.Created, photoRes.StatusCode);
            var photoDto = await photoRes.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
            photoId = photoDto!.Id;

            // Create full backup
            var backupRes = await clientA.PostAsync("/api/v1/backups", null);
            Assert.Equal(HttpStatusCode.Created, backupRes.StatusCode);
            var backupInfo = await backupRes.Content.ReadFromJsonAsync<BackupArchiveInfoDto>(JsonOptions);
            Assert.NotNull(backupInfo);
            Assert.Equal(1, backupInfo.PhotoCount);
            Assert.Equal("1.0", backupInfo.FormatVersion);

            // Download backup archive
            var dlRes = await clientA.GetAsync(backupInfo.DownloadUrl);
            dlRes.EnsureSuccessStatusCode();
            backupZipBytes = await dlRes.Content.ReadAsByteArrayAsync();
            Assert.True(backupZipBytes.Length > 200);
        }

        // --- Instance B: completely fresh empty DB & empty photo directory ---
        await using (var factoryB = CreateFactory())
        {
            var clientB = factoryB.CreateClient();

            // Initially empty
            var emptyList = await clientB.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
            Assert.Empty(emptyList!);

            // 1) Tampered archive (corrupted byte in export.json) MUST be rejected with 400 BEFORE touching live DB (PS-RU-017)
            var tamperedBytes = TamperZipEntry(backupZipBytes, "export.json");
            using (var badForm = new MultipartFormDataContent())
            {
                badForm.Add(new ByteArrayContent(tamperedBytes), "file", "tampered.zip");
                var badRestoreRes = await clientB.PostAsync("/api/v1/backups/restore", badForm);
                Assert.Equal(HttpStatusCode.BadRequest, badRestoreRes.StatusCode);
            }

            // Still empty after rejected restore
            Assert.Empty((await clientB.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions))!);

            // 2) Valid restore succeeds and restores DB + moss pole + original photo + regenerates WebP thumbnail (QS-09)
            using (var goodForm = new MultipartFormDataContent())
            {
                goodForm.Add(new ByteArrayContent(backupZipBytes), "file", "sentinel-backup.zip");
                var restoreRes = await clientB.PostAsync("/api/v1/backups/restore", goodForm);
                restoreRes.EnsureSuccessStatusCode();
                var restoreResult = await restoreRes.Content.ReadFromJsonAsync<RestoreBackupResultDto>(JsonOptions);
                Assert.NotNull(restoreResult);
                Assert.Equal(1, restoreResult.RestoredPhotoCount);
                Assert.Equal("1.0", restoreResult.FormatVersion);
            }

            var restoredDetail = await clientB.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantId}", JsonOptions);
            Assert.NotNull(restoredDetail);
            Assert.Equal("Monstera Backup", restoredDetail.Nickname);
            Assert.True(restoredDetail.HasMossPole);
            Assert.Equal(2, restoredDetail.CareEvents.Count);
            Assert.Equal(photoId, restoredDetail.PrimaryPhotoId);

            // Original photo matches bit-for-bit
            var origRes = await clientB.GetAsync($"/api/v1/photos/{photoId}/original");
            origRes.EnsureSuccessStatusCode();
            Assert.Equal(originalPngBytes, await origRes.Content.ReadAsByteArrayAsync());

            // Thumbnail is lazily regenerated as WebP!
            var thumbRes = await clientB.GetAsync($"/api/v1/photos/{photoId}/thumbnail");
            thumbRes.EnsureSuccessStatusCode();
            Assert.Equal("image/webp", thumbRes.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Exports_CareHistory_JsonAndCsv_NeutralizesFormulas_PS_DA_008()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var plant = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("=HYPERLINK(\"http://evil\")", "Ficus", null, "Büro", SubstrateType.UniversalPottingMix, null, null, HasMossPole: true),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);

        await client.PostAsJsonAsync($"/api/v1/plants/{plant!.Id}/waterings", new RecordWateringRequest(null, 120, "+formula", CareTarget.MossPole), JsonOptions);

        var jsonExport = await client.GetFromJsonAsync<CareHistoryExportPayloadDto>("/api/v1/exports/care-history?format=json", JsonOptions);
        Assert.NotNull(jsonExport);
        Assert.Equal(1, jsonExport.CareEventCount);
        Assert.Equal("MossPole", jsonExport.Events[0].Target);

        var csvRes = await client.GetAsync("/api/v1/exports/care-history?format=csv");
        csvRes.EnsureSuccessStatusCode();
        Assert.Equal("text/csv", csvRes.Content.Headers.ContentType?.MediaType);
        var csvText = await csvRes.Content.ReadAsStringAsync();
        Assert.Contains("'=HYPERLINK", csvText);
        Assert.Contains("'+formula", csvText);
        Assert.Contains("MossPole", csvText);

        var badFormat = await client.GetAsync("/api/v1/exports/care-history?format=xml");
        Assert.Equal(HttpStatusCode.BadRequest, badFormat.StatusCode);
    }

    [Fact]
    public async Task AuthMode_Required_EnforcesSessionCookie_SetupOnce_Login_ChangePassword_AndLogout_PS_SC_001()
    {
        await using var factory = CreateFactory(authMode: "Required");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // 1) Unauthenticated access to API is rejected with 401
        var unauthPlants = await client.GetAsync("/api/v1/plants");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthPlants.StatusCode);

        // Status endpoint is anonymous
        var status = await client.GetFromJsonAsync<AuthStatusDto>("/api/v1/auth/status", JsonOptions);
        Assert.NotNull(status);
        Assert.True(status.IsAuthRequired);
        Assert.False(status.IsAuthenticated);
        Assert.False(status.HasConfiguredUser);

        // 2) Initial admin setup succeeds once and sets session cookie
        var setupRes = await client.PostAsJsonAsync(
            "/api/v1/auth/setup",
            new SetupAdminRequest("sentinel_admin", "Admin", "SuperSecurePass123!"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, setupRes.StatusCode);

        // Second setup attempt is rejected (409 Conflict)
        var secondSetup = await client.PostAsJsonAsync(
            "/api/v1/auth/setup",
            new SetupAdminRequest("attacker", "Attacker", "AnotherPassword123!"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, secondSetup.StatusCode);

        // Authenticated request now succeeds
        var authPlants = await client.GetAsync("/api/v1/plants");
        Assert.Equal(HttpStatusCode.OK, authPlants.StatusCode);

        // 3) Change password works
        var changePw = await client.PostAsJsonAsync(
            "/api/v1/auth/change-password",
            new ChangePasswordRequest("SuperSecurePass123!", "NewStrongPassword456!"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.NoContent, changePw.StatusCode);

        // 4) Logout revokes session -> 401 again
        var logoutRes = await client.PostAsync("/api/v1/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logoutRes.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/plants")).StatusCode);

        // 5) Old password rejected, new password accepted
        var badLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("sentinel_admin", "SuperSecurePass123!"), JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var goodLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("sentinel_admin", "NewStrongPassword456!"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, goodLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plants")).StatusCode);
    }

    [Fact]
    public async Task Backups_RetentionPruning_Delete_PathTraversal_ZipSlip_CorruptSqlite_AndPopulatedPreserve()
    {
        await using var factory = CreateFactory(retentionCount: 2);
        var client = factory.CreateClient();

        // Populate a plant so we can verify rejected restores leave live data untouched
        var livePlant = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Live Pflanze", "Monstera", null, "Wohnzimmer", SubstrateType.AroidMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(livePlant);

        // 1) Create 3 rapid consecutive backups with retentionCount=2 -> only 2 newest remain (tests collision while-loop + EnforceRetention)
        var b1 = await (await client.PostAsync("/api/v1/backups", null)).Content.ReadFromJsonAsync<BackupArchiveInfoDto>(JsonOptions);
        var b2 = await (await client.PostAsync("/api/v1/backups", null)).Content.ReadFromJsonAsync<BackupArchiveInfoDto>(JsonOptions);
        var b3 = await (await client.PostAsync("/api/v1/backups", null)).Content.ReadFromJsonAsync<BackupArchiveInfoDto>(JsonOptions);
        Assert.NotNull(b1);
        Assert.NotNull(b2);
        Assert.NotNull(b3);
        Assert.NotEqual(b1.FileName, b2.FileName);
        Assert.NotEqual(b2.FileName, b3.FileName);

        var list = await client.GetFromJsonAsync<List<BackupArchiveInfoDto>>("/api/v1/backups", JsonOptions);
        Assert.Equal(2, list!.Count);
        Assert.DoesNotContain(list, b => b.FileName == b1.FileName);

        // 2) Delete backup -> 204, then 404 on download; invalid filename -> 400
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/backups/{b2.FileName}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/backups/{b2.FileName}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/backups/evil.zip")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync("/api/v1/backups/evil.zip")).StatusCode);

        // 3) Zip-Slip archive rejected with 400
        var zipSlipBytes = CreateZipWithEntries(new Dictionary<string, byte[]>
        {
            ["../outside.txt"] = Encoding.UTF8.GetBytes("pwned")
        });
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new ByteArrayContent(zipSlipBytes), "file", "slip.zip");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/backups/restore", form)).StatusCode);
        }

        // 4) Corrupt SQLite with valid matching SHA-256 in manifest rejected with 400 (PRAGMA integrity_check)
        var garbageDb = Encoding.UTF8.GetBytes("NOT_A_VALID_SQLITE_DATABASE_AT_ALL");
        var garbageSha = Convert.ToHexString(SHA256.HashData(garbageDb)).ToLowerInvariant();
        var manifestJson = JsonSerializer.Serialize(new
        {
            formatVersion = "1.0",
            createdAtUtc = DateTimeOffset.UtcNow,
            appVersion = "1.0.0",
            latestMigration = "test",
            photoCount = 0,
            files = new Dictionary<string, object>
            {
                ["database.sqlite"] = new { sizeBytes = garbageDb.Length, sha256 = garbageSha }
            }
        });
        var corruptDbZip = CreateZipWithEntries(new Dictionary<string, byte[]>
        {
            ["database.sqlite"] = garbageDb,
            ["manifest.json"] = Encoding.UTF8.GetBytes(manifestJson)
        });
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new ByteArrayContent(corruptDbZip), "file", "corrupt.zip");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/backups/restore", form)).StatusCode);
        }

        // Live populated plant MUST still exist intact after rejected restores!
        var stillThere = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{livePlant.Id}", JsonOptions);
        Assert.Equal("Live Pflanze", stillThere!.Nickname);
    }

    [Fact]
    public async Task Auth_InvalidAuthModeFailsClosed_RequiredProtectsBackupsAndExports_SessionRevokedOnPasswordChange_AndPbkdf2Unit()
    {
        // 1) Invalid AuthMode fails closed on startup
        await using (var badFactory = CreateFactory(authMode: "InvalidMode"))
        {
            Assert.Throws<InvalidOperationException>(() => badFactory.CreateClient());
        }

        // 2) AuthMode=Required enforces 401 on sensitive endpoints, allows /health, revokes old cookie on password change, rejects whitespace passwords
        await using var factory = CreateFactory(authMode: "Required");
        var clientA = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var clientB = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientA.GetAsync("/api/v1/backups")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientA.GetAsync("/api/v1/exports/care-history?format=csv")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientA.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest("a", "NewStrongPassword123!"), JsonOptions)).StatusCode);

        // Whitespace-only password rejected
        Assert.Equal(HttpStatusCode.BadRequest, (await clientA.PostAsJsonAsync("/api/v1/auth/setup", new SetupAdminRequest("admin_user", null, "            "), JsonOptions)).StatusCode);

        // Setup on clientA, login on clientB (two active sessions)
        Assert.Equal(HttpStatusCode.Created, (await clientA.PostAsJsonAsync("/api/v1/auth/setup", new SetupAdminRequest("admin_user", "Admin", "InitialPass123!"), JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("admin_user", "InitialPass123!"), JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync("/api/v1/plants")).StatusCode);

        // Wrong current password rejected
        Assert.Equal(HttpStatusCode.BadRequest, (await clientA.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest("WrongPass123!", "RotatedPass456!"), JsonOptions)).StatusCode);

        // Change password on clientA -> clientA refreshed cookie works, clientB stale cookie is IMMEDIATELY revoked (401)!
        Assert.Equal(HttpStatusCode.NoContent, (await clientA.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest("InitialPass123!", "RotatedPass456!"), JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/api/v1/plants")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/v1/plants")).StatusCode);

        // Export never leaks password hashes (PS-SC-006)
        var exportJsonText = await (await clientA.GetAsync("/api/v1/exports/care-history?format=json")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("pbkdf2-sha256", exportJsonText, StringComparison.OrdinalIgnoreCase);

        // 3) Pbkdf2PasswordHasher unit checks & CSV semicolon/formula checks
        var hasher = new Pbkdf2PasswordHasher();
        var h1 = hasher.HashPassword("StrongPassword123!");
        var h2 = hasher.HashPassword("StrongPassword123!");
        Assert.NotEqual(h1, h2); // Unique random salt
        Assert.True(hasher.VerifyPassword("StrongPassword123!", h1));
        Assert.False(hasher.VerifyPassword("WrongPassword123!", h1));
        Assert.False(hasher.VerifyPassword("StrongPassword123!", "invalid-format"));

        Assert.Equal("\"a;b\"", CareHistoryExportService.EscapeCsv("a;b"));
        Assert.Equal("' =SUM(1,2)", CareHistoryExportService.EscapeCsv(" =SUM(1,2)").Trim('"'));
    }

    [Fact]
    public async Task Auth_SetupToken_EnforcedWhenConfigured()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m7-token-{Guid.NewGuid():N}.db");
        _tempFiles.Add(dbPath);

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Notifications:SchedulerEnabled", "false");
                builder.UseSetting("Sentinel:Backups:AutoBackupEnabled", "false");
                builder.UseSetting("Sentinel:Security:AuthMode", "Required");
                builder.UseSetting("Sentinel:Security:RequireHttpsCookie", "false");
                builder.UseSetting("Sentinel:Security:SetupToken", "my-secret-setup-token");
            });

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var status = await client.GetFromJsonAsync<AuthStatusDto>("/api/v1/auth/status", JsonOptions);
        Assert.True(status!.RequiresSetupToken);

        // Without X-Setup-Token -> 403 Forbidden
        var noTokenRes = await client.PostAsJsonAsync(
            "/api/v1/auth/setup",
            new SetupAdminRequest("token_admin", "Admin", "StrongPass123!"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, noTokenRes.StatusCode);

        // With valid X-Setup-Token -> 201 Created
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/setup")
        {
            Content = JsonContent.Create(new SetupAdminRequest("token_admin", "Admin", "StrongPass123!"), options: JsonOptions)
        };
        req.Headers.Add("X-Setup-Token", "my-secret-setup-token");
        var okRes = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, okRes.StatusCode);
    }

    private static byte[] CreateZipWithEntries(Dictionary<string, byte[]> entries)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var s = entry.Open();
                s.Write(data, 0, data.Length);
            }
        }
        return ms.ToArray();
    }

    private static byte[] TamperZipEntry(byte[] originalZip, string entryName)
    {
        using var ms = new MemoryStream();
        ms.Write(originalZip, 0, originalZip.Length);
        ms.Position = 0;

        using (var archive = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry(entryName)!;
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            writer.Write("{\"tampered\":true}");
        }

        return ms.ToArray();
    }

    private static byte[] CreateTestPngBytes(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(56, 142, 60));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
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
            // Ignore temp cleanup locks.
        }
    }
}
