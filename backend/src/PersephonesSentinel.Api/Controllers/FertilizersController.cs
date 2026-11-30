using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Fertilizers;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/fertilizers")]
public sealed class FertilizersController : ControllerBase
{
    private readonly FertilizerService _service;

    public FertilizersController(FertilizerService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FertilizerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FertilizerDto>>> List(CancellationToken cancellationToken = default)
    {
        var items = await _service.ListAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<FertilizerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FertilizerDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var item = await _service.GetByIdAsync(id, cancellationToken);
        return Ok(item);
    }

    [HttpPost]
    [ProducesResponseType<FertilizerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FertilizerDto>> Create(
        [FromBody] CreateFertilizerRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<FertilizerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FertilizerDto>> Update(
        Guid id,
        [FromBody] UpdateFertilizerRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _service.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
