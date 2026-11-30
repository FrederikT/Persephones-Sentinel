using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Fertilizers;

public sealed record FertilizerDto(
    Guid Id,
    string Name,
    FertilizerType Type,
    string? NpkRatio,
    int? EffectDurationDays,
    string? DosageGuidance,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record CreateFertilizerRequest(
    string Name,
    FertilizerType Type,
    string? NpkRatio,
    int? EffectDurationDays,
    string? DosageGuidance,
    string? Notes);

public sealed record UpdateFertilizerRequest(
    string Name,
    FertilizerType Type,
    string? NpkRatio,
    int? EffectDurationDays,
    string? DosageGuidance,
    string? Notes);
