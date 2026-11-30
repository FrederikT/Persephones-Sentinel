using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Tasks;

public sealed record CareTaskDto(
    Guid PlantId,
    string PlantLabel,
    string? LocationName,
    CareTaskCategory Category,
    TaskPriority Priority,
    string Title,
    string Reason,
    string DataBasisLabel,
    string ResolvingActionHint,
    bool IsSnoozed,
    DateTimeOffset? SnoozedUntilUtc,
    string? SnoozeReason);

public sealed record SnoozeCareTaskRequest(
    Guid PlantId,
    CareTaskCategory Category,
    DateTimeOffset SnoozedUntilUtc,
    string? Reason);

public sealed record CareTaskSnoozeDto(
    Guid Id,
    Guid PlantId,
    CareTaskCategory Category,
    DateTimeOffset SnoozedUntilUtc,
    string? Reason,
    DateTimeOffset UpdatedAtUtc);
