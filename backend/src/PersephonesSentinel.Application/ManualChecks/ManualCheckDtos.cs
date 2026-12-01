using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.ManualChecks;

public sealed record RecordManualCheckRequest(
    Guid? PlantId,
    Guid? ContainerId,
    MoistureStatus MoistureStatus,
    DateTimeOffset? ObservedAtUtc,
    string? CheckMethod,
    string? Notes,
    CareTarget Target = CareTarget.Pot);

public sealed record ManualCheckDto(
    Guid Id,
    Guid? PlantId,
    Guid? ContainerId,
    DateTimeOffset ObservedAtUtc,
    DateTimeOffset RecordedAtUtc,
    string? CheckMethod,
    MoistureStatus MoistureStatus,
    string? Notes,
    CareTarget Target = CareTarget.Pot);
