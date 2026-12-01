namespace PersephonesSentinel.Application.Photos;

public sealed record PlantPhotoDto(
    Guid Id,
    Guid PlantId,
    Guid? CareEventId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    long ThumbnailSizeBytes,
    int? WidthPx,
    int? HeightPx,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset UploadedAtUtc,
    string? Notes,
    string OriginalUrl,
    string ThumbnailUrl);

public sealed record UpdatePlantPhotoRequest(
    DateTimeOffset? CapturedAtUtc,
    Guid? CareEventId,
    string? Notes);

public sealed record PlantPhotoStorageBreakdownDto(
    Guid PlantId,
    string PlantLabel,
    int PhotoCount,
    long OriginalBytes,
    long ThumbnailBytes);

public sealed record PhotoStorageSummaryDto(
    int TotalPhotoCount,
    long TotalOriginalBytes,
    long TotalThumbnailBytes,
    long TotalBytes,
    int MaxUploadSizeMb,
    IReadOnlyList<PlantPhotoStorageBreakdownDto> ByPlant);
