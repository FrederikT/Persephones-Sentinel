using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

/// <summary>
/// Persisted metadata for a plant photo whose binary files live in local persistent storage
/// (PS-IM-001..008, PS-RU-016, ADR 0004).
/// </summary>
public sealed class PlantPhoto
{
    public const int MaxOriginalFileNameLength = 255;
    public const int MaxStorageKeyLength = 260;
    public const int MaxContentTypeLength = 64;
    public const int MaxNotesLength = 2000;

    private static readonly DateTimeOffset MinCapturedAtUtc = new(1990, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private PlantPhoto()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public Guid? CareEventId { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string StorageKey { get; private set; } = string.Empty;
    public string ThumbnailKey { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public long ThumbnailSizeBytes { get; private set; }
    public int? WidthPx { get; private set; }
    public int? HeightPx { get; private set; }
    public string Sha256Hex { get; private set; } = string.Empty;

    /// <summary>
    /// Chronological capture timestamp (PS-RU-016). Separate from <see cref="UploadedAtUtc"/>.
    /// </summary>
    public DateTimeOffset CapturedAtUtc { get; private set; }

    /// <summary>
    /// Server UTC timestamp when the file was uploaded.
    /// </summary>
    public DateTimeOffset UploadedAtUtc { get; private set; }

    public string? Notes { get; private set; }

    public Plant? Plant { get; private set; }
    public CareEvent? CareEvent { get; private set; }

    public static PlantPhoto Create(
        Guid id,
        Guid plantId,
        Guid? careEventId,
        string originalFileName,
        string storageKey,
        string thumbnailKey,
        string contentType,
        long fileSizeBytes,
        long thumbnailSizeBytes,
        int? widthPx,
        int? heightPx,
        string sha256Hex,
        DateTimeOffset? capturedAtUtc,
        DateTimeOffset uploadedAtUtc,
        string? notes)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Foto-ID ist erforderlich.");
        }

        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        var normalizedFileName = NormalizeFileName(originalFileName);
        var normalizedStorageKey = NormalizeRequiredKey(storageKey, "Speicherpfad");
        var normalizedThumbnailKey = NormalizeRequiredKey(thumbnailKey, "Vorschaupfad");
        var normalizedContentType = NormalizeContentType(contentType);

        if (fileSizeBytes <= 0)
        {
            throw new DomainValidationException("Die hochgeladene Fotodatei darf nicht leer sein.");
        }

        if (thumbnailSizeBytes < 0)
        {
            throw new DomainValidationException("Ungültige Vorschaubildgröße.");
        }

        var normalizedSha = (sha256Hex ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedSha.Length != 64 || !normalizedSha.All(Uri.IsHexDigit))
        {
            throw new DomainValidationException("Ungültige SHA-256-Prüfsumme.");
        }

        var uploaded = uploadedAtUtc.ToUniversalTime();
        ValidateMetadataInputs(capturedAtUtc, uploaded, notes);
        var captured = (capturedAtUtc ?? uploaded).ToUniversalTime();

        return new PlantPhoto
        {
            Id = id,
            PlantId = plantId,
            CareEventId = careEventId,
            OriginalFileName = normalizedFileName,
            StorageKey = normalizedStorageKey,
            ThumbnailKey = normalizedThumbnailKey,
            ContentType = normalizedContentType,
            FileSizeBytes = fileSizeBytes,
            ThumbnailSizeBytes = thumbnailSizeBytes,
            WidthPx = widthPx is > 0 ? widthPx : null,
            HeightPx = heightPx is > 0 ? heightPx : null,
            Sha256Hex = normalizedSha,
            CapturedAtUtc = captured,
            UploadedAtUtc = uploaded,
            Notes = NormalizeOptionalNotes(notes)
        };
    }

    public static void ValidateMetadataInputs(
        DateTimeOffset? capturedAtUtc,
        DateTimeOffset referenceNowUtc,
        string? notes)
    {
        var refUtc = referenceNowUtc.ToUniversalTime();
        if (capturedAtUtc.HasValue)
        {
            ValidateCapturedAt(capturedAtUtc.Value.ToUniversalTime(), refUtc);
        }

        _ = NormalizeOptionalNotes(notes);
    }

    public void UpdateMetadata(
        DateTimeOffset? capturedAtUtc,
        Guid? careEventId,
        string? notes,
        DateTimeOffset nowUtc)
    {
        if (capturedAtUtc.HasValue)
        {
            var captured = capturedAtUtc.Value.ToUniversalTime();
            ValidateCapturedAt(captured, nowUtc.ToUniversalTime());
            CapturedAtUtc = captured;
        }

        CareEventId = careEventId;
        Notes = NormalizeOptionalNotes(notes);
    }

    private static void ValidateCapturedAt(DateTimeOffset captured, DateTimeOffset referenceNowUtc)
    {
        if (captured < MinCapturedAtUtc)
        {
            throw new DomainValidationException("Der Aufnahmezeitpunkt liegt unplausibel weit in der Vergangenheit.");
        }

        if (captured > referenceNowUtc.AddMinutes(5))
        {
            throw new DomainValidationException("Der Aufnahmezeitpunkt darf nicht in der Zukunft liegen.");
        }
    }

    private static string NormalizeFileName(string fileName)
    {
        var sanitized = (fileName ?? string.Empty).Trim().Replace('\\', '/');
        var baseName = Path.GetFileName(sanitized);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "photo";
        }

        return baseName.Length > MaxOriginalFileNameLength
            ? baseName[..MaxOriginalFileNameLength]
            : baseName;
    }

    private static string NormalizeRequiredKey(string key, string label)
    {
        var trimmed = (key ?? string.Empty).Trim().Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(trimmed)
            || trimmed.Length > MaxStorageKeyLength
            || trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.StartsWith('/'))
        {
            throw new DomainValidationException($"Ungültiger {label}.");
        }

        return trimmed;
    }

    private static string NormalizeContentType(string contentType)
    {
        var trimmed = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        if (trimmed is not ("image/jpeg" or "image/png" or "image/webp"))
        {
            throw new DomainValidationException(
                "Nur JPEG-, PNG- und WebP-Bilddateien werden unterstützt.");
        }

        return trimmed;
    }

    private static string? NormalizeOptionalNotes(string? notes)
    {
        var trimmed = notes?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxNotesLength)
        {
            throw new DomainValidationException($"Fotonotizen dürfen maximal {MaxNotesLength} Zeichen enthalten.");
        }

        return trimmed;
    }
}
