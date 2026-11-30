using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Species;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/species-profiles")]
public sealed class SpeciesProfilesController : ControllerBase
{
    private readonly SpeciesProfileService _service;

    public SpeciesProfilesController(SpeciesProfileService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SpeciesProfileDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SpeciesProfileDto>>> Search(
        [FromQuery(Name = "q")] string? query,
        CancellationToken cancellationToken = default)
    {
        var profiles = await _service.SearchAsync(query, cancellationToken);
        return Ok(profiles);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<SpeciesProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SpeciesProfileDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var profile = await _service.GetByIdAsync(id, cancellationToken);
        return Ok(profile);
    }

    [HttpPost("import")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [ProducesResponseType<ImportSpeciesProfilesResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportSpeciesProfilesResult>> Import(
        [FromBody] ImportSpeciesProfilesRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.ImportAsync(request, cancellationToken);
        return Ok(result);
    }
}
