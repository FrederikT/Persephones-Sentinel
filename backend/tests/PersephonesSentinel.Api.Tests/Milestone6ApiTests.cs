using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using PersephonesSentinel.Application.Photos;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Enums;
using SkiaSharp;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone6ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly List<string> _tempDbPaths = [];
    private readonly List<string> _tempDirs = [];

    private (WebApplicationFactory<Program> Factory, string PhotoDir) CreateFactoryWithDir(int maxUploadSizeMb = 15)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m6-test-{Guid.NewGuid():N}.db");
        var photoDir = Path.Combine(Path.GetTempPath(), $"sentinel-m6-photos-{Guid.NewGuid():N}");
        _tempDbPaths.Add(dbPath);
        _tempDirs.Add(photoDir);

        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Notifications:SchedulerEnabled", "false");
                builder.UseSetting("Sentinel:Media:StorageRoot", photoDir);
                builder.UseSetting("Sentinel:Media:MaxUploadSizeMb", maxUploadSizeMb.ToString());
            });

        return (factory, photoDir);
    }

    private WebApplicationFactory<Program> CreateFactory(int maxUploadSizeMb = 15) =>
        CreateFactoryWithDir(maxUploadSizeMb).Factory;

    public void Dispose()
    {
        foreach (var path in _tempDbPaths)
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
    public async Task Photos_Upload_ChronologicalGallery_OriginalPreserved_Thumbnail_StorageSummary_AndDelete_QS_08()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        // Create two plants
        var monstera = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Monstera Foto", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var ficus = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Ficus Foto", "Ficus elastica", null, "Flur", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(monstera);
        Assert.NotNull(ficus);

        // Record a watering on each plant to test care-event linking (PS-IM-005)
        var monsteraWater = await (await client.PostAsJsonAsync(
            $"/api/v1/plants/{monstera.Id}/waterings",
            new RecordWateringRequest(null, 200, "Gegossen"),
            JsonOptions)).Content.ReadFromJsonAsync<CareEventDto>(JsonOptions);
        var ficusWater = await (await client.PostAsJsonAsync(
            $"/api/v1/plants/{ficus.Id}/waterings",
            new RecordWateringRequest(null, 150, "Gegossen"),
            JsonOptions)).Content.ReadFromJsonAsync<CareEventDto>(JsonOptions);
        Assert.NotNull(monsteraWater);
        Assert.NotNull(ficusWater);

        var pngBytes = CreateTestImageBytes(640, 480, SKEncodedImageFormat.Png);
        var jpgBytes = CreateTestImageBytes(800, 600, SKEncodedImageFormat.Jpeg);

        // 1) Upload newer photo first (today - 1 day)
        var newerCaptured = DateTimeOffset.UtcNow.AddDays(-1);
        var newerPhoto = await UploadAsync(client, monstera.Id, pngBytes, "newer.png", "image/png", newerCaptured, monsteraWater.Id, "Neues Blatt");
        Assert.Equal(HttpStatusCode.Created, newerPhoto.StatusCode);
        var newerDto = await newerPhoto.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.NotNull(newerDto);
        Assert.Equal("image/png", newerDto.ContentType);
        Assert.Equal(pngBytes.LongLength, newerDto.FileSizeBytes);
        Assert.Equal(640, newerDto.WidthPx);
        Assert.Equal(480, newerDto.HeightPx);
        Assert.Equal(monsteraWater.Id, newerDto.CareEventId);

        // 2) Upload older-captured photo AFTERWARDS (today - 30 days) -> must sort second chronologically (PS-RU-016)
        var olderCaptured = DateTimeOffset.UtcNow.AddDays(-30);
        var olderPhoto = await UploadAsync(client, monstera.Id, jpgBytes, "older.jpg", "image/jpeg", olderCaptured, null, "Kaufzustand");
        Assert.Equal(HttpStatusCode.Created, olderPhoto.StatusCode);
        var olderDto = await olderPhoto.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.NotNull(olderDto);
        Assert.Equal("image/jpeg", olderDto.ContentType);

        var gallery = await client.GetFromJsonAsync<List<PlantPhotoDto>>($"/api/v1/plants/{monstera.Id}/photos", JsonOptions);
        Assert.NotNull(gallery);
        Assert.Equal(2, gallery.Count);
        Assert.Equal(newerDto.Id, gallery[0].Id);
        Assert.Equal(olderDto.Id, gallery[1].Id);

        // 3) Original file is preserved bit-for-bit, thumbnail is served as WebP (PS-IM-002)
        var origRes = await client.GetAsync(newerDto.OriginalUrl);
        origRes.EnsureSuccessStatusCode();
        Assert.Equal("image/png", origRes.Content.Headers.ContentType?.MediaType);
        var downloadedOrig = await origRes.Content.ReadAsByteArrayAsync();
        Assert.Equal(pngBytes, downloadedOrig);

        var thumbRes = await client.GetAsync(newerDto.ThumbnailUrl);
        thumbRes.EnsureSuccessStatusCode();
        Assert.Equal("image/webp", thumbRes.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", thumbRes.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(thumbRes.Headers.Contains("Content-Security-Policy"));
        var thumbBytes = await thumbRes.Content.ReadAsByteArrayAsync();
        Assert.True(thumbBytes.Length > 12);
        // Verify WebP magic bytes (RIFF....WEBP) and scaled dimensions (640x480 -> 480x360)
        Assert.Equal((byte)'R', thumbBytes[0]);
        Assert.Equal((byte)'W', thumbBytes[8]);
        using (var decodedThumb = SKBitmap.Decode(thumbBytes))
        {
            Assert.NotNull(decodedThumb);
            Assert.Equal(480, decodedThumb!.Width);
            Assert.Equal(360, decodedThumb.Height);
        }

        // 4) PrimaryPhotoId populated on plant overview & detail (PS-UI-002)
        var plants = await client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        var monsteraSummary = plants!.Single(p => p.Id == monstera.Id);
        Assert.Equal(newerDto.Id, monsteraSummary.PrimaryPhotoId);
        Assert.Equal($"/api/v1/photos/{newerDto.Id}/thumbnail", monsteraSummary.PrimaryPhotoThumbnailUrl);

        // 5) Linking a CareEvent belonging to ANOTHER plant is rejected (400)
        var crossPlantRes = await UploadAsync(client, monstera.Id, pngBytes, "badlink.png", "image/png", null, ficusWater.Id, null);
        Assert.Equal(HttpStatusCode.BadRequest, crossPlantRes.StatusCode);

        // 6) Update photo metadata (PS-IM-004, PS-RU-016)
        var updateRes = await client.PutAsJsonAsync(
            $"/api/v1/photos/{olderDto.Id}",
            new UpdatePlantPhotoRequest(DateTimeOffset.UtcNow.AddDays(-25), monsteraWater.Id, "Korrigierte Notiz"),
            JsonOptions);
        updateRes.EnsureSuccessStatusCode();
        var updatedPhoto = await updateRes.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.Equal("Korrigierte Notiz", updatedPhoto!.Notes);
        Assert.Equal(monsteraWater.Id, updatedPhoto.CareEventId);

        // 7) Storage summary (PS-IM-008)
        var summary = await client.GetFromJsonAsync<PhotoStorageSummaryDto>("/api/v1/photos/storage-summary", JsonOptions);
        Assert.NotNull(summary);
        Assert.Equal(2, summary.TotalPhotoCount);
        Assert.Equal(pngBytes.LongLength + jpgBytes.LongLength, summary.TotalOriginalBytes);
        Assert.True(summary.TotalThumbnailBytes > 0);
        Assert.Equal(15, summary.MaxUploadSizeMb);
        Assert.Single(summary.ByPlant);

        // 8) Delete photo removes DB record and file (404 afterwards)
        var deleteRes = await client.DeleteAsync($"/api/v1/photos/{olderDto.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);
        var missingRes = await client.GetAsync(olderDto.OriginalUrl);
        Assert.Equal(HttpStatusCode.NotFound, missingRes.StatusCode);
    }

    [Fact]
    public async Task Photos_RejectsSpoofedContent_AndEnforcesConfiguredMaxUploadSizeMb_PS_IM_007()
    {
        await using var factory = CreateFactory(maxUploadSizeMb: 1);
        var client = factory.CreateClient();

        var plant = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Sicherheitstest", "Pothos", null, "Büro", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plant);

        // Spoofed HTML file disguised as .jpg -> rejected by magic-byte validation!
        var fakeHtml = System.Text.Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>");
        var spoofRes = await UploadAsync(client, plant.Id, fakeHtml, "evil.jpg", "image/jpeg", null, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, spoofRes.StatusCode);

        // Oversized payload (> 1 MB configured limit) -> rejected!
        var oversized = new byte[1024 * 1024 + 512];
        oversized[0] = 0xFF;
        oversized[1] = 0xD8;
        oversized[2] = 0xFF;
        var sizeRes = await UploadAsync(client, plant.Id, oversized, "huge.jpg", "image/jpeg", null, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, sizeRes.StatusCode);

        // Gallery must still be empty
        var gallery = await client.GetFromJsonAsync<List<PlantPhotoDto>>($"/api/v1/plants/{plant.Id}/photos", JsonOptions);
        Assert.Empty(gallery!);
    }

    [Fact]
    public async Task Photos_PhysicalFileCleanup_WebpUpload_SpoofedHeader_CorruptBytes_PutValidation_AndThumbnailFallback()
    {
        var (factory, photoDir) = CreateFactoryWithDir(maxUploadSizeMb: 15);
        await using var _ = factory;
        var client = factory.CreateClient();

        var plantA = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Calathea", "Goeppertia orbifolia", null, "Bad", SubstrateType.AroidMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var plantB = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Alocasia", "Alocasia frydek", null, "Wohnzimmer", SubstrateType.AroidMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var waterB = await (await client.PostAsJsonAsync(
            $"/api/v1/plants/{plantB!.Id}/waterings",
            new RecordWateringRequest(null, 100, null),
            JsonOptions)).Content.ReadFromJsonAsync<CareEventDto>(JsonOptions);

        // 1) WebP upload succeeds with bit-for-bit original preservation
        var webpBytes = CreateTestImageBytes(300, 200, SKEncodedImageFormat.Webp);
        var webpRes = await UploadAsync(client, plantA!.Id, webpBytes, "leaf.webp", "image/webp", DateTimeOffset.UtcNow.AddDays(-5), null, "WebP");
        Assert.Equal(HttpStatusCode.Created, webpRes.StatusCode);
        var webpDto = await webpRes.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.Equal("image/webp", webpDto!.ContentType);

        // Verify physical original & thumbnail files exist on disk
        var origPath = Path.Combine(photoDir, "originals", plantA.Id.ToString("D"), $"{webpDto.Id:D}.webp");
        var thumbPath = Path.Combine(photoDir, "thumbnails", plantA.Id.ToString("D"), $"{webpDto.Id:D}.webp");
        Assert.True(File.Exists(origPath));
        Assert.True(File.Exists(thumbPath));

        // 2) Missing thumbnail falls back to original file (200 OK)
        File.Delete(thumbPath);
        var fallbackRes = await client.GetAsync(webpDto.ThumbnailUrl);
        Assert.Equal(HttpStatusCode.OK, fallbackRes.StatusCode);

        // 3) Valid PNG sent with spoofed image/jpeg header is detected and stored as image/png
        var pngBytes = CreateTestImageBytes(200, 200, SKEncodedImageFormat.Png);
        var spoofHeaderRes = await UploadAsync(client, plantA.Id, pngBytes, "fake.jpg", "image/jpeg", DateTimeOffset.UtcNow.AddDays(-10), null, null);
        Assert.Equal(HttpStatusCode.Created, spoofHeaderRes.StatusCode);
        var pngDto = await spoofHeaderRes.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.Equal("image/png", pngDto!.ContentType);

        // 4) Corrupted JPEG (valid magic bytes, garbage body) and 0-byte file rejected (400)
        var corruptJpg = new byte[] { 0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02, 0x03, 0x04 };
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, plantA.Id, corruptJpg, "bad.jpg", "image/jpeg", null, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, plantA.Id, [], "empty.png", "image/png", null, null, null)).StatusCode);

        // 5) Future capturedAtUtc rejected before writing any orphaned files
        var filesBeforeBadMeta = Directory.GetFiles(photoDir, "*", SearchOption.AllDirectories).Length;
        var badMetaRes = await UploadAsync(client, plantA.Id, pngBytes, "future.png", "image/png", DateTimeOffset.UtcNow.AddHours(2), null, null);
        Assert.Equal(HttpStatusCode.BadRequest, badMetaRes.StatusCode);
        var filesAfterBadMeta = Directory.GetFiles(photoDir, "*", SearchOption.AllDirectories).Length;
        Assert.Equal(filesBeforeBadMeta, filesAfterBadMeta);

        // 6) PUT rejects cross-plant CareEventId & future CapturedAtUtc; valid capture-date edit reorders & updates PrimaryPhotoId while keeping UploadedAtUtc immutable
        var badPutEvent = await client.PutAsJsonAsync(
            $"/api/v1/photos/{pngDto.Id}",
            new UpdatePlantPhotoRequest(null, waterB!.Id, null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badPutEvent.StatusCode);

        var origUploadedAt = pngDto.UploadedAtUtc;
        var promotedCaptured = DateTimeOffset.UtcNow.AddMinutes(-1);
        var promoteRes = await client.PutAsJsonAsync(
            $"/api/v1/photos/{pngDto.Id}",
            new UpdatePlantPhotoRequest(promotedCaptured, null, "Jetzt neuestes Foto"),
            JsonOptions);
        promoteRes.EnsureSuccessStatusCode();
        var promotedDto = await promoteRes.Content.ReadFromJsonAsync<PlantPhotoDto>(JsonOptions);
        Assert.Equal(origUploadedAt, promotedDto!.UploadedAtUtc);

        var detailA = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantA.Id}", JsonOptions);
        Assert.Equal(pngDto.Id, detailA!.PrimaryPhotoId);

        // 7) Deleting photo physically removes files from disk and PrimaryPhotoId falls back to remaining photo
        var delPng = await client.DeleteAsync($"/api/v1/photos/{pngDto.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delPng.StatusCode);
        Assert.False(File.Exists(Path.Combine(photoDir, "originals", plantA.Id.ToString("D"), $"{pngDto.Id:D}.png")));
        Assert.False(File.Exists(Path.Combine(photoDir, "thumbnails", plantA.Id.ToString("D"), $"{pngDto.Id:D}.webp")));

        var detailAfterDel = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantA.Id}", JsonOptions);
        Assert.Equal(webpDto.Id, detailAfterDel!.PrimaryPhotoId);
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        Guid plantId,
        byte[] bytes,
        string fileName,
        string contentType,
        DateTimeOffset? capturedAtUtc,
        Guid? careEventId,
        string? notes)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);

        if (capturedAtUtc.HasValue)
        {
            form.Add(new StringContent(capturedAtUtc.Value.ToString("O")), "capturedAtUtc");
        }

        if (careEventId.HasValue)
        {
            form.Add(new StringContent(careEventId.Value.ToString()), "careEventId");
        }

        if (notes is not null)
        {
            form.Add(new StringContent(notes), "notes");
        }

        return await client.PostAsync($"/api/v1/plants/{plantId}/photos", form);
    }

    private static byte[] CreateTestImageBytes(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(46, 125, 50));
            using var paint = new SKPaint { Color = new SKColor(200, 230, 201), IsAntialias = true };
            canvas.DrawCircle(width / 2f, height / 2f, Math.Min(width, height) / 3f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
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
