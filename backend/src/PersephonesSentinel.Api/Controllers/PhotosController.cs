using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Photos;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class PhotosController : ControllerBase
{
    private const long MaxMultipartCapBytes = 55L * 1024L * 1024L; // 50 MB max configurable + multipart overhead

    private readonly PhotoService _photoService;
    private readonly PhotoMediaOptions _mediaOptions;

    public PhotosController(PhotoService photoService, PhotoMediaOptions mediaOptions)
    {
        _photoService = photoService;
        _mediaOptions = mediaOptions;
    }

    [HttpGet("plants/{plantId:guid}/photos")]
    [ProducesResponseType<IReadOnlyList<PlantPhotoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PlantPhotoDto>>> ListForPlant(
        Guid plantId,
        CancellationToken cancellationToken = default)
    {
        var photos = await _photoService.ListForPlantAsync(plantId, cancellationToken);
        return Ok(photos);
    }

    [HttpPost("plants/{plantId:guid}/photos")]
    [RequestSizeLimit(MaxMultipartCapBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxMultipartCapBytes)]
    [ProducesResponseType<PlantPhotoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantPhotoDto>> UploadPhoto(
        Guid plantId,
        IFormFile? file,
        [FromForm] DateTimeOffset? capturedAtUtc,
        [FromForm] Guid? careEventId,
        [FromForm] string? notes,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length <= 0)
        {
            throw new DomainValidationException("Bitte eine Bilddatei (JPEG, PNG oder WebP) zum Hochladen auswählen.");
        }

        var maxBytes = _mediaOptions.GetEffectiveMaxUploadSizeBytes();
        if (file.Length > maxBytes)
        {
            throw new DomainValidationException(
                $"Die Fotodatei überschreitet das konfigurierte Größenlimit von {_mediaOptions.GetEffectiveMaxUploadSizeMb()} MB.");
        }

        await using var stream = file.OpenReadStream();
        var created = await _photoService.UploadAsync(
            plantId,
            stream,
            file.FileName,
            capturedAtUtc,
            careEventId,
            notes,
            cancellationToken);

        return Created($"/api/v1/photos/{created.Id}/original", created);
    }

    [HttpPut("photos/{id:guid}")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<PlantPhotoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantPhotoDto>> UpdateMetadata(
        Guid id,
        [FromBody] UpdatePlantPhotoRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _photoService.UpdateMetadataAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpGet("photos/{id:guid}/original")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOriginal(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await _photoService.OpenOriginalAsync(id, cancellationToken);
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; sandbox";
        return File(result.Stream, result.ContentType, enableRangeProcessing: true);
    }

    [HttpGet("photos/{id:guid}/thumbnail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetThumbnail(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await _photoService.OpenThumbnailAsync(id, cancellationToken);
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; sandbox";
        return File(result.Stream, result.ContentType, enableRangeProcessing: true);
    }

    [HttpDelete("photos/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePhoto(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await _photoService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("photos/storage-summary")]
    [ProducesResponseType<PhotoStorageSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PhotoStorageSummaryDto>> GetStorageSummary(
        CancellationToken cancellationToken = default)
    {
        var summary = await _photoService.GetStorageSummaryAsync(cancellationToken);
        return Ok(summary);
    }
}
