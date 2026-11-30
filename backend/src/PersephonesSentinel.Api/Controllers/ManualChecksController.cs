using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.ManualChecks;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ManualChecksController : ControllerBase
{
    private readonly ManualCheckService _service;

    public ManualChecksController(ManualCheckService service)
    {
        _service = service;
    }

    [HttpPost("manual-checks")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType(typeof(ManualCheckDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ManualCheckDto>> Record(
        [FromBody] RecordManualCheckRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _service.RecordAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("plants/{plantId:guid}/manual-checks")]
    [ProducesResponseType(typeof(IReadOnlyList<ManualCheckDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ManualCheckDto>>> ListForPlant(
        Guid plantId,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var checks = await _service.ListForPlantAsync(plantId, limit, cancellationToken);
        return Ok(checks);
    }
}
