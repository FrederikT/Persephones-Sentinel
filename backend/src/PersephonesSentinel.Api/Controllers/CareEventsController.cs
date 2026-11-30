using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.Plants;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class CareEventsController : ControllerBase
{
    private readonly CareEventService _service;

    public CareEventsController(CareEventService service)
    {
        _service = service;
    }

    [HttpPost("plants/{plantId:guid}/care-events")]
    [RequestSizeLimit(256 * 1024)]
    [ProducesResponseType<CareEventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareEventDto>> Record(
        Guid plantId,
        [FromBody] CreateCareEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _service.RecordAsync(plantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("care-events/{careEventId:guid}")]
    [RequestSizeLimit(256 * 1024)]
    [ProducesResponseType<CareEventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareEventDto>> Update(
        Guid careEventId,
        [FromBody] UpdateCareEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UpdateAsync(careEventId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("care-events/{careEventId:guid}/cancel")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<CareEventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareEventDto>> Cancel(
        Guid careEventId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelCareEventRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var cancelled = await _service.CancelAsync(careEventId, request, cancellationToken);
        return Ok(cancelled);
    }

    [HttpPost("care-events/bulk")]
    [RequestSizeLimit(1 * 1024 * 1024)]
    [ProducesResponseType<BulkCareEventsResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BulkCareEventsResult>> RecordBulk(
        [FromBody] BulkCareEventsRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.RecordBulkAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
