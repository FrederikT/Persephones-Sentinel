using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Backups;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/exports")]
public sealed class ExportsController : ControllerBase
{
    private readonly CareHistoryExportService _exportService;

    public ExportsController(CareHistoryExportService exportService)
    {
        _exportService = exportService;
    }

    [HttpGet("care-history")]
    [ProducesResponseType<CareHistoryExportPayloadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportCareHistory(
        [FromQuery] string format = "json",
        CancellationToken cancellationToken = default)
    {
        var normalized = (format ?? "json").Trim().ToLowerInvariant();
        if (normalized == "json")
        {
            var payload = await _exportService.BuildJsonExportAsync(cancellationToken);
            return Ok(payload);
        }

        if (normalized == "csv")
        {
            var csvBytes = await _exportService.BuildCsvExportAsync(cancellationToken);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(csvBytes, "text/csv; charset=utf-8", "persephones-sentinel-care-history.csv");
        }

        throw new DomainValidationException("Ungültiges Exportformat. Unterstützt werden 'json' und 'csv'.");
    }
}
