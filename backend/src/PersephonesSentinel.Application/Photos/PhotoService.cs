using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Photos;

public sealed class PhotoService
{
    private readonly IPlantPhotoRepository _photoRepository;
    private readonly IPlantRepository _plantRepository;
    private readonly IPhotoStorage _storage;
    private readonly PhotoMediaOptions _mediaOptions;
    private readonly IClock _clock;

    public PhotoService(
        IPlantPhotoRepository photoRepository,
        IPlantRepository plantRepository,
        IPhotoStorage storage,
        PhotoMediaOptions mediaOptions,
        IClock clock)
    {
        _photoRepository = photoRepository;
        _plantRepository = plantRepository;
        _storage = storage;
        _mediaOptions = mediaOptions;
        _clock = clock;
    }

    public async Task<IReadOnlyList<PlantPhotoDto>> ListForPlantAsync(
        Guid plantId,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null)
        {
            throw new EntityNotFoundException("Pflanze", plantId);
        }

        var photos = await _photoRepository.ListByPlantAsync(plantId, cancellationToken);
        return photos.Select(MapDto).ToList();
    }

    public async Task<PlantPhotoDto> UploadAsync(
        Guid plantId,
        Stream content,
        string originalFileName,
        DateTimeOffset? capturedAtUtc,
        Guid? careEventId,
        string? notes,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null)
        {
            throw new EntityNotFoundException("Pflanze", plantId);
        }

        if (careEventId.HasValue && plant.CareEvents.All(e => e.Id != careEventId.Value))
        {
            throw new DomainValidationException(
                "Das verknüpfte Pflegeereignis gehört nicht zu dieser Pflanze.");
        }

        var nowUtc = _clock.UtcNow;
        // Validate metadata before decoding/writing files to disk.
        PlantPhoto.ValidateMetadataInputs(capturedAtUtc, nowUtc, notes);

        var photoId = Guid.NewGuid();
        var maxBytes = _mediaOptions.GetEffectiveMaxUploadSizeBytes();

        var stored = await _storage.SaveAsync(plantId, photoId, content, maxBytes, cancellationToken);

        try
        {
            var photo = PlantPhoto.Create(
                photoId,
                plantId,
                careEventId,
                originalFileName,
                stored.StorageKey,
                stored.ThumbnailKey,
                stored.DetectedContentType,
                stored.FileSizeBytes,
                stored.ThumbnailSizeBytes,
                stored.WidthPx,
                stored.HeightPx,
                stored.Sha256Hex,
                capturedAtUtc,
                nowUtc,
                notes);

            await _photoRepository.AddAsync(photo, cancellationToken);
            await _photoRepository.SaveChangesAsync(cancellationToken);

            return MapDto(photo);
        }
        catch
        {
            // Clean up written files if metadata validation or DB persistence fails.
            try
            {
                await _storage.DeleteFilesAsync(stored.StorageKey, stored.ThumbnailKey, CancellationToken.None);
            }
            catch
            {
                // Best-effort cleanup of orphaned files after DB failure.
            }

            throw;
        }
    }

    public async Task<PlantPhotoDto> UpdateMetadataAsync(
        Guid photoId,
        UpdatePlantPhotoRequest request,
        CancellationToken cancellationToken)
    {
        var photo = await _photoRepository.GetByIdAsync(photoId, cancellationToken);
        if (photo is null)
        {
            throw new EntityNotFoundException("Foto", photoId);
        }

        if (request.CareEventId.HasValue)
        {
            var plant = await _plantRepository.GetByIdAsync(photo.PlantId, cancellationToken);
            if (plant is null || plant.CareEvents.All(e => e.Id != request.CareEventId.Value))
            {
                throw new DomainValidationException(
                    "Das verknüpfte Pflegeereignis gehört nicht zur Pflanze dieses Fotos.");
            }
        }

        photo.UpdateMetadata(request.CapturedAtUtc, request.CareEventId, request.Notes, _clock.UtcNow);
        await _photoRepository.SaveChangesAsync(cancellationToken);
        return MapDto(photo);
    }

    public async Task<PhotoFileStreamResult> OpenOriginalAsync(Guid photoId, CancellationToken cancellationToken)
    {
        var photo = await _photoRepository.GetByIdAsync(photoId, cancellationToken);
        if (photo is null)
        {
            throw new EntityNotFoundException("Foto", photoId);
        }

        var file = await _storage.OpenOriginalAsync(
            photo.StorageKey,
            photo.ContentType,
            photo.OriginalFileName,
            cancellationToken);

        if (file is null)
        {
            throw new EntityNotFoundException("Fotodatei", photoId);
        }

        return file;
    }

    public async Task<PhotoFileStreamResult> OpenThumbnailAsync(Guid photoId, CancellationToken cancellationToken)
    {
        var photo = await _photoRepository.GetByIdAsync(photoId, cancellationToken);
        if (photo is null)
        {
            throw new EntityNotFoundException("Foto", photoId);
        }

        var file = await _storage.OpenThumbnailAsync(
            photo.ThumbnailKey,
            photo.OriginalFileName,
            cancellationToken);

        if (file is null && await _storage.RegenerateThumbnailAsync(photo.StorageKey, photo.ThumbnailKey, cancellationToken))
        {
            file = await _storage.OpenThumbnailAsync(
                photo.ThumbnailKey,
                photo.OriginalFileName,
                cancellationToken);
        }

        if (file is null)
        {
            // Fallback to original if thumbnail could not be regenerated.
            file = await _storage.OpenOriginalAsync(
                photo.StorageKey,
                photo.ContentType,
                photo.OriginalFileName,
                cancellationToken);
        }

        if (file is null)
        {
            throw new EntityNotFoundException("Vorschaubild", photoId);
        }

        return file;
    }

    public async Task DeleteAsync(Guid photoId, CancellationToken cancellationToken)
    {
        var photo = await _photoRepository.GetByIdAsync(photoId, cancellationToken);
        if (photo is null)
        {
            throw new EntityNotFoundException("Foto", photoId);
        }

        var storageKey = photo.StorageKey;
        var thumbnailKey = photo.ThumbnailKey;

        await _photoRepository.RemoveAsync(photo, cancellationToken);
        await _photoRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _storage.DeleteFilesAsync(storageKey, thumbnailKey, CancellationToken.None);
        }
        catch
        {
            // DB record is already removed; file cleanup is best-effort.
        }
    }

    public async Task<PhotoStorageSummaryDto> GetStorageSummaryAsync(CancellationToken cancellationToken)
    {
        var photos = await _photoRepository.ListAllAsync(cancellationToken);
        var plants = await _plantRepository.ListAsync(null, null, includeArchived: true, cancellationToken);
        var plantLabels = plants.ToDictionary(p => p.Id, p => p.GetPrimaryLabel());

        var byPlant = photos
            .GroupBy(p => p.PlantId)
            .Select(g => new PlantPhotoStorageBreakdownDto(
                g.Key,
                plantLabels.TryGetValue(g.Key, out var label) ? label : "Unbekannte Pflanze",
                g.Count(),
                g.Sum(p => p.FileSizeBytes),
                g.Sum(p => p.ThumbnailSizeBytes)))
            .OrderByDescending(b => b.OriginalBytes + b.ThumbnailBytes)
            .ThenBy(b => b.PlantLabel, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalOriginal = byPlant.Sum(b => b.OriginalBytes);
        var totalThumb = byPlant.Sum(b => b.ThumbnailBytes);

        return new PhotoStorageSummaryDto(
            photos.Count,
            totalOriginal,
            totalThumb,
            totalOriginal + totalThumb,
            _mediaOptions.GetEffectiveMaxUploadSizeMb(),
            byPlant);
    }

    private static PlantPhotoDto MapDto(PlantPhoto photo) =>
        new(
            photo.Id,
            photo.PlantId,
            photo.CareEventId,
            photo.OriginalFileName,
            photo.ContentType,
            photo.FileSizeBytes,
            photo.ThumbnailSizeBytes,
            photo.WidthPx,
            photo.HeightPx,
            photo.CapturedAtUtc,
            photo.UploadedAtUtc,
            photo.Notes,
            $"/api/v1/photos/{photo.Id}/original",
            $"/api/v1/photos/{photo.Id}/thumbnail");
}
