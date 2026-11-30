using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Plants;

internal static class PlantEvaluationHelper
{
    public static ManualCheck? ResolveLatestManualCheck(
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

    public static IReadOnlyList<ManualCheck> ResolveRecentManualChecks(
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
            .Take(CareTaskEvaluator.MaxAdaptiveChecksEvaluated)
            .ToList();
    }

    public static ActiveSensorSnapshot? ResolveActiveSensor(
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
