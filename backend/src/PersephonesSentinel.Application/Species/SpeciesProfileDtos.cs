using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Species;

public sealed record SpeciesProfileDto(
    Guid Id,
    string BotanicalName,
    string? CommonNameDe,
    MoisturePreference MoisturePreference,
    int? RecommendedCheckIntervalDays,
    string? RecommendedCheckMethod,
    SubstrateType? PreferredSubstrateType,
    string? FertilizingGuidance,
    string? SeasonalGrowthNotes,
    string DataSource,
    DateTimeOffset? SourceUpdatedAtUtc,
    string? UncertaintyNotes);

public sealed record ImportSpeciesProfileItem(
    string BotanicalName,
    string? CommonNameDe,
    MoisturePreference MoisturePreference,
    int? RecommendedCheckIntervalDays,
    string? RecommendedCheckMethod,
    SubstrateType? PreferredSubstrateType,
    string? FertilizingGuidance,
    string? SeasonalGrowthNotes,
    string? DataSource,
    DateTimeOffset? SourceUpdatedAtUtc,
    string? UncertaintyNotes);

public sealed record ImportSpeciesProfilesRequest(
    IReadOnlyList<ImportSpeciesProfileItem> Profiles);

public sealed record ImportSpeciesProfilesResult(
    int CreatedCount,
    int UpdatedCount,
    IReadOnlyList<SpeciesProfileDto> Profiles);
