using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Care;

public sealed record CreateCareEventRequest(
    CareEventType EventType,
    DateTimeOffset? OccurredAtUtc = null,
    int? WaterAmountMl = null,
    Guid? FertilizerId = null,
    string? DosageText = null,
    bool? RepottingPreFertilized = null,
    int? PreFertilizedDurationWeeks = null,
    SubstrateType? NewSubstrateType = null,
    string? CustomEventLabel = null,
    string? Notes = null,
    CareTarget Target = CareTarget.Pot);

public sealed record UpdateCareEventRequest(
    DateTimeOffset OccurredAtUtc,
    int? WaterAmountMl = null,
    Guid? FertilizerId = null,
    string? DosageText = null,
    bool? RepottingPreFertilized = null,
    int? PreFertilizedDurationWeeks = null,
    SubstrateType? NewSubstrateType = null,
    string? CustomEventLabel = null,
    string? Notes = null);

public sealed record CancelCareEventRequest(string? Reason = null);

public sealed record BulkCareEventItemRequest(
    Guid PlantId,
    int? WaterAmountMl = null,
    Guid? FertilizerId = null,
    string? DosageText = null,
    string? Notes = null);

public sealed record BulkCareEventsRequest(
    CareEventType EventType,
    DateTimeOffset? OccurredAtUtc,
    Guid? DefaultFertilizerId,
    string? DefaultDosageText,
    string? DefaultNotes,
    IReadOnlyList<BulkCareEventItemRequest> Items,
    CareTarget Target = CareTarget.Pot);

public sealed record BulkCareEventsResult(
    int CreatedCount,
    IReadOnlyList<Plants.CareEventDto> Events);
