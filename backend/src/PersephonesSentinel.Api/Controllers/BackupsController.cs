using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/backups")]
public sealed class BackupsController : ControllerBase
{
    private const long MaxRestoreMultipartCapBytes = 260L * 1024L * 1024L;

    private readonly IBackupManager _backupManager;
    private readonly BackupOptions _backupOptions;

    public BackupsController(IBackupManager backupManager, BackupOptions backupOptions)
    {
        _backupManager = backupManager;
        _backupOptions = backupOptions;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BackupArchiveInfoDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BackupArchiveInfoDto>>> ListBackups(
        CancellationToken cancellationToken = default)
    {
        var backups = await _backupManager.ListBackupsAsync(cancellationToken);
        return Ok(backups);
    }

    [HttpPost]
    [ProducesResponseType<BackupArchiveInfoDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<BackupArchiveInfoDto>> CreateBackup(
        CancellationToken cancellationToken = default)
    {
        var created = await _backupManager.CreateBackupAsync(cancellationToken);
        return Created(created.DownloadUrl, created);
    }

    [HttpGet("{fileName}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadBackup(
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var stream = await _backupManager.OpenBackupReadStreamAsync(fileName, cancellationToken);
        if (stream is null)
        {
            throw new EntityNotFoundException("Backup", fileName);
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, "application/zip", fileName);
    }

    [HttpDelete("{fileName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteBackup(
        string fileName,
        CancellationToken cancellationToken = default)
    {
        await _backupManager.DeleteBackupAsync(fileName, cancellationToken);
        return NoContent();
    }

    [HttpPost("restore")]
    [RequestSizeLimit(MaxRestoreMultipartCapBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRestoreMultipartCapBytes)]
    [ProducesResponseType<RestoreBackupResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RestoreBackupResultDto>> RestoreBackup(
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length <= 0)
        {
            throw new DomainValidationException("Bitte eine gültige Backup-ZIP-Datei für die Wiederherstellung auswählen.");
        }

        var maxBytes = _backupOptions.GetEffectiveMaxRestoreBytes();
        if (file.Length > maxBytes)
        {
            throw new DomainValidationException(
                $"Das Backup-Archiv überschreitet das konfigurierte Limit von {maxBytes / (1024L * 1024L)} MB.");
        }

        await using var stream = file.OpenReadStream();
        var result = await _backupManager.RestoreFromArchiveAsync(stream, cancellationToken);
        return Ok(result);
    }
}
