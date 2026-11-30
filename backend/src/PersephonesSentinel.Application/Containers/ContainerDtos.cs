using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Containers;

public sealed record CreateContainerRequest(
    string Name,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes);

public sealed record UpdateContainerRequest(
    string Name,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes);

public sealed record ContainerPlantMemberDto(
    Guid PlantId,
    string PrimaryLabel,
    string? SecondaryLabel,
    bool IsArchived,
    MoisturePreference EffectiveMoisturePreference);

public sealed record ContainerConflictDto(
    bool HasConflict,
    string? ConflictSummary,
    IReadOnlyList<string> ConflictingPreferences);

public sealed record ContainerDto(
    Guid Id,
    string Name,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    ContainerConflictDto Conflict,
    IReadOnlyList<ContainerPlantMemberDto> Plants);
