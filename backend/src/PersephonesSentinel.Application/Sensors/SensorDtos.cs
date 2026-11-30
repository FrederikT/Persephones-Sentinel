using System.Text.Json.Serialization;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Sensors;

public sealed record CreateSensorRequest(
    string SourceSystem,
    string ExternalDeviceId,
    string DisplayName,
    SensorKind SensorKind,
    int? StaleAfterMinutes);

public sealed record UpdateSensorRequest(
    string DisplayName,
    SensorKind SensorKind,
    int StaleAfterMinutes,
    bool IsActive);

public sealed record AssignSensorRequest(
    Guid? PlantId,
    Guid? ContainerId,
    DateTimeOffset? AssignedFromUtc,
    string? Notes);

public sealed record CreateSensorCalibrationRequest(
    SubstrateType SubstrateType,
    [property: JsonRequired] double DryRawValue,
    [property: JsonRequired] double WetRawValue,
    DateTimeOffset? ValidFromUtc,
    string? Notes);

public sealed record SensorAssignmentDto(
    Guid Id,
    Guid SensorId,
    Guid? PlantId,
    Guid? ContainerId,
    DateTimeOffset AssignedFromUtc,
    DateTimeOffset? AssignedUntilUtc,
    bool IsActive,
    string? Notes);

public sealed record SensorCalibrationDto(
    Guid Id,
    Guid SensorId,
    SubstrateType SubstrateType,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset? ValidUntilUtc,
    double DryRawValue,
    double WetRawValue,
    bool InvertedScale,
    bool IsActive,
    string? Notes,
    DateTimeOffset CreatedAtUtc);

public sealed record MeasurementDto(
    Guid Id,
    Guid SensorId,
    DateTimeOffset ObservedAtUtc,
    DateTimeOffset ReceivedAtUtc,
    string MetricType,
    double RawValue,
    string Unit,
    MeasurementValueKind ValueKind,
    MeasurementQuality Quality,
    string? ExternalReadingId);

public sealed record SensorSummaryDto(
    Guid Id,
    string SourceSystem,
    string ExternalDeviceId,
    string DisplayName,
    SensorKind SensorKind,
    int StaleAfterMinutes,
    SensorAvailability Availability,
    SensorFreshness Freshness,
    DateTimeOffset? LastSeenAtUtc,
    bool IsActive,
    SensorAssignmentDto? ActiveAssignment,
    SensorCalibrationDto? ActiveCalibration,
    MeasurementDto? LatestMoistureMeasurement,
    MeasurementDto? LatestBatteryMeasurement);

public sealed record SensorDetailDto(
    Guid Id,
    string SourceSystem,
    string ExternalDeviceId,
    string DisplayName,
    SensorKind SensorKind,
    int StaleAfterMinutes,
    SensorAvailability Availability,
    SensorFreshness Freshness,
    DateTimeOffset? LastSeenAtUtc,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    SensorAssignmentDto? ActiveAssignment,
    SensorCalibrationDto? ActiveCalibration,
    MeasurementDto? LatestMoistureMeasurement,
    MeasurementDto? LatestBatteryMeasurement,
    IReadOnlyList<SensorAssignmentDto> Assignments,
    IReadOnlyList<SensorCalibrationDto> Calibrations,
    IReadOnlyList<MeasurementDto> RecentMeasurements);

// --- ADR 0006 Language-Neutral Versioned HTTP JSON Ingest Contract (v1.0) ---

public sealed record SensorIngestRequest(
    string SchemaVersion,
    string SourceSystem,
    IReadOnlyList<SensorIngestReadingItem?> Readings);

public sealed record SensorIngestReadingItem(
    string? ExternalDeviceId,
    DateTimeOffset? ObservedAtUtc,
    string? Metric,
    double? Value,
    string? Unit,
    string? ValueKind,
    string? Quality = null,
    string? Availability = null,
    string? ExternalReadingId = null);

public sealed record SensorIngestItemResultDto(
    int Index,
    string ExternalDeviceId,
    string Metric,
    string Outcome,
    string? Reason);

public sealed record SensorIngestResponseDto(
    int Accepted,
    int Duplicates,
    int Ignored,
    int Conflicts,
    int Rejected,
    int UnknownSensors,
    IReadOnlyList<SensorIngestItemResultDto> Results);

public sealed record SensorPruneResultDto(
    int DeletedMeasurements,
    int RetentionDays,
    DateTimeOffset? CutoffUtc);
