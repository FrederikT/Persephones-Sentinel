using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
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

        var items = await query.ToListAsync(cancellationToken);
        return items
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.RecordedAtUtc)
            .Take(limit)
            .ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, ManualCheck>> GetLatestForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        CancellationToken cancellationToken)
    {
        if (plantIds.Count == 0 && containerIds.Count == 0)
        {
            return new Dictionary<Guid, ManualCheck>();
        }

        var items = await _dbContext.ManualChecks
            .AsNoTracking()
            .Where(m =>
                (m.PlantId.HasValue && plantIds.Contains(m.PlantId.Value)) ||
                (m.ContainerId.HasValue && containerIds.Contains(m.ContainerId.Value)))
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, ManualCheck>();
        foreach (var check in items.OrderByDescending(m => m.ObservedAtUtc).ThenByDescending(m => m.RecordedAtUtc))
        {
            var key = check.PlantId ?? check.ContainerId!.Value;
            result.TryAdd(key, check);
        }

        return result;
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

    public async Task<IReadOnlyList<Sensor>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var query = _dbContext.Sensors
            .Include(s => s.Assignments)
            .Include(s => s.Calibrations)
            .AsSplitQuery();

        if (!includeInactive)
        {
            query = query.Where(s => s.IsActive);
        }

        var sensors = await query.ToListAsync(cancellationToken);
        if (sensors.Count == 0)
        {
            return sensors;
        }

        var sensorIds = sensors.Select(s => s.Id).ToList();
        var latestMeasurements = await LoadLatestMeasurementsBySensorAsync(sensorIds, cancellationToken);

        // Attach only the latest moisture/battery measurements in memory via EF navigation fixup.
        foreach (var measurement in latestMeasurements)
        {
            _dbContext.Entry(measurement).State = EntityState.Unchanged;
        }

        return sensors;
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

        var latestMeasurements = await LoadLatestMeasurementsBySensorAsync(sensorIds, cancellationToken);
        var moistureBySensor = latestMeasurements
            .Where(m => m.MetricType == Measurement.MetricSoilMoisture)
            .GroupBy(m => m.SensorId)
            .ToDictionary(g => g.Key, g => g.First());
        var batteryBySensor = latestMeasurements
            .Where(m => m.MetricType == Measurement.MetricBattery)
            .GroupBy(m => m.SensorId)
            .ToDictionary(g => g.Key, g => g.First());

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
            moistureBySensor.TryGetValue(assignment.SensorId, out var moisture);
            batteryBySensor.TryGetValue(assignment.SensorId, out var battery);

            result[targetKey] = new ActiveSensorSnapshot(
                assignment.Sensor,
                assignment,
                moisture,
                calibration,
                battery);
        }

        return result;
    }

    public Task<Measurement?> FindMeasurementAsync(
        Guid sensorId,
        DateTimeOffset observedAtUtc,
        string metricType,
        CancellationToken cancellationToken)
    {
        var utcObserved = observedAtUtc.ToUniversalTime();
        var normalizedMetric = metricType.Trim().ToLowerInvariant();

        return _dbContext.Measurements
            .FirstOrDefaultAsync(
                m => m.SensorId == sensorId
                    && m.ObservedAtUtc == utcObserved
                    && m.MetricType == normalizedMetric,
                cancellationToken);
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
        var items = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => m.SensorId == sensorId)
            .ToListAsync(cancellationToken);

        return items
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.ReceivedAtUtc)
            .Take(limit)
            .ToList();
    }

    public async Task<int> PruneOldMeasurementsAsync(
        DateTimeOffset olderThanUtc,
        CancellationToken cancellationToken)
    {
        var cutoff = olderThanUtc.ToUniversalTime();
        var allMeasurements = await _dbContext.Measurements
            .OrderByDescending(m => m.ObservedAtUtc)
            .ToListAsync(cancellationToken);

        // Always keep at least the latest measurement per (SensorId, MetricType).
        var keepLatestIds = allMeasurements
            .GroupBy(m => (m.SensorId, m.MetricType))
            .Select(g => g.OrderByDescending(m => m.ObservedAtUtc).ThenByDescending(m => m.ReceivedAtUtc).First().Id)
            .ToHashSet();

        var toDelete = allMeasurements
            .Where(m => m.ObservedAtUtc < cutoff && !keepLatestIds.Contains(m.Id))
            .ToList();

        if (toDelete.Count == 0)
        {
            return 0;
        }

        _dbContext.Measurements.RemoveRange(toDelete);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return toDelete.Count;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);

    private async Task<List<Measurement>> LoadLatestMeasurementsBySensorAsync(
        IReadOnlyCollection<Guid> sensorIds,
        CancellationToken cancellationToken)
    {
        // SQLite stores ObservedAtUtc as ISO-8601 UTC string ("O"), which sorts lexicographically in chronological order.
        var latestTimestamps = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => sensorIds.Contains(m.SensorId))
            .GroupBy(m => new { m.SensorId, m.MetricType })
            .Select(g => new
            {
                g.Key.SensorId,
                g.Key.MetricType,
                MaxObservedAtUtc = g.Max(m => m.ObservedAtUtc)
            })
            .ToListAsync(cancellationToken);

        if (latestTimestamps.Count == 0)
        {
            return [];
        }

        var minMaxObserved = latestTimestamps.Min(x => x.MaxObservedAtUtc);
        var candidates = await _dbContext.Measurements
            .AsNoTracking()
            .Where(m => sensorIds.Contains(m.SensorId) && m.ObservedAtUtc >= minMaxObserved)
            .ToListAsync(cancellationToken);

        var latestKeys = latestTimestamps
            .Select(x => (x.SensorId, x.MetricType, x.MaxObservedAtUtc))
            .ToHashSet();

        return candidates
            .Where(m => latestKeys.Contains((m.SensorId, m.MetricType, m.ObservedAtUtc)))
            .GroupBy(m => (m.SensorId, m.MetricType))
            .Select(g => g.OrderByDescending(m => m.ReceivedAtUtc).First())
            .ToList();
    }
}
