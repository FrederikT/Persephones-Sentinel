using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public sealed class PhotoMediaOptions
{
    public const string SectionName = "Sentinel:Media";
    public const int DefaultMaxUploadSizeMb = 15;
    public const int MinUploadSizeMb = 1;
    public const int MaxAllowedUploadSizeMb = 50;

    /// <summary>
    /// Root directory for persistent photo storage (originals + thumbnails).
    /// Defaults to "data/photos" locally and "/data/photos" in Docker.
    /// </summary>
    public string StorageRoot { get; set; } = "data/photos";

    /// <summary>
    /// Maximum allowed upload size per photo in megabytes (PS-IM-007).
    /// </summary>
    public int MaxUploadSizeMb { get; set; } = DefaultMaxUploadSizeMb;

    public int GetEffectiveMaxUploadSizeMb() =>
        Math.Clamp(MaxUploadSizeMb, MinUploadSizeMb, MaxAllowedUploadSizeMb);

    public long GetEffectiveMaxUploadSizeBytes() =>
        GetEffectiveMaxUploadSizeMb() * 1024L * 1024L;
}

public sealed record StoredPhotoResult(
    string StorageKey,
    string ThumbnailKey,
    string DetectedContentType,
    long FileSizeBytes,
    long ThumbnailSizeBytes,
    int? WidthPx,
    int? HeightPx,
    string Sha256Hex);

public sealed record PhotoFileStreamResult(
    Stream Stream,
    string ContentType,
    string DownloadFileName,
    long ContentLength);

public interface IPhotoStorage
{
    Task<StoredPhotoResult> SaveAsync(
        Guid plantId,
        Guid photoId,
        Stream content,
        long maxAllowedBytes,
        CancellationToken cancellationToken);

    Task<PhotoFileStreamResult?> OpenOriginalAsync(
        string storageKey,
        string contentType,
        string originalFileName,
        CancellationToken cancellationToken);

    Task<PhotoFileStreamResult?> OpenThumbnailAsync(
        string thumbnailKey,
        string originalFileName,
        CancellationToken cancellationToken);

    Task<bool> RegenerateThumbnailAsync(
        string storageKey,
        string thumbnailKey,
        CancellationToken cancellationToken);

    Task DeleteFilesAsync(
        string storageKey,
        string thumbnailKey,
        CancellationToken cancellationToken);
}

public interface IPlantPhotoRepository
{
    Task<IReadOnlyList<PlantPhoto>> ListByPlantAsync(Guid plantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlantPhoto>> ListAllAsync(CancellationToken cancellationToken);
    Task<PlantPhoto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, Guid>> GetPrimaryPhotoIdsForPlantsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken);
    Task AddAsync(PlantPhoto photo, CancellationToken cancellationToken);
    Task RemoveAsync(PlantPhoto photo, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
