using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Containers;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/containers")]
public sealed class ContainersController : ControllerBase
{
    private readonly ContainerService _service;

    public ContainersController(ContainerService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContainerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ContainerDto>>> List(CancellationToken cancellationToken = default)
    {
        var containers = await _service.ListAsync(cancellationToken);
        return Ok(containers);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContainerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContainerDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var container = await _service.GetByIdAsync(id, cancellationToken);
        return Ok(container);
    }

    [HttpPost]
    [ProducesResponseType<ContainerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ContainerDto>> Create(
        [FromBody] CreateContainerRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<ContainerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContainerDto>> Update(
        Guid id,
        [FromBody] UpdateContainerRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
