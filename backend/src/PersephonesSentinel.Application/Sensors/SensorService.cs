using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Sensors;

public sealed class SensorService
{
    public const string SupportedSchemaVersion = "1.0";
    public const int MaxIngestBatchSize = 500;
    private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    private readonly ISensorRepository _sensorRepository;
    private readonly IPlantRepository _plantRepository;
    private readonly IContainerRepository _containerRepository;
    private readonly IClock _clock;
    private readonly SensorOptions _options;

    public SensorService(
        ISensorRepository sensorRepository,
        IPlantRepository plantRepository,
        IContainerRepository containerRepository,
        IClock clock,
        SensorOptions options)
    {
        _sensorRepository = sensorRepository;
        _plantRepository = plantRepository;
        _containerRepository = containerRepository;
        _clock = clock;
        _options = options;
    }

    public async Task<IReadOnlyList<SensorSummaryDto>> ListAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var sensors = await _sensorRepository.ListAsync(includeInactive, cancellationToken);
        var nowUtc = _clock.UtcNow;

        return sensors
            .Select(s => MapSummary(s, nowUtc))
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<SensorDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var sensor = await GetRequiredSensorAsync(id, cancellationToken);
        var recent = await _sensorRepository.GetRecentMeasurementsAsync(sensor.Id, 50, cancellationToken);
        return MapDetail(sensor, recent, _clock.UtcNow);
    }

    public async Task<SensorDetailDto> CreateAsync(
        CreateSensorRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedSource = Sensor.NormalizeSourceSystem(request.SourceSystem);
        var normalizedDeviceId = (request.ExternalDeviceId ?? string.Empty).Trim();

        var existing = await _sensorRepository.GetByExternalIdAsync(
            normalizedSource,
            normalizedDeviceId,
            cancellationToken);
        if (existing is not null)
        {
            throw new DomainValidationException(
                $"Ein Sensor mit Quellsystem „{normalizedSource}“ und Geräte-ID „{normalizedDeviceId}“ existiert bereits.");
        }

        var sensor = Sensor.Create(
            normalizedSource,
            normalizedDeviceId,
            request.DisplayName,
            request.SensorKind,
            request.StaleAfterMinutes,
            _clock.UtcNow);

        await _sensorRepository.AddAsync(sensor, cancellationToken);
        await _sensorRepository.SaveChangesAsync(cancellationToken);

        return MapDetail(sensor, [], _clock.UtcNow);
    }

    public async Task<SensorDetailDto> UpdateAsync(
        Guid id,
        UpdateSensorRequest request,
        CancellationToken cancellationToken)
    {
        var sensor = await GetRequiredSensorAsync(id, cancellationToken);
        sensor.Update(
            request.DisplayName,
            request.SensorKind,
            request.StaleAfterMinutes,
            request.IsActive,
            _clock.UtcNow);

        await _sensorRepository.SaveChangesAsync(cancellationToken);

        var recent = await _sensorRepository.GetRecentMeasurementsAsync(sensor.Id, 50, cancellationToken);
        return MapDetail(sensor, recent, _clock.UtcNow);
    }

    public async Task<SensorDetailDto> AssignAsync(
        Guid sensorId,
        AssignSensorRequest request,
        CancellationToken cancellationToken)
    {
        var sensor = await GetRequiredSensorAsync(sensorId, cancellationToken);
        if (!sensor.IsActive)
        {
            throw new DomainValidationException("Ein deaktivierter Sensor kann nicht zugeordnet werden.");
        }

        var hasPlant = request.PlantId.HasValue && request.PlantId.Value != Guid.Empty;
        var hasContainer = request.ContainerId.HasValue && request.ContainerId.Value != Guid.Empty;
        if (hasPlant == hasContainer)
        {
            throw new DomainValidationException(
                "Bitte genau eine Pflanze oder ein gemeinsames Pflanzgefäß für die Sensorzuordnung angeben.");
        }

        if (hasPlant)
        {
            var plant = await _plantRepository.GetByIdAsync(request.PlantId!.Value, cancellationToken);
            if (plant is null)
            {
                throw new EntityNotFoundException("Pflanze", request.PlantId.Value);
            }

            if (plant.IsArchived)
            {
                throw new DomainValidationException("Einer archivierten Pflanze kann kein Sensor zugeordnet werden.");
            }
        }
        else
        {
            var container = await _containerRepository.GetByIdAsync(request.ContainerId!.Value, cancellationToken);
            if (container is null)
            {
                throw new EntityNotFoundException("Pflanzgefäß", request.ContainerId.Value);
            }
        }

        var effectiveFromUtc = (request.AssignedFromUtc ?? _clock.UtcNow).ToUniversalTime();

        // Close any active assignment currently held by this sensor.
        foreach (var activeAssignment in sensor.Assignments.Where(a => a.IsActive))
        {
            activeAssignment.Close(effectiveFromUtc);
        }

        // Close any active assignment currently pointing to the same target plant/container (sensor replacement, QS-03).
        var existingTargetAssignments = await _sensorRepository.GetActiveAssignmentsForTargetAsync(
            hasPlant ? request.PlantId : null,
            hasContainer ? request.ContainerId : null,
            cancellationToken);
        foreach (var existingTarget in existingTargetAssignments)
        {
            existingTarget.Close(effectiveFromUtc);
        }

        var assignment = SensorAssignment.Create(
            sensor.Id,
            hasPlant ? request.PlantId : null,
            hasContainer ? request.ContainerId : null,
            effectiveFromUtc,
            request.Notes);

        await _sensorRepository.AddAssignmentAsync(assignment, cancellationToken);
        await _sensorRepository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredSensorAsync(sensor.Id, cancellationToken);
        var recent = await _sensorRepository.GetRecentMeasurementsAsync(sensor.Id, 50, cancellationToken);
        return MapDetail(reloaded, recent, _clock.UtcNow);
    }

    public async Task<SensorDetailDto> UnassignAsync(Guid sensorId, CancellationToken cancellationToken)
    {
        var sensor = await GetRequiredSensorAsync(sensorId, cancellationToken);
        var nowUtc = _clock.UtcNow;

        foreach (var activeAssignment in sensor.Assignments.Where(a => a.IsActive))
        {
            activeAssignment.Close(nowUtc);
        }

        await _sensorRepository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredSensorAsync(sensor.Id, cancellationToken);
        var recent = await _sensorRepository.GetRecentMeasurementsAsync(sensor.Id, 50, cancellationToken);
        return MapDetail(reloaded, recent, nowUtc);
    }

    public async Task<SensorDetailDto> AddCalibrationAsync(
        Guid sensorId,
        CreateSensorCalibrationRequest request,
        CancellationToken cancellationToken)
    {
        var sensor = await GetRequiredSensorAsync(sensorId, cancellationToken);
        var nowUtc = _clock.UtcNow;
        var validFromUtc = (request.ValidFromUtc ?? nowUtc).ToUniversalTime();

        // Versioned calibration: close previous active calibration without modifying any raw measurements (PS-SE-006, QS-03).
        foreach (var activeCalibration in sensor.Calibrations.Where(c => c.IsActive))
        {
            activeCalibration.Close(validFromUtc);
        }

        var calibration = SensorCalibration.Create(
            sensor.Id,
            request.SubstrateType,
            request.DryRawValue,
            request.WetRawValue,
            validFromUtc,
            request.Notes,
            nowUtc);

        await _sensorRepository.AddCalibrationAsync(calibration, cancellationToken);
        await _sensorRepository.SaveChangesAsync(cancellationToken);

        var reloaded = await GetRequiredSensorAsync(sensor.Id, cancellationToken);
        var recent = await _sensorRepository.GetRecentMeasurementsAsync(sensor.Id, 50, cancellationToken);
        return MapDetail(reloaded, recent, nowUtc);
    }

    public async Task<IReadOnlyList<MeasurementDto>> GetMeasurementsAsync(
        Guid sensorId,
        int limit,
        CancellationToken cancellationToken)
    {
        _ = await GetRequiredSensorAsync(sensorId, cancellationToken);
        var clamped = Math.Clamp(limit, 1, 500);
        var items = await _sensorRepository.GetRecentMeasurementsAsync(sensorId, clamped, cancellationToken);
        return items.Select(MapMeasurement).ToList();
    }

    public async Task<SensorIngestResponseDto> IngestReadingsAsync(
        SensorIngestRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(request.SchemaVersion?.Trim(), SupportedSchemaVersion, StringComparison.Ordinal))
        {
            throw new DomainValidationException(
                $"Nicht unterstützte schemaVersion '{request.SchemaVersion}'. Erwartet: '{SupportedSchemaVersion}'.");
        }

        var normalizedSource = Sensor.NormalizeSourceSystem(request.SourceSystem);

        if (request.Readings is null || request.Readings.Count == 0)
        {
            throw new DomainValidationException("Das Feld 'readings' muss mindestens einen Messwert enthalten.");
        }

        if (request.Readings.Count > MaxIngestBatchSize)
        {
            throw new DomainValidationException(
                $"Pro Ingest-Anfrage sind höchstens {MaxIngestBatchSize} Messwerte zulässig.");
        }

        var nowUtc = _clock.UtcNow;
        var sensorCache = new Dictionary<string, Sensor?>(StringComparer.OrdinalIgnoreCase);
        var batchSeen = new Dictionary<(Guid SensorId, DateTimeOffset ObservedAtUtc, string MetricType), Measurement>();

        var results = new List<SensorIngestItemResultDto>(request.Readings.Count);
        int accepted = 0, duplicates = 0, ignored = 0, conflicts = 0, rejected = 0, unknownSensors = 0;

        for (var i = 0; i < request.Readings.Count; i++)
        {
            var item = request.Readings[i];
            var deviceId = (item.ExternalDeviceId ?? string.Empty).Trim();
            var metric = (item.Metric ?? string.Empty).Trim().ToLowerInvariant();

            if (string.IsNullOrEmpty(deviceId) || deviceId.Length > Sensor.MaxExternalDeviceIdLength)
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", "Ungültige oder fehlende externalDeviceId."));
                continue;
            }

            if (string.IsNullOrEmpty(metric))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", "Fehlende Messgröße (metric)."));
                continue;
            }

            if (!double.IsFinite(item.Value))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", "Messwert (value) muss endlich sein."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.Unit) || item.Unit.Trim().Length > Measurement.MaxUnitLength)
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", "Ungültige oder fehlende Einheit (unit)."));
                continue;
            }

            var observedAtUtc = item.ObservedAtUtc.ToUniversalTime();
            if (observedAtUtc > nowUtc.Add(MaxFutureSkew))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", "Messzeitpunkt liegt mehr als 5 Minuten in der Zukunft."));
                continue;
            }

            if (!TryParseValueKind(item.ValueKind, out var valueKind))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", $"Ungültiger valueKind '{item.ValueKind}'. Erlaubt: raw, calibrated, physical."));
                continue;
            }

            if (!TryParseQuality(item.Quality, out var quality))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", $"Ungültige quality '{item.Quality}'. Erlaubt: valid, suspect, out_of_range."));
                continue;
            }

            if (!TryParseAvailability(item.Availability, out var availability))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", $"Ungültige availability '{item.Availability}'. Erlaubt: online, offline, unknown."));
                continue;
            }

            // Room climate & combo-sensor metrics are accepted in the contract and ignored cleanly in V1.0.
            if (Measurement.IgnoredInteropMetrics.Contains(metric))
            {
                ignored++;
                results.Add(new(
                    i,
                    deviceId,
                    metric,
                    "ignored",
                    $"Messgröße '{metric}' ist für zukünftige Raumklima-Interoperabilität reserviert und wird in V1.0 nicht gespeichert."));
                continue;
            }

            if (!Measurement.SupportedStoredMetrics.Contains(metric))
            {
                rejected++;
                results.Add(new(i, deviceId, metric, "rejected", $"Unbekannte Messgröße '{metric}'."));
                continue;
            }

            if (!sensorCache.TryGetValue(deviceId, out var sensor))
            {
                sensor = await _sensorRepository.GetByExternalIdAsync(normalizedSource, deviceId, cancellationToken);
                sensorCache[deviceId] = sensor;
            }

            if (sensor is null)
            {
                unknownSensors++;
                results.Add(new(
                    i,
                    deviceId,
                    metric,
                    "unknown_sensor",
                    $"Sensor ({normalizedSource}, {deviceId}) ist nicht registriert. Es erfolgt keine automatische Pflanzenzuordnung."));
                continue;
            }

            // Always record sensor contact/availability when a registered sensor reports.
            sensor.RecordContact(observedAtUtc, availability, nowUtc);

            var key = (sensor.Id, observedAtUtc, metric);
            if (!batchSeen.TryGetValue(key, out var existingMeasurement))
            {
                existingMeasurement = await _sensorRepository.FindMeasurementAsync(
                    sensor.Id,
                    observedAtUtc,
                    metric,
                    cancellationToken);
            }

            if (existingMeasurement is not null)
            {
                if (existingMeasurement.IsExactDuplicateOf(item.Value, item.Unit, valueKind))
                {
                    duplicates++;
                    results.Add(new(i, deviceId, metric, "duplicate", null));
                }
                else
                {
                    conflicts++;
                    results.Add(new(
                        i,
                        deviceId,
                        metric,
                        "conflict",
                        "Für denselben Sensor, Zeitstempel und dieselbe Messgröße existiert bereits ein abweichender Rohwert; der bestehende Rohwert wurde nicht überschrieben."));
                }

                continue;
            }

            var measurement = Measurement.Create(
                sensor.Id,
                observedAtUtc,
                nowUtc,
                metric,
                item.Value,
                item.Unit,
                valueKind,
                quality,
                item.ExternalReadingId);

            await _sensorRepository.AddMeasurementAsync(measurement, cancellationToken);
            batchSeen[key] = measurement;
            accepted++;
            results.Add(new(i, deviceId, metric, "accepted", null));
        }

        if (accepted > 0 || sensorCache.Values.Any(s => s is not null))
        {
            await _sensorRepository.SaveChangesAsync(cancellationToken);
        }

        return new SensorIngestResponseDto(
            accepted,
            duplicates,
            ignored,
            conflicts,
            rejected,
            unknownSensors,
            results);
    }

    public async Task<SensorPruneResultDto> PruneOldMeasurementsAsync(CancellationToken cancellationToken)
    {
        var retentionDays = Math.Max(0, _options.RetentionDays);
        if (retentionDays == 0)
        {
            return new SensorPruneResultDto(0, 0, null);
        }

        var cutoffUtc = _clock.UtcNow.AddDays(-retentionDays);
        var deleted = await _sensorRepository.PruneOldMeasurementsAsync(cutoffUtc, cancellationToken);
        return new SensorPruneResultDto(deleted, retentionDays, cutoffUtc);
    }

    private async Task<Sensor> GetRequiredSensorAsync(Guid id, CancellationToken cancellationToken)
    {
        var sensor = await _sensorRepository.GetByIdAsync(id, cancellationToken);
        if (sensor is null)
        {
            throw new EntityNotFoundException("Sensor", id);
        }

        return sensor;
    }

    private static bool TryParseValueKind(string? raw, out MeasurementValueKind valueKind)
    {
        switch ((raw ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "raw":
                valueKind = MeasurementValueKind.Raw;
                return true;
            case "calibrated":
                valueKind = MeasurementValueKind.Calibrated;
                return true;
            case "physical":
                valueKind = MeasurementValueKind.Physical;
                return true;
            default:
                valueKind = default;
                return false;
        }
    }

    private static bool TryParseQuality(string? raw, out MeasurementQuality quality)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            quality = MeasurementQuality.Valid;
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "valid":
                quality = MeasurementQuality.Valid;
                return true;
            case "suspect":
                quality = MeasurementQuality.Suspect;
                return true;
            case "out_of_range":
                quality = MeasurementQuality.OutOfRange;
                return true;
            default:
                quality = default;
                return false;
        }
    }

    private static bool TryParseAvailability(string? raw, out SensorAvailability? availability)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            availability = null;
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "online":
                availability = SensorAvailability.Online;
                return true;
            case "offline":
                availability = SensorAvailability.Offline;
                return true;
            case "unknown":
                availability = SensorAvailability.Unknown;
                return true;
            default:
                availability = null;
                return false;
        }
    }

    public static SensorFreshness ComputeFreshness(
        Sensor sensor,
        Measurement? latestMoisture,
        DateTimeOffset nowUtc)
    {
        if (!sensor.IsActive || sensor.Availability == SensorAvailability.Offline)
        {
            return SensorFreshness.Unreachable;
        }

        if (latestMoisture is null)
        {
            return SensorFreshness.NoData;
        }

        return (nowUtc.ToUniversalTime() - latestMoisture.ObservedAtUtc).TotalMinutes > sensor.StaleAfterMinutes
            ? SensorFreshness.Stale
            : SensorFreshness.Current;
    }

    public static SensorSummaryDto MapSummary(Sensor sensor, DateTimeOffset nowUtc)
    {
        var activeAssignment = sensor.Assignments
            .Where(a => a.IsActive)
            .OrderByDescending(a => a.AssignedFromUtc)
            .FirstOrDefault();

        var activeCalibration = sensor.Calibrations
            .Where(c => c.IsActive)
            .OrderByDescending(c => c.ValidFromUtc)
            .FirstOrDefault();

        var latestMoisture = sensor.Measurements
            .Where(m => m.MetricType == Measurement.MetricSoilMoisture)
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.ReceivedAtUtc)
            .FirstOrDefault();

        var latestBattery = sensor.Measurements
            .Where(m => m.MetricType == Measurement.MetricBattery)
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.ReceivedAtUtc)
            .FirstOrDefault();

        return new SensorSummaryDto(
            sensor.Id,
            sensor.SourceSystem,
            sensor.ExternalDeviceId,
            sensor.DisplayName,
            sensor.SensorKind,
            sensor.StaleAfterMinutes,
            sensor.Availability,
            ComputeFreshness(sensor, latestMoisture, nowUtc),
            sensor.LastSeenAtUtc,
            sensor.IsActive,
            activeAssignment is not null ? MapAssignment(activeAssignment) : null,
            activeCalibration is not null ? MapCalibration(activeCalibration) : null,
            latestMoisture is not null ? MapMeasurement(latestMoisture) : null,
            latestBattery is not null ? MapMeasurement(latestBattery) : null);
    }

    private static SensorDetailDto MapDetail(
        Sensor sensor,
        IReadOnlyList<Measurement> recentMeasurements,
        DateTimeOffset nowUtc)
    {
        var assignments = sensor.Assignments
            .OrderByDescending(a => a.AssignedFromUtc)
            .Select(MapAssignment)
            .ToList();

        var calibrations = sensor.Calibrations
            .OrderByDescending(c => c.ValidFromUtc)
            .Select(MapCalibration)
            .ToList();

        var latestMoisture = recentMeasurements
            .Where(m => m.MetricType == Measurement.MetricSoilMoisture)
            .OrderByDescending(m => m.ObservedAtUtc)
            .ThenByDescending(m => m.ReceivedAtUtc)
            .FirstOrDefault();

        return new SensorDetailDto(
            sensor.Id,
            sensor.SourceSystem,
            sensor.ExternalDeviceId,
            sensor.DisplayName,
            sensor.SensorKind,
            sensor.StaleAfterMinutes,
            sensor.Availability,
            ComputeFreshness(sensor, latestMoisture, nowUtc),
            sensor.LastSeenAtUtc,
            sensor.IsActive,
            sensor.CreatedAtUtc,
            sensor.UpdatedAtUtc,
            assignments.FirstOrDefault(a => a.IsActive),
            calibrations.FirstOrDefault(c => c.IsActive),
            assignments,
            calibrations,
            recentMeasurements.Select(MapMeasurement).ToList());
    }

    public static SensorAssignmentDto MapAssignment(SensorAssignment a) =>
        new(a.Id, a.SensorId, a.PlantId, a.ContainerId, a.AssignedFromUtc, a.AssignedUntilUtc, a.IsActive, a.Notes);

    public static SensorCalibrationDto MapCalibration(SensorCalibration c) =>
        new(
            c.Id,
            c.SensorId,
            c.SubstrateType,
            c.ValidFromUtc,
            c.ValidUntilUtc,
            c.DryRawValue,
            c.WetRawValue,
            c.InvertedScale,
            c.IsActive,
            c.Notes,
            c.CreatedAtUtc);

    public static MeasurementDto MapMeasurement(Measurement m) =>
        new(
            m.Id,
            m.SensorId,
            m.ObservedAtUtc,
            m.ReceivedAtUtc,
            m.MetricType,
            m.RawValue,
            m.Unit,
            m.ValueKind,
            m.Quality,
            m.ExternalReadingId);
}
