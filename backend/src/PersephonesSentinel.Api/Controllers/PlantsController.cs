using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Application.Plants;

namespace PersephonesSentinel.Api.Controllers;

[ApiController]
[Route("api/v1/plants")]
public sealed class PlantsController : ControllerBase
{
    private readonly PlantService _plantService;

    public PlantsController(PlantService plantService)
    {
        _plantService = plantService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlantSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantSummaryDto>>> GetPlants(
        [FromQuery] string? search,
        [FromQuery] string? location,
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var plants = await _plantService.GetPlantsAsync(search, location, includeArchived, cancellationToken);
        return Ok(plants);
    }

    [HttpGet("locations")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetLocations(CancellationToken cancellationToken = default)
    {
        var locations = await _plantService.GetLocationsAsync(cancellationToken);
        return Ok(locations);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> GetPlantById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantService.GetPlantByIdAsync(id, cancellationToken);
        return Ok(plant);
    }

    [HttpPost]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> CreatePlant(
        [FromBody] CreatePlantRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _plantService.CreatePlantAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetPlantById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> UpdatePlant(
        Guid id,
        [FromBody] UpdatePlantRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _plantService.UpdatePlantAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPut("{id:guid}/profile-override")]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> UpdateProfileOverride(
        Guid id,
        [FromBody] UpdatePlantProfileOverrideRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _plantService.UpdateProfileOverrideAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> ArchivePlant(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var archived = await _plantService.ArchivePlantAsync(id, cancellationToken);
        return Ok(archived);
    }

    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> RestorePlant(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var restored = await _plantService.RestorePlantAsync(id, cancellationToken);
        return Ok(restored);
    }

    [HttpPost("{id:guid}/waterings")]
    [RequestSizeLimit(256 * 1024)]
    [ProducesResponseType<CareEventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareEventDto>> RecordWatering(
        Guid id,
        [FromBody] RecordWateringRequest request,
        CancellationToken cancellationToken = default)
    {
        var careEvent = await _plantService.RecordWateringAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(GetPlantById), new { id }, careEvent);
    }
}
