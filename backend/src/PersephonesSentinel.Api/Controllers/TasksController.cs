using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Tasks;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/tasks")]
public sealed class TasksController : ControllerBase
{
    private readonly CareTaskService _service;

    public TasksController(CareTaskService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CareTaskDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CareTaskDto>>> List(
        [FromQuery] bool includeSnoozed = true,
        CancellationToken cancellationToken = default)
    {
        var tasks = await _service.ListTasksAsync(includeSnoozed, cancellationToken);
        return Ok(tasks);
    }

    [HttpPost("snooze")]
    [RequestSizeLimit(32 * 1024)]
    [ProducesResponseType(typeof(CareTaskSnoozeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareTaskSnoozeDto>> Snooze(
        [FromBody] SnoozeCareTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        var snooze = await _service.SnoozeTaskAsync(request, cancellationToken);
        return Ok(snooze);
    }

    [HttpDelete("snooze/{plantId:guid}/{category}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ClearSnooze(
        Guid plantId,
        CareTaskCategory category,
        CancellationToken cancellationToken = default)
    {
        await _service.ClearSnoozeAsync(plantId, category, cancellationToken);
        return NoContent();
    }
}
