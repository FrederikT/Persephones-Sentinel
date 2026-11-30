using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.Species;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Plants;

public sealed class PlantService
{
    private readonly IPlantRepository _repository;
    private readonly ISpeciesProfileRepository _speciesRepository;
    private readonly IContainerRepository _containerRepository;
    private readonly IClock _clock;

    public PlantService(
        IPlantRepository repository,
        ISpeciesProfileRepository speciesRepository,
        IContainerRepository containerRepository,
        IClock clock)
    {
        _repository = repository;
        _speciesRepository = speciesRepository;
        _containerRepository = containerRepository;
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
            .ThenByDescending(p => p.Assessment.ContainerConflict?.HasConflict == true)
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
        var speciesProfile = await ResolveSpeciesProfileAsync(request.SpeciesProfileId, cancellationToken);
        await EnsureContainerExistsAsync(request.ContainerId, cancellationToken);

        var speciesName = string.IsNullOrWhiteSpace(request.SpeciesName)
            ? speciesProfile?.BotanicalName
            : request.SpeciesName;
        var commonName = string.IsNullOrWhiteSpace(request.CommonName)
            ? speciesProfile?.CommonNameDe
            : request.CommonName;

        var plant = Plant.Create(
            request.Nickname,
            speciesName,
            commonName,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            nowUtc,
            request.SpeciesProfileId,
            request.ContainerId);

        await _repository.AddAsync(plant, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return MapDetail(reloaded, nowUtc);
    }

    public async Task<PlantDetailDto> UpdatePlantAsync(
        Guid id,
        UpdatePlantRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;
        var speciesProfile = await ResolveSpeciesProfileAsync(request.SpeciesProfileId, cancellationToken);
        await EnsureContainerExistsAsync(request.ContainerId, cancellationToken);

        var speciesName = string.IsNullOrWhiteSpace(request.SpeciesName)
            ? speciesProfile?.BotanicalName
            : request.SpeciesName;
        var commonName = string.IsNullOrWhiteSpace(request.CommonName)
            ? speciesProfile?.CommonNameDe
            : request.CommonName;

        plant.Update(
            request.Nickname,
            speciesName,
            commonName,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            nowUtc,
            request.SpeciesProfileId,
            request.ContainerId);

        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return MapDetail(reloaded, nowUtc);
    }

    public async Task<PlantDetailDto> UpdateProfileOverrideAsync(
        Guid id,
        UpdatePlantProfileOverrideRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.SetProfileOverride(
            request.MoisturePreferenceOverride,
            request.CheckIntervalDaysOverride,
            request.CheckMethodOverride,
            request.FertilizingGuidanceOverride,
            request.GrowthPhaseOverride,
            request.CustomNotes,
            nowUtc);

        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return MapDetail(reloaded, nowUtc);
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

        await _repository.SaveChangesAsync(cancellationToken);

        return MapCareEvent(careEvent);
    }

    private async Task<SpeciesProfile?> ResolveSpeciesProfileAsync(
        Guid? speciesProfileId,
        CancellationToken cancellationToken)
    {
        if (!speciesProfileId.HasValue)
        {
            return null;
        }

        var profile = await _speciesRepository.GetByIdAsync(speciesProfileId.Value, cancellationToken);
        if (profile is null)
        {
            throw new EntityNotFoundException("Artprofil", speciesProfileId.Value);
        }

        return profile;
    }

    private async Task EnsureContainerExistsAsync(Guid? containerId, CancellationToken cancellationToken)
    {
        if (!containerId.HasValue)
        {
            return;
        }

        var container = await _containerRepository.GetByIdAsync(containerId.Value, cancellationToken);
        if (container is null)
        {
            throw new EntityNotFoundException("Pflanzgefäß", containerId.Value);
        }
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
        var conflict = plant.Container is not null
            ? PlantCareEvaluator.EvaluateContainerConflicts(plant.Container)
            : null;
        var assessment = PlantCareEvaluator.Evaluate(plant, nowUtc, conflict);

        return new PlantSummaryDto(
            plant.Id,
            plant.GetPrimaryLabel(),
            plant.GetSecondaryLabel(),
            plant.Nickname,
            plant.SpeciesName,
            plant.CommonName,
            plant.SpeciesProfileId,
            plant.ContainerId,
            plant.Container?.Name,
            plant.LocationName,
            plant.SubstrateType,
            plant.GetEffectiveSubstrateType(),
            plant.IsArchived,
            plant.CreatedAtUtc,
            MapAssessment(assessment));
    }

    private static PlantDetailDto MapDetail(Plant plant, DateTimeOffset nowUtc)
    {
        var conflict = plant.Container is not null
            ? PlantCareEvaluator.EvaluateContainerConflicts(plant.Container)
            : null;
        var assessment = PlantCareEvaluator.Evaluate(plant, nowUtc, conflict);

        var careEvents = plant.CareEvents
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .Select(e => MapCareEvent(e))
            .ToList();

        var locationHistory = plant.LocationHistory
            .OrderByDescending(h => h.ChangedAtUtc)
            .Select(h => new LocationHistoryEntryDto(
                h.Id,
                h.PreviousLocationName,
                h.NewLocationName,
                h.ChangedAtUtc))
            .ToList();

        var profileOverride = plant.ProfileOverride is null
            ? null
            : new PlantProfileOverrideDto(
                plant.ProfileOverride.MoisturePreferenceOverride,
                plant.ProfileOverride.CheckIntervalDaysOverride,
                plant.ProfileOverride.CheckMethodOverride,
                plant.ProfileOverride.FertilizingGuidanceOverride,
                plant.ProfileOverride.GrowthPhaseOverride,
                plant.ProfileOverride.CustomNotes,
                plant.ProfileOverride.UpdatedAtUtc);

        return new PlantDetailDto(
            plant.Id,
            plant.GetPrimaryLabel(),
            plant.GetSecondaryLabel(),
            plant.Nickname,
            plant.SpeciesName,
            plant.CommonName,
            plant.SpeciesProfileId,
            plant.SpeciesProfile is not null ? SpeciesProfileService.Map(plant.SpeciesProfile) : null,
            plant.ContainerId,
            plant.Container?.Name,
            plant.LocationName,
            plant.SubstrateType,
            plant.GetEffectiveSubstrateType(),
            plant.SubstrateNotes,
            plant.GetEffectiveSubstrateNotes(),
            plant.Notes,
            plant.IsArchived,
            plant.ArchivedAtUtc,
            plant.CreatedAtUtc,
            plant.UpdatedAtUtc,
            profileOverride,
            MapAssessment(assessment),
            locationHistory,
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
            assessment.LastFertilizedAtUtc,
            assessment.LastRepottedAtUtc,
            assessment.FertilizingStatusNote,
            assessment.SubstrateSensorSuitability,
            new EffectiveProfileGuidanceDto(
                assessment.EffectiveProfile.MoisturePreference,
                assessment.EffectiveProfile.IsMoisturePreferenceOverridden,
                assessment.EffectiveProfile.CheckIntervalDays,
                assessment.EffectiveProfile.IsCheckIntervalOverridden,
                assessment.EffectiveProfile.RecommendedCheckMethod,
                assessment.EffectiveProfile.FertilizingGuidance,
                assessment.EffectiveProfile.SeasonalGrowthNotes,
                assessment.EffectiveProfile.GrowthPhase,
                assessment.EffectiveProfile.ProfileDataSource,
                assessment.EffectiveProfile.ProfileSourceUpdatedAtUtc,
                assessment.EffectiveProfile.ProfileUncertaintyNotes),
            assessment.ContainerConflict is null
                ? null
                : new ContainerConflictDto(
                    assessment.ContainerConflict.HasConflict,
                    assessment.ContainerConflict.ConflictSummary,
                    assessment.ContainerConflict.ConflictingPreferences));

    public static CareEventDto MapCareEvent(CareEvent e, string? fertilizerNameOverride = null) =>
        new(
            e.Id,
            e.PlantId,
            e.ContainerId,
            e.EventType,
            e.CustomEventLabel,
            e.OccurredAtUtc,
            e.RecordedAtUtc,
            e.UpdatedAtUtc,
            e.WaterAmountMl,
            e.FertilizerId,
            fertilizerNameOverride ?? e.Fertilizer?.Name,
            e.DosageText,
            e.RepottingPreFertilized,
            e.PreFertilizedDurationWeeks,
            e.NewSubstrateType,
            e.Notes,
            e.IsCancelled,
            e.CancelledAtUtc,
            e.CancellationReason);
}
