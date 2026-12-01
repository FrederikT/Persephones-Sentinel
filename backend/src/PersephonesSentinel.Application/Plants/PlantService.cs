using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Sensors;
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
    private readonly IManualCheckRepository _manualCheckRepository;
    private readonly ISensorRepository _sensorRepository;
    private readonly IPlantPhotoRepository _photoRepository;
    private readonly IClock _clock;

    public PlantService(
        IPlantRepository repository,
        ISpeciesProfileRepository speciesRepository,
        IContainerRepository containerRepository,
        IManualCheckRepository manualCheckRepository,
        ISensorRepository sensorRepository,
        IPlantPhotoRepository photoRepository,
        IClock clock)
    {
        _repository = repository;
        _speciesRepository = speciesRepository;
        _containerRepository = containerRepository;
        _manualCheckRepository = manualCheckRepository;
        _sensorRepository = sensorRepository;
        _photoRepository = photoRepository;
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

        var plantIds = plants.Select(p => p.Id).ToList();
        var containerIds = plants
            .Where(p => p.ContainerId.HasValue)
            .Select(p => p.ContainerId!.Value)
            .Distinct()
            .ToList();

        var latestChecks = await _manualCheckRepository.GetLatestForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var latestMossChecks = await _manualCheckRepository.GetLatestMossPoleForPlantsAsync(
            plantIds,
            cancellationToken);
        var recentChecksByTarget = await _manualCheckRepository.GetRecentForTargetsAsync(
            plantIds,
            containerIds,
            nowUtc.AddDays(-CareTaskEvaluator.AdaptiveHistoryWindowDays),
            cancellationToken);
        var activeSensors = await _sensorRepository.GetActiveSensorSnapshotsForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var primaryPhotoIds = await _photoRepository.GetPrimaryPhotoIdsForPlantsAsync(
            plantIds,
            cancellationToken);

        return plants
            .Select(plant =>
            {
                var latestCheck = PlantEvaluationHelper.ResolveLatestManualCheck(plant, latestChecks);
                latestMossChecks.TryGetValue(plant.Id, out var latestMossCheck);
                var recentChecks = PlantEvaluationHelper.ResolveRecentManualChecks(plant, recentChecksByTarget);
                var activeSensor = PlantEvaluationHelper.ResolveActiveSensor(plant, activeSensors);
                Guid? primaryPhotoId = primaryPhotoIds.TryGetValue(plant.Id, out var pid) ? pid : null;
                return MapSummary(plant, nowUtc, latestCheck, latestMossCheck, recentChecks, activeSensor, primaryPhotoId);
            })
            .OrderBy(p => p.IsArchived)
            .ThenByDescending(p =>
                p.Assessment.ContainerConflict?.HasConflict == true
                || p.Assessment.RecommendedAction == RecommendedActionType.HoldWatering
                || p.Assessment.MossPole?.RecommendedAction == RecommendedActionType.HoldWatering)
            .ThenByDescending(p =>
                p.Assessment.RecommendedAction == RecommendedActionType.Water
                || p.Assessment.MossPole?.RecommendedAction == RecommendedActionType.Water)
            .ThenByDescending(p =>
                p.Assessment.RecommendedAction == RecommendedActionType.CheckMoisture
                || p.Assessment.MossPole?.RecommendedAction == RecommendedActionType.CheckMoisture)
            .ThenBy(p => p.PrimaryLabel, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<PlantDetailDto> GetPlantByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        return await BuildDetailAsync(plant, _clock.UtcNow, cancellationToken);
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
            request.ContainerId,
            request.HasMossPole,
            request.MossPoleSubstrateType,
            request.MossPoleCheckIntervalDays);

        await _repository.AddAsync(plant, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return await BuildDetailAsync(reloaded, nowUtc, cancellationToken);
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
            request.ContainerId,
            request.HasMossPole,
            request.MossPoleSubstrateType,
            request.MossPoleCheckIntervalDays);

        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return await BuildDetailAsync(reloaded, nowUtc, cancellationToken);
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
            nowUtc,
            request.AdaptiveIntervalEnabled);

        await _repository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredPlantAsync(plant.Id, cancellationToken);
        return await BuildDetailAsync(reloaded, nowUtc, cancellationToken);
    }

    public async Task<PlantDetailDto> ArchivePlantAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.Archive(nowUtc);
        await _repository.SaveChangesAsync(cancellationToken);
        return await BuildDetailAsync(plant, nowUtc, cancellationToken);
    }

    public async Task<PlantDetailDto> RestorePlantAsync(Guid id, CancellationToken cancellationToken)
    {
        var plant = await GetRequiredPlantAsync(id, cancellationToken);
        var nowUtc = _clock.UtcNow;

        plant.Restore(nowUtc);
        await _repository.SaveChangesAsync(cancellationToken);
        return await BuildDetailAsync(plant, nowUtc, cancellationToken);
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
            nowUtc,
            request.Target);

        await _repository.SaveChangesAsync(cancellationToken);

        return MapCareEvent(careEvent);
    }

    private async Task<PlantDetailDto> BuildDetailAsync(
        Plant plant,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var manualChecks = await _manualCheckRepository.ListForPlantAsync(
            plant.Id,
            plant.ContainerId,
            20,
            cancellationToken);

        Guid[] plantIds = [plant.Id];
        var containerIds = plant.ContainerId.HasValue ? new[] { plant.ContainerId.Value } : Array.Empty<Guid>();

        var latestChecks = await _manualCheckRepository.GetLatestForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var latestMossChecks = plant.HasMossPole
            ? await _manualCheckRepository.GetLatestMossPoleForPlantsAsync(plantIds, cancellationToken)
            : new Dictionary<Guid, ManualCheck>();
        var recentChecksByTarget = await _manualCheckRepository.GetRecentForTargetsAsync(
            plantIds,
            containerIds,
            nowUtc.AddDays(-CareTaskEvaluator.AdaptiveHistoryWindowDays),
            cancellationToken);
        var activeSensors = await _sensorRepository.GetActiveSensorSnapshotsForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var primaryPhotoIds = await _photoRepository.GetPrimaryPhotoIdsForPlantsAsync(
            plantIds,
            cancellationToken);

        var latestCheck = PlantEvaluationHelper.ResolveLatestManualCheck(plant, latestChecks);
        latestMossChecks.TryGetValue(plant.Id, out var latestMossCheck);
        var recentChecks = PlantEvaluationHelper.ResolveRecentManualChecks(plant, recentChecksByTarget);
        var activeSensor = PlantEvaluationHelper.ResolveActiveSensor(plant, activeSensors);
        Guid? primaryPhotoId = primaryPhotoIds.TryGetValue(plant.Id, out var pid) ? pid : null;

        return MapDetail(plant, nowUtc, manualChecks, latestCheck, latestMossCheck, recentChecks, activeSensor, primaryPhotoId);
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

    private static PlantSummaryDto MapSummary(
        Plant plant,
        DateTimeOffset nowUtc,
        ManualCheck? latestManualCheck,
        ManualCheck? latestMossPoleManualCheck,
        IReadOnlyList<ManualCheck> recentManualChecks,
        ActiveSensorSnapshot? activeSensor,
        Guid? primaryPhotoId)
    {
        var conflict = plant.Container is not null
            ? PlantCareEvaluator.EvaluateContainerConflicts(plant.Container)
            : null;
        var assessment = PlantCareEvaluator.Evaluate(
            new PlantEvaluationContext(plant, nowUtc, conflict, latestManualCheck, activeSensor, recentManualChecks, latestMossPoleManualCheck));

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
            MapAssessment(assessment),
            plant.HasMossPole,
            plant.MossPoleSubstrateType,
            plant.MossPoleCheckIntervalDays,
            primaryPhotoId,
            primaryPhotoId.HasValue ? $"/api/v1/photos/{primaryPhotoId.Value}/thumbnail" : null);
    }

    private static PlantDetailDto MapDetail(
        Plant plant,
        DateTimeOffset nowUtc,
        IReadOnlyList<ManualCheck> manualChecks,
        ManualCheck? latestManualCheck,
        ManualCheck? latestMossPoleManualCheck,
        IReadOnlyList<ManualCheck> recentManualChecks,
        ActiveSensorSnapshot? activeSensor,
        Guid? primaryPhotoId)
    {
        var conflict = plant.Container is not null
            ? PlantCareEvaluator.EvaluateContainerConflicts(plant.Container)
            : null;
        var assessment = PlantCareEvaluator.Evaluate(
            new PlantEvaluationContext(plant, nowUtc, conflict, latestManualCheck, activeSensor, recentManualChecks, latestMossPoleManualCheck));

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
                plant.ProfileOverride.UpdatedAtUtc,
                plant.ProfileOverride.AdaptiveIntervalEnabled);

        SensorSummaryDto? activeSensorDto = null;
        if (activeSensor is not null)
        {
            var scopedMoisture = activeSensor.LatestMoistureMeasurement is not null
                && activeSensor.LatestMoistureMeasurement.ObservedAtUtc >= activeSensor.Assignment.AssignedFromUtc
                ? activeSensor.LatestMoistureMeasurement
                : null;
            var scopedBattery = activeSensor.LatestBatteryMeasurement is not null
                && activeSensor.LatestBatteryMeasurement.ObservedAtUtc >= activeSensor.Assignment.AssignedFromUtc
                ? activeSensor.LatestBatteryMeasurement
                : null;

            activeSensorDto = new SensorSummaryDto(
                activeSensor.Sensor.Id,
                activeSensor.Sensor.SourceSystem,
                activeSensor.Sensor.ExternalDeviceId,
                activeSensor.Sensor.DisplayName,
                activeSensor.Sensor.SensorKind,
                activeSensor.Sensor.StaleAfterMinutes,
                activeSensor.Sensor.Availability,
                assessment.SensorFreshness,
                activeSensor.Sensor.LastSeenAtUtc,
                activeSensor.Sensor.IsActive,
                SensorService.MapAssignment(activeSensor.Assignment),
                activeSensor.ActiveCalibration is not null ? SensorService.MapCalibration(activeSensor.ActiveCalibration) : null,
                scopedMoisture is not null ? SensorService.MapMeasurement(scopedMoisture) : null,
                scopedBattery is not null ? SensorService.MapMeasurement(scopedBattery) : null);
        }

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
            careEvents,
            manualChecks.Select(ManualCheckService.Map).ToList(),
            activeSensorDto,
            plant.HasMossPole,
            plant.MossPoleSubstrateType,
            plant.MossPoleCheckIntervalDays,
            primaryPhotoId,
            primaryPhotoId.HasValue ? $"/api/v1/photos/{primaryPhotoId.Value}/thumbnail" : null);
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
                    assessment.ContainerConflict.ConflictingPreferences),
            assessment.SensorFreshness,
            assessment.MoistureObservedAtUtc,
            assessment.SensorDisplayName,
            assessment.LatestMoistureRawValue,
            assessment.LatestMoistureUnit,
            assessment.IsSensorCalibrated,
            assessment.SensorSuitabilityWarning,
            assessment.AdaptiveInterval is null
                ? null
                : new AdaptiveIntervalInfoDto(
                    assessment.AdaptiveInterval.BaseIntervalDays,
                    assessment.AdaptiveInterval.EffectiveIntervalDays,
                    assessment.AdaptiveInterval.IsEnabled,
                    assessment.AdaptiveInterval.WasAdjusted,
                    assessment.AdaptiveInterval.BlockedByGuardrail,
                    assessment.AdaptiveInterval.Explanation),
            assessment.MossPole is null
                ? null
                : new MossPoleAssessmentDto(
                    assessment.MossPole.SubstrateType,
                    assessment.MossPole.CheckIntervalDays,
                    assessment.MossPole.MoistureStatus,
                    assessment.MossPole.MoistureDataSource,
                    assessment.MossPole.RecommendedAction,
                    assessment.MossPole.DataBasisLabel,
                    assessment.MossPole.RecommendationReason,
                    assessment.MossPole.LastWateredAtUtc,
                    assessment.MossPole.DaysSinceLastWatering,
                    assessment.MossPole.MoistureObservedAtUtc));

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
            e.CancellationReason,
            e.Target);
}
