using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Api.Filters;
using PersephonesSentinel.Application.Sensors;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/sensors")]
public sealed class SensorsController : ControllerBase
{
    private readonly SensorService _service;
    private readonly ILogger<SensorsController> _logger;

    public SensorsController(
        SensorService service,
        ILogger<SensorsController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SensorSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SensorSummaryDto>>> List(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var sensors = await _service.ListAsync(includeInactive, cancellationToken);
        return Ok(sensors);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensorDetailDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sensor = await _service.GetByIdAsync(id, cancellationToken);
        return Ok(sensor);
    }

    [HttpPost]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SensorDetailDto>> Create(
        [FromBody] CreateSensorRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensorDetailDto>> Update(
        Guid id,
        [FromBody] UpdateSensorRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/assignments")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensorDetailDto>> Assign(
        Guid id,
        [FromBody] AssignSensorRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.AssignAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/unassign")]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensorDetailDto>> Unassign(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UnassignAsync(id, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/calibrations")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(SensorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensorDetailDto>> AddCalibration(
        Guid id,
        [FromBody] CreateSensorCalibrationRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.AddCalibrationAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpGet("{id:guid}/measurements")]
    [ProducesResponseType(typeof(IReadOnlyList<MeasurementDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<MeasurementDto>>> GetMeasurements(
        Guid id,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var items = await _service.GetMeasurementsAsync(id, limit, cancellationToken);
        return Ok(items);
    }

    [HttpPost("maintenance/prune")]
    [ProducesResponseType(typeof(SensorPruneResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SensorPruneResultDto>> PruneMeasurements(
        CancellationToken cancellationToken = default)
    {
        var result = await _service.PruneOldMeasurementsAsync(cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Language-neutral, versioned HTTP/JSON sensor reading ingest endpoint (ADR 0006, schema v1.0).
    /// Disabled by default; when enabled, requires X-Api-Key authentication BEFORE model binding.
    /// </summary>
    [HttpPost("readings")]
    [ServiceFilter(typeof(SensorIngestAuthorizationFilter))]
    [RequestSizeLimit(256 * 1024)]
    [ProducesResponseType(typeof(SensorIngestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SensorIngestResponseDto>> IngestReadings(
        [FromBody] SensorIngestRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _service.IngestReadingsAsync(request, cancellationToken);
        if (response.Conflicts > 0)
        {
            var normalizedSource = Sensor.NormalizeSourceSystem(request.SourceSystem);
            _logger.LogWarning(
                "Sensor-Ingest von {SourceSystem} enthielt {ConflictCount} widersprüchliche Messwerte (bestehende Rohwerte unverändert).",
                normalizedSource,
                response.Conflicts);
        }

        return Ok(response);
    }
}
