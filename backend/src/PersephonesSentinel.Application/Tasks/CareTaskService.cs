using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Tasks;

public sealed class CareTaskService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IManualCheckRepository _manualCheckRepository;
    private readonly ISensorRepository _sensorRepository;
    private readonly ICareTaskSnoozeRepository _snoozeRepository;
    private readonly IClock _clock;

    public CareTaskService(
        IPlantRepository plantRepository,
        IManualCheckRepository manualCheckRepository,
        ISensorRepository sensorRepository,
        ICareTaskSnoozeRepository snoozeRepository,
        IClock clock)
    {
        _plantRepository = plantRepository;
        _manualCheckRepository = manualCheckRepository;
        _sensorRepository = sensorRepository;
        _snoozeRepository = snoozeRepository;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CareTaskDto>> ListTasksAsync(
        bool includeSnoozed,
        CancellationToken cancellationToken)
    {
        var activePlants = await _plantRepository.ListAsync(
            search: null,
            location: null,
            includeArchived: false,
            cancellationToken: cancellationToken);

        if (activePlants.Count == 0)
        {
            return [];
        }

        var nowUtc = _clock.UtcNow;
        var plantIds = activePlants.Select(p => p.Id).ToList();
        var containerIds = activePlants
            .Where(p => p.ContainerId.HasValue)
            .Select(p => p.ContainerId!.Value)
            .Distinct()
            .ToList();

        var latestChecks = await _manualCheckRepository.GetLatestForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var recentChecksByTarget = await _manualCheckRepository.GetRecentForTargetsAsync(
            plantIds,
            containerIds,
            nowUtc.AddDays(-90),
            cancellationToken);
        var activeSensors = await _sensorRepository.GetActiveSensorSnapshotsForTargetsAsync(
            plantIds,
            containerIds,
            cancellationToken);
        var allSnoozes = await _snoozeRepository.ListAllAsync(cancellationToken);

        var snoozesByPlant = allSnoozes
            .GroupBy(s => s.PlantId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyDictionary<CareTaskCategory, CareTaskSnooze>)g.ToDictionary(x => x.Category));

        var emptySnoozes = new Dictionary<CareTaskCategory, CareTaskSnooze>();
        var derived = new List<DerivedCareTask>();

        foreach (var plant in activePlants)
        {
            var conflict = plant.Container is not null
                ? PlantCareEvaluator.EvaluateContainerConflicts(plant.Container)
                : null;

            var latestCheck = ResolveLatestManualCheck(plant, latestChecks);
            var recentChecks = ResolveRecentManualChecks(plant, recentChecksByTarget);
            var activeSensor = ResolveActiveSensor(plant, activeSensors);
            var assessment = PlantCareEvaluator.Evaluate(
                new PlantEvaluationContext(plant, nowUtc, conflict, latestCheck, activeSensor, recentChecks));

            snoozesByPlant.TryGetValue(plant.Id, out var plantSnoozes);
            var plantTasks = CareTaskEvaluator.DeriveTasksForPlant(
                plant,
                assessment,
                plantSnoozes ?? emptySnoozes,
                nowUtc);

            derived.AddRange(plantTasks);
        }

        return derived
            .Where(t => includeSnoozed || !t.IsSnoozed)
            .OrderBy(t => t.IsSnoozed)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.PlantLabel, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Category)
            .Select(t => new CareTaskDto(
                t.PlantId,
                t.PlantLabel,
                t.LocationName,
                t.Category,
                t.Priority,
                t.Title,
                t.Reason,
                t.DataBasisLabel,
                t.ResolvingActionHint,
                t.IsSnoozed,
                t.SnoozedUntilUtc,
                t.SnoozeReason))
            .ToList();
    }

    public async Task<CareTaskSnoozeDto> SnoozeTaskAsync(
        SnoozeCareTaskRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(request.PlantId, cancellationToken);
        if (plant is null)
        {
            throw new EntityNotFoundException("Pflanze", request.PlantId);
        }

        if (plant.IsArchived)
        {
            throw new DomainValidationException("Für eine archivierte Pflanze können keine Aufgaben verschoben werden.");
        }

        var nowUtc = _clock.UtcNow;
        var existing = await _snoozeRepository.GetAsync(request.PlantId, request.Category, cancellationToken);
        if (existing is null)
        {
            existing = CareTaskSnooze.Create(
                request.PlantId,
                request.Category,
                request.SnoozedUntilUtc,
                request.Reason,
                nowUtc);
            await _snoozeRepository.AddAsync(existing, cancellationToken);
        }
        else
        {
            existing.Update(request.SnoozedUntilUtc, request.Reason, nowUtc);
        }

        await _snoozeRepository.SaveChangesAsync(cancellationToken);

        return new CareTaskSnoozeDto(
            existing.Id,
            existing.PlantId,
            existing.Category,
            existing.SnoozedUntilUtc,
            existing.Reason,
            existing.UpdatedAtUtc);
    }

    public async Task ClearSnoozeAsync(
        Guid plantId,
        CareTaskCategory category,
        CancellationToken cancellationToken)
    {
        await _snoozeRepository.DeleteAsync(plantId, category, cancellationToken);
    }

    private static ManualCheck? ResolveLatestManualCheck(
        Plant plant,
        IReadOnlyDictionary<Guid, ManualCheck> byTargetId)
    {
        byTargetId.TryGetValue(plant.Id, out var plantCheck);
        ManualCheck? containerCheck = null;
        if (plant.ContainerId.HasValue)
        {
            byTargetId.TryGetValue(plant.ContainerId.Value, out containerCheck);
        }

        if (plantCheck is null)
        {
            return containerCheck;
        }

        if (containerCheck is null)
        {
            return plantCheck;
        }

        if (plantCheck.ObservedAtUtc != containerCheck.ObservedAtUtc)
        {
            return plantCheck.ObservedAtUtc > containerCheck.ObservedAtUtc ? plantCheck : containerCheck;
        }

        return plantCheck.RecordedAtUtc >= containerCheck.RecordedAtUtc ? plantCheck : containerCheck;
    }

    private static IReadOnlyList<ManualCheck> ResolveRecentManualChecks(
        Plant plant,
        IReadOnlyDictionary<Guid, IReadOnlyList<ManualCheck>> byTargetId)
    {
        byTargetId.TryGetValue(plant.Id, out var plantChecks);
        IReadOnlyList<ManualCheck>? containerChecks = null;
        if (plant.ContainerId.HasValue)
        {
            byTargetId.TryGetValue(plant.ContainerId.Value, out containerChecks);
        }

        if (plantChecks is null && containerChecks is null)
        {
            return [];
        }

        if (plantChecks is null)
        {
            return containerChecks!;
        }

        if (containerChecks is null)
        {
            return plantChecks;
        }

        return plantChecks
            .Concat(containerChecks)
            .OrderByDescending(c => c.ObservedAtUtc)
            .ThenByDescending(c => c.RecordedAtUtc)
            .Take(10)
            .ToList();
    }

    private static ActiveSensorSnapshot? ResolveActiveSensor(
        Plant plant,
        IReadOnlyDictionary<Guid, ActiveSensorSnapshot> byTargetId)
    {
        if (byTargetId.TryGetValue(plant.Id, out var plantSensor))
        {
            return plantSensor;
        }

        if (plant.ContainerId.HasValue && byTargetId.TryGetValue(plant.ContainerId.Value, out var containerSensor))
        {
            return containerSensor;
        }

        return null;
    }
}
