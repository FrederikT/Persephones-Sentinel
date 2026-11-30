using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Notifications;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly NotificationService _service;

    public NotificationsController(NotificationService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationRecordDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NotificationRecordDto>>> List(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var items = await _service.ListNotificationsAsync(unreadOnly, limit, cancellationToken);
        return Ok(items);
    }

    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(typeof(NotificationRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationRecordDto>> MarkRead(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.MarkReadAsync(id, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("read-all")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken = default)
    {
        var updatedCount = await _service.MarkAllReadAsync(cancellationToken);
        return Ok(new { updatedCount });
    }

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(NotificationPreferenceDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationPreferenceDto>> GetPreferences(
        CancellationToken cancellationToken = default)
    {
        var pref = await _service.GetPreferencesAsync(cancellationToken);
        return Ok(pref);
    }

    [HttpPut("preferences")]
    [RequestSizeLimit(32 * 1024)]
    [ProducesResponseType(typeof(NotificationPreferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NotificationPreferenceDto>> UpdatePreferences(
        [FromBody] UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UpdatePreferencesAsync(request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("dispatch-summary")]
    [ProducesResponseType(typeof(NotificationDispatchResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationDispatchResultDto>> DispatchSummary(
        [FromQuery] bool forceDailySummary = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.EvaluateAndDispatchAsync(forceDailySummary, cancellationToken);
        return Ok(result);
    }
}
