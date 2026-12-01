using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Abstractions;

public interface IManualCheckRepository
{
    Task AddAsync(ManualCheck manualCheck, CancellationToken cancellationToken);
    Task<IReadOnlyList<ManualCheck>> ListForPlantAsync(
        Guid plantId,
        Guid? containerId,
        int limit,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, ManualCheck>> GetLatestForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, ManualCheck>> GetLatestMossPoleForPlantsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<ManualCheck>>> GetRecentForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ISensorRepository
{
    Task<Sensor?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Sensor?> GetByExternalIdAsync(string sourceSystem, string externalDeviceId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, Sensor>> GetByExternalIdsAsync(
        string sourceSystem,
        IReadOnlyCollection<string> externalDeviceIds,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<Sensor>> ListAsync(bool includeInactive, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, (Measurement? Moisture, Measurement? Battery)>> GetLatestMeasurementsBySensorIdsAsync(
        IReadOnlyCollection<Guid> sensorIds,
        CancellationToken cancellationToken);
    Task AddAsync(Sensor sensor, CancellationToken cancellationToken);
    Task AddAssignmentAsync(SensorAssignment assignment, CancellationToken cancellationToken);
    Task AddCalibrationAsync(SensorCalibration calibration, CancellationToken cancellationToken);
    Task<IReadOnlyList<SensorAssignment>> GetActiveAssignmentsForTargetAsync(
        Guid? plantId,
        Guid? containerId,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, ActiveSensorSnapshot>> GetActiveSensorSnapshotsForTargetsAsync(
        IReadOnlyCollection<Guid> plantIds,
        IReadOnlyCollection<Guid> containerIds,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<(Guid SensorId, DateTimeOffset ObservedAtUtc, string MetricType), Measurement>> FindMeasurementsBatchAsync(
        IReadOnlyCollection<Guid> sensorIds,
        IReadOnlyCollection<DateTimeOffset> observedTimestampsUtc,
        CancellationToken cancellationToken);
    Task AddMeasurementAsync(Measurement measurement, CancellationToken cancellationToken);
    Task<IReadOnlyList<Measurement>> GetRecentMeasurementsAsync(
        Guid sensorId,
        int limit,
        CancellationToken cancellationToken);
    Task<int> PruneOldMeasurementsAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
