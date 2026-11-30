using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Plants;

public sealed class PlantService
{
    private readonly IPlantRepository _repository;
    private readonly IClock _clock;

    public PlantService(IPlantRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task<IReadOnlyList<PlantSummaryDto>> GetPlantsAsync(
        string? search,
        string? location,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var plants = await _repository.ListAsync(search, location, includeArchived, cancellationToken);
        var nowUtc = _clock.UtcNow;

        return plants
            .Select(plant => MapSummary(plant, nowUtc))
            .OrderBy(p => p.IsArchived)
            .ThenByDescending(p => p.Assessment.RecommendedAction == RecommendedActionType.CheckMoisture)
            .ThenBy(p => p.PrimaryLabel, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<PlantDetailDto> GetPlantByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        return MapDetail(plant, _clock.UtcNow);
    }

    public Task<IReadOnlyList<string>> GetLocationsAsync(CancellationToken cancellationToken) =>
        _repository.ListLocationsAsync(cancellationToken);

    public async Task<PlantDetailDto> CreatePlantAsync(
        CreatePlantRequest request,
        CancellationToken cancellationToken)
    {
        var nowUtc = _clock.UtcNow;
        var plant = Plant.Create(
            request.Nickname,
            request.SpeciesName,
            request.CommonName,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            nowUtc);

        await _repository.AddAsync(plant, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return MapDetail(plant, nowUtc);
    }

    public async Task<PlantDetailDto> UpdatePlantAsync(
        Guid id,
        UpdatePlantRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.Update(
            request.Nickname,
            request.SpeciesName,
            request.CommonName,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            nowUtc);

        await _repository.SaveChangesAsync(cancellationToken);
        return MapDetail(plant, nowUtc);
    }

    public async Task<PlantDetailDto> ArchivePlantAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.Archive(nowUtc);
        await _repository.SaveChangesAsync(cancellationToken);
        return MapDetail(plant, nowUtc);
    }

    public async Task<PlantDetailDto> RestorePlantAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.Restore(nowUtc);
        await _repository.SaveChangesAsync(cancellationToken);
        return MapDetail(plant, nowUtc);
    }

    public async Task<CareEventDto> RecordWateringAsync(
        Guid plantId,
        RecordWateringRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(plantId, cancellationToken);
        var nowUtc = _clock.UtcNow;

        var careEvent = plant.RecordWatering(
            request.OccurredAtUtc,
            request.WaterAmountMl,
            request.Notes,
            nowUtc);

        await _repository.AddCareEventAsync(careEvent, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return MapCareEvent(careEvent);
    }

    private async Task<Plant> GetRequiredPlantAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await _repository.GetByIdAsync(id, cancellationToken);
        if (plant is null)
        {
            throw new EntityNotFoundException("Pflanze", id);
        }

        return plant;
    }

    private static PlantSummaryDto MapSummary(Plant plant, DateTimeOffset nowUtc)
    {
        var assessment = PlantCareEvaluator.Evaluate(plant, nowUtc);
        return new PlantSummaryDto(
            plant.Id,
            plant.GetPrimaryLabel(),
            plant.GetSecondaryLabel(),
            plant.Nickname,
            plant.SpeciesName,
            plant.CommonName,
            plant.LocationName,
            plant.SubstrateType,
            plant.IsArchived,
            plant.CreatedAtUtc,
            MapAssessment(assessment));
    }

    private static PlantDetailDto MapDetail(Plant plant, DateTimeOffset nowUtc)
    {
        var assessment = PlantCareEvaluator.Evaluate(plant, nowUtc);
        var careEvents = plant.CareEvents
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .Select(MapCareEvent)
            .ToList();

        return new PlantDetailDto(
            plant.Id,
            plant.GetPrimaryLabel(),
            plant.GetSecondaryLabel(),
            plant.Nickname,
            plant.SpeciesName,
            plant.CommonName,
            plant.LocationName,
            plant.SubstrateType,
            plant.SubstrateNotes,
            plant.Notes,
            plant.IsArchived,
            plant.ArchivedAtUtc,
            plant.CreatedAtUtc,
            plant.UpdatedAtUtc,
            MapAssessment(assessment),
            careEvents);
    }

    private static PlantCareAssessmentDto MapAssessment(PlantCareAssessment assessment) =>
        new(
            assessment.MoistureStatus,
            assessment.MoistureDataSource,
            assessment.RecommendedAction,
            assessment.DataBasisLabel,
            assessment.RecommendationReason,
            assessment.LastWateredAtUtc,
            assessment.DaysSinceLastWatering,
            assessment.SubstrateSensorSuitability);

    private static CareEventDto MapCareEvent(CareEvent e) =>
        new(
            e.Id,
            e.PlantId,
            e.EventType,
            e.OccurredAtUtc,
            e.RecordedAtUtc,
            e.WaterAmountMl,
            e.Notes);
}
