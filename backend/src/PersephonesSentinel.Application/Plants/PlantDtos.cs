using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Plants;

public sealed record CreatePlantRequest(
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes);

public sealed record UpdatePlantRequest(
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes);

public sealed record RecordWateringRequest(
    DateTimeOffset? OccurredAtUtc,
    int? WaterAmountMl,
    string? Notes);

public sealed record CareEventDto(
    Guid Id,
    Guid PlantId,
    CareEventType EventType,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset RecordedAtUtc,
    int? WaterAmountMl,
    string? Notes);

public sealed record PlantCareAssessmentDto(
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    SensorSuitability SubstrateSensorSuitability);

public sealed record PlantSummaryDto(
    Guid Id,
    string PrimaryLabel,
    string? SecondaryLabel,
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    bool IsArchived,
    DateTimeOffset CreatedAtUtc,
    PlantCareAssessmentDto Assessment);

public sealed record PlantDetailDto(
    Guid Id,
    string PrimaryLabel,
    string? SecondaryLabel,
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes,
    bool IsArchived,
    DateTimeOffset? ArchivedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    PlantCareAssessmentDto Assessment,
    IReadOnlyList<CareEventDto> CareEvents);
