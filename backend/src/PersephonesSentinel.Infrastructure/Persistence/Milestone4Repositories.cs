using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class ManualCheckRepository : IManualCheckRepository
{
    private readonly SentinelDbContext _dbContext;

    public ManualCheckRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ManualCheck manualCheck, CancellationToken cancellationToken)
    {
        await _dbContext.ManualChecks.AddAsync(manualCheck, cancellationToken);
    }

    public async Task<IReadOnlyList<ManualCheck>> ListForPlantAsync(
        Guid plantId,
        Guid? containerId,
        int limit,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.ManualChecks.AsNoTracking();
        query = containerId.HasValue
            ? query.Where(m => m.PlantId == plantId || m.ContainerId == containerId.Value)
            : query.Where(m => m.PlantId == plantId);

        // SQLite stores ObservedAtUtc/RecordedAtUtc as ISO-8601 UTC ("O"), which sorts chronologically in SQL.
        return await query
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.RecordedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ManualCheck>> GetLatestForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, ManualCheck>();

        if (plantIds.Count > 0)
        {
            var latestPlantIds = await _dbContext.ManualChecks
                .AsNoTracking()
                .Where(m => m.PlantId.HasValue && plantIds.Contains(m.PlantId.Value) && m.Target == CareTarget.Pot)
                .GroupBy(m => m.PlantId!.Value)
                .Select(g => g
                    .OrderByDescending(m => m.ObservedAtUtc)
                    .ThenByDescending(m => m.RecordedAtUtc)
                    .Select(m => m.Id)
                    .First())
                .ToListAsync(cancellationToken);

            if (latestPlantIds.Count > 0)
            {
                var checks = await _dbContext.ManualChecks
                    .AsNoTracking()
                    .Where(m => latestPlantIds.Contains(m.Id))
                    .ToListAsync(cancellationToken);
                foreach (var check in checks)
                {
                    if (check.PlantId.HasValue)
                    {
                        result[check.PlantId.Value] = check;
                    }
                }
            }
        }

        if (containerIds.Count > 0)
        {
            var latestContainerIds = await _dbContext.ManualChecks
                .AsNoTracking()
                .Where(m => m.ContainerId.HasValue && containerIds.Contains(m.ContainerId.Value) && m.Target == CareTarget.Pot)
                .GroupBy(m => m.ContainerId!.Value)
                .Select(g => g
                    .OrderByDescending(m => m.ObservedAtUtc)
                    .ThenByDescending(m => m.RecordedAtUtc)
                    .Select(m => m.Id)
                    .First())
                .ToListAsync(cancellationToken);

            if (latestContainerIds.Count > 0)
            {
                var checks = await _dbContext.ManualChecks
                    .AsNoTracking()
                    .Where(m => latestContainerIds.Contains(m.Id))
                    .ToListAsync(cancellationToken);
                foreach (var check in checks)
                {
                    if (check.ContainerId.HasValue)
                    {
                        result[check.ContainerId.Value] = check;
                    }
                }
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, ManualCheck>> GetLatestMossPoleForPlantsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, ManualCheck>();
        if (plantIds.Count == 0)
        {
            return result;
        }

        var latestIds = await _dbContext.ManualChecks
            .AsNoTracking()
            .Where(m => m.PlantId.HasValue && plantIds.Contains(m.PlantId.Value) && m.Target == CareTarget.MossPole)
            .GroupBy(m => m.PlantId!.Value)
            .Select(g => g
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.RecordedAtUtc)
                .Select(m => m.Id)
                .First())
            .ToListAsync(cancellationToken);

        if (latestIds.Count > 0)
        {
            var checks = await _dbContext.ManualChecks
                .AsNoTracking()
                .Where(m => latestIds.Contains(m.Id))
                .ToListAsync(cancellationToken);
            foreach (var check in checks)
            {
                if (check.PlantId.HasValue)
                {
                    result[check.PlantId.Value] = check;
                }
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ManualCheck>>> GetRecentForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken)
    {
        var grouped = new Dictionary<Guid, List<ManualCheck>>();
        var cutoff = sinceUtc.ToUniversalTime();

        if (plantIds.Count > 0)
        {
            var plantChecks = await _dbContext.ManualChecks
                .AsNoTracking()
                .Where(m => m.PlantId.HasValue && plantIds.Contains(m.PlantId.Value) && m.Target == CareTarget.Pot && m.ObservedAtUtc >= cutoff)
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.RecordedAtUtc)
                .ToListAsync(cancellationToken);

            foreach (var check in plantChecks)
            {
                var key = check.PlantId!.Value;
                if (!grouped.TryGetValue(key, out var list))
                {
                    list = [];
                    grouped[key] = list;
                }

                if (list.Count < 10)
                {
                    list.Add(check);
                }
            }
        }

        if (containerIds.Count > 0)
        {
            var containerChecks = await _dbContext.ManualChecks
                .AsNoTracking()
                .Where(m => m.ContainerId.HasValue && containerIds.Contains(m.ContainerId.Value) && m.ObservedAtUtc >= cutoff)
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.RecordedAtUtc)
                .ToListAsync(cancellationToken);

            foreach (var check in containerChecks)
            {
                var key = check.ContainerId!.Value;
                if (!grouped.TryGetValue(key, out var list))
                {
                    list = [];
                    grouped[key] = list;
                }

                if (list.Count < 10)
                {
                    list.Add(check);
                }
            }
        }

        return grouped.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<ManualCheck>)kv.Value);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}

public sealed class SensorRepository : ISensorRepository
{
    private readonly SentinelDbContext _dbContext;

    public SensorRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Sensor?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.Sensors
            .Include(s => s.Assignments)
            .Include(s => s.Calibrations)
            .AsSplitQuery()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<Sensor?> GetByExternalIdAsync(
        string sourceSystem,
        string externalDeviceId,
        CancellationToken cancellationToken) =>
        _dbContext.Sensors
            .FirstOrDefaultAsync(
                s => s.SourceSystem == sourceSystem && s.ExternalDeviceId == externalDeviceId,
                cancellationToken);

    public async Task<IReadOnlyDictionary<string, Sensor>> GetByExternalIdsAsync(
        string sourceSystem,
        IReadOnlyCollection<string> externalDeviceIds,
        CancellationToken cancellationToken)
    {
        if (externalDeviceIds.Count == 0)
        {
            return new Dictionary<string, Sensor>(StringComparer.OrdinalIgnoreCase);
        }

        var sensors = await _dbContext.Sensors
            .Where(s => s.SourceSystem == sourceSystem && externalDeviceIds.Contains(s.ExternalDeviceId))
            .ToListAsync(cancellationToken);

        return sensors.ToDictionary(s => s.ExternalDeviceId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<Sensor>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var query = _dbContext.Sensors
            .AsNoTracking()
            .Include(s => s.Assignments.Where(a => a.AssignedUntilUtc == null))
            .Include(s => s.Calibrations.Where(c => c.ValidUntilUtc == null))
            .AsSplitQuery();

        if (!includeInactive)
        {
            query = query.Where(s => s.IsActive);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, (Measurement? Moisture, Measurement? Battery)>> GetLatestMeasurementsBySensorIdsAsync(
        IReadOnlyCollection<Guid> sensorIds,
        CancellationToken cancellationToken)
    {
        if (sensorIds.Count == 0)
        {
            return new Dictionary<Guid, (Measurement?, Measurement?)>();
        }

        var latest = await LoadLatestMeasurementsBySensorAsync(sensorIds, cancellationToken);
        var result = new Dictionary<Guid, (Measurement? Moisture, Measurement? Battery)>();

        foreach (var group in latest.GroupBy(m => m.SensorId))
        {
            var moisture = group.FirstOrDefault(m => m.MetricType == Measurement.MetricSoilMoisture);
            var battery = group.FirstOrDefault(m => m.MetricType == Measurement.MetricBattery);
            result[group.Key] = (moisture, battery);
        }

        return result;
    }

    public async Task AddAsync(Sensor sensor, CancellationToken cancellationToken)
    {
        await _dbContext.Sensors.AddAsync(sensor, cancellationToken);
    }

    public async Task AddAssignmentAsync(SensorAssignment assignment, CancellationToken cancellationToken)
    {
        await _dbContext.SensorAssignments.AddAsync(assignment, cancellationToken);
    }

    public async Task AddCalibrationAsync(SensorCalibration calibration, CancellationToken cancellationToken)
    {
        await _dbContext.SensorCalibrations.AddAsync(calibration, cancellationToken);
    }

    public async Task<IReadOnlyList<SensorAssignment>> GetActiveAssignmentsForTargetAsync(
        Guid? plantId,
        Guid? containerId,
        CancellationToken cancellationToken)
    {
        if (plantId.HasValue)
        {
            return await _dbContext.SensorAssignments
                .Where(a => a.PlantId == plantId.Value && a.AssignedUntilUtc == null)
                .ToListAsync(cancellationToken);
        }

        if (containerId.HasValue)
        {
            return await _dbContext.SensorAssignments
                .Where(a => a.ContainerId == containerId.Value && a.AssignedUntilUtc == null)
                .ToListAsync(cancellationToken);
        }

        return [];
    }

    public async Task<IReadOnlyDictionary<Guid, ActiveSensorSnapshot>> GetActiveSensorSnapshotsForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        CancellationToken cancellationToken)
    {
        if (plantIds.Count == 0 && containerIds.Count == 0)
        {
            return new Dictionary<Guid, ActiveSensorSnapshot>();
        }

        var activeAssignments = await _dbContext.SensorAssignments
            .AsNoTracking()
            .Include(a => a.Sensor)
            .Where(a => a.AssignedUntilUtc == null &&
                ((a.PlantId.HasValue && plantIds.Contains(a.PlantId.Value)) ||
                 (a.ContainerId.HasValue && containerIds.Contains(a.ContainerId.Value))))
            .ToListAsync(cancellationToken);

        if (activeAssignments.Count == 0)
        {
            return new Dictionary<Guid, ActiveSensorSnapshot>();
        }

        var sensorIds = activeAssignments.Select(a => a.SensorId).Distinct().ToList();

        var activeCalibrations = await _dbContext.SensorCalibrations
            .AsNoTracking()
            .Where(c => sensorIds.Contains(c.SensorId) && c.ValidUntilUtc == null)
            .ToListAsync(cancellationToken);

        var calibrationBySensor = activeCalibrations
            .OrderByDescending(c => c.ValidFromUtc)
            .GroupBy(c => c.SensorId)
            .ToDictionary(g => g.Key, g => g.First());

        var latestBySensor = await GetLatestMeasurementsBySensorIdsAsync(sensorIds, cancellationToken);

        var result = new Dictionary<Guid, ActiveSensorSnapshot>();
        foreach (var assignment in activeAssignments.OrderByDescending(a => a.AssignedFromUtc))
        {
            if (assignment.Sensor is null)
            {
                continue;
            }

            var targetKey = assignment.PlantId ?? assignment.ContainerId!.Value;
            if (result.ContainsKey(targetKey))
            {
                continue;
            }

            calibrationBySensor.TryGetValue(assignment.SensorId, out var calibration);
            latestBySensor.TryGetValue(assignment.SensorId, out var latest);

            result[targetKey] = new ActiveSensorSnapshot(
                assignment.Sensor,
                assignment,
                latest.Moisture,
                calibration,
                latest.Battery);
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<(Guid SensorId, DateTimeOffset ObservedAtUtc, string MetricType), Measurement>> FindMeasurementsBatchAsync(
        IReadOnlyCollection<Guid> sensorIds,
        IReadOnlyCollection<DateTimeOffset> observedTimestampsUtc,
        CancellationToken cancellationToken)
    {
        if (sensorIds.Count == 0 || observedTimestampsUtc.Count == 0)
        {
            return new Dictionary<(Guid, DateTimeOffset, string), Measurement>();
        }

        var existing = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => sensorIds.Contains(m.SensorId) && observedTimestampsUtc.Contains(m.ObservedAtUtc))
            .ToListAsync(cancellationToken);

        var map = new Dictionary<(Guid, DateTimeOffset, string), Measurement>(existing.Count);
        foreach (var m in existing)
        {
            map[(m.SensorId, m.ObservedAtUtc, m.MetricType)] = m;
        }

        return map;
    }

    public async Task AddMeasurementAsync(Measurement measurement, CancellationToken cancellationToken)
    {
        await _dbContext.Measurements.AddAsync(measurement, cancellationToken);
    }

    public async Task<IReadOnlyList<Measurement>> GetRecentMeasurementsAsync(
        Guid sensorId,
        int limit,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => m.SensorId == sensorId)
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.ReceivedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> PruneOldMeasurementsAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken cancellationToken)
    {
        var cutoff = olderThanUtc.ToUniversalTime();

        // Preserve both the latest overall measurement and the latest Valid measurement per (SensorId, MetricType)
        // without hydrating the full table into the EF Core ChangeTracker.
        var keepOverallIds = await _dbContext.Measurements
            .AsNoTracking()
            .GroupBy(m => new { m.SensorId, m.MetricType })
            .Select(g => g
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.ReceivedAtUtc)
                .Select(m => m.Id)
                .First())
            .ToListAsync(cancellationToken);

        var keepValidIds = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => m.Quality == MeasurementQuality.Valid)
            .GroupBy(m => new { m.SensorId, m.MetricType })
            .Select(g => g
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.ReceivedAtUtc)
                .Select(m => m.Id)
                .First())
            .ToListAsync(cancellationToken);

        var keepIds = keepOverallIds.Concat(keepValidIds).Distinct().ToList();

        return await _dbContext.Measurements
            .Where(m => m.ObservedAtUtc < cutoff && !keepIds.Contains(m.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);

    private async Task<List<Measurement>> LoadLatestMeasurementsBySensorAsync(
        IReadOnlyCollection<Guid> sensorIds,
        CancellationToken cancellationToken)
    {
        // Fetch ONLY the exact ID of the latest measurement per (SensorId, MetricType) in SQL,
        // avoiding any global timestamp window that would pull historical rows for active sensors.
        var latestIds = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => sensorIds.Contains(m.SensorId))
            .GroupBy(m => new { m.SensorId, m.MetricType })
            .Select(g => g
                .OrderByDescending(m => m.ObservedAtUtc)
                .ThenByDescending(m => m.ReceivedAtUtc)
                .Select(m => m.Id)
                .First())
            .ToListAsync(cancellationToken);

        if (latestIds.Count == 0)
        {
            return [];
        }

        return await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => latestIds.Contains(m.Id))
            .ToListAsync(cancellationToken);
    }
}
