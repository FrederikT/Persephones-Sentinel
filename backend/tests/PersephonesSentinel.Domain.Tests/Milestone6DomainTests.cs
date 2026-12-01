using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone6DomainTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly string ValidSha = new('a', 64);

    [Fact]
    public void PlantPhoto_SeparatesCapturedAtAndUploadedAt_AndSanitizesFileName_PS_RU_016()
    {
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        var captured = BaseUtc.AddDays(-14);

        var photo = PlantPhoto.Create(
            photoId,
            plantId,
            careEventId: null,
            originalFileName: "../../evil/path/monstera_leaf.JPG",
            storageKey: $"originals/{plantId:D}/{photoId:D}.jpg",
            thumbnailKey: $"thumbnails/{plantId:D}/{photoId:D}.webp",
            contentType: "IMAGE/JPEG",
            fileSizeBytes: 123_456,
            thumbnailSizeBytes: 8_500,
            widthPx: 1600,
            heightPx: 1200,
            sha256Hex: ValidSha.ToUpperInvariant(),
            capturedAtUtc: captured,
            uploadedAtUtc: BaseUtc,
            notes: "  Neues Blatt entfaltet sich  ");

        Assert.Equal("monstera_leaf.JPG", photo.OriginalFileName);
        Assert.Equal("image/jpeg", photo.ContentType);
        Assert.Equal(ValidSha, photo.Sha256Hex);
        Assert.Equal(captured, photo.CapturedAtUtc);
        Assert.Equal(BaseUtc, photo.UploadedAtUtc);
        Assert.Equal("Neues Blatt entfaltet sich", photo.Notes);
    }

    [Fact]
    public void PlantPhoto_RejectsFutureCapturedAt_PathTraversalKeys_AndUnsupportedContentTypes()
    {
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();

        Assert.Throws<DomainValidationException>(() => PlantPhoto.Create(
            photoId, plantId, null, "test.jpg",
            $"originals/{plantId:D}/{photoId:D}.jpg", $"thumbnails/{plantId:D}/{photoId:D}.webp",
            "image/jpeg", 1024, 256, 100, 100, ValidSha,
            capturedAtUtc: BaseUtc.AddHours(1), uploadedAtUtc: BaseUtc, notes: null));

        Assert.Throws<DomainValidationException>(() => PlantPhoto.Create(
            photoId, plantId, null, "test.jpg",
            "../outside/escape.jpg", $"thumbnails/{plantId:D}/{photoId:D}.webp",
            "image/jpeg", 1024, 256, 100, 100, ValidSha,
            capturedAtUtc: null, uploadedAtUtc: BaseUtc, notes: null));

        Assert.Throws<DomainValidationException>(() => PlantPhoto.Create(
            photoId, plantId, null, "script.svg",
            $"originals/{plantId:D}/{photoId:D}.svg", $"thumbnails/{plantId:D}/{photoId:D}.webp",
            "image/svg+xml", 1024, 256, 100, 100, ValidSha,
            capturedAtUtc: null, uploadedAtUtc: BaseUtc, notes: null));
    }

    [Fact]
    public void PlantPhoto_UpdateMetadata_ValidatesCapturedAtAndUpdatesNotes()
    {
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        var careEventId = Guid.NewGuid();

        var photo = PlantPhoto.Create(
            photoId, plantId, null, "leaf.png",
            $"originals/{plantId:D}/{photoId:D}.png", $"thumbnails/{plantId:D}/{photoId:D}.webp",
            "image/png", 2048, 512, 400, 300, ValidSha,
            capturedAtUtc: null, uploadedAtUtc: BaseUtc, notes: null);

        Assert.Equal(BaseUtc, photo.CapturedAtUtc);

        photo.UpdateMetadata(BaseUtc.AddDays(-3), careEventId, "Nach dem Umtopfen", BaseUtc);
        Assert.Equal(BaseUtc.AddDays(-3), photo.CapturedAtUtc);
        Assert.Equal(careEventId, photo.CareEventId);
        Assert.Equal("Nach dem Umtopfen", photo.Notes);

        Assert.Throws<DomainValidationException>(() =>
            photo.UpdateMetadata(BaseUtc.AddDays(1), careEventId, "Zukunft", BaseUtc));
    }
}
