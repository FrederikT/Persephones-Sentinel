using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Species;

public sealed class SpeciesProfileService
{
    public const int MaxImportBatchSize = 500;

    private readonly ISpeciesProfileRepository _repository;
    private readonly IClock _clock;

    public SpeciesProfileService(ISpeciesProfileRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task<IReadOnlyList<SpeciesProfileDto>> SearchAsync(
        string? query,
        CancellationToken cancellationToken)
    {
        var profiles = await _repository.SearchAsync(query, cancellationToken);
        return profiles.Select(Map).ToList();
    }

    public async Task<SpeciesProfileDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByIdAsync(id, cancellationToken);
        if (profile is null)
        {
            throw new EntityNotFoundException("Artprofil", id);
        }

        return Map(profile);
    }

    public async Task<ImportSpeciesProfilesResult> ImportAsync(
        ImportSpeciesProfilesRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.Profiles is null || request.Profiles.Count == 0)
        {
            throw new DomainValidationException("Der Import muss mindestens ein Artprofil enthalten.");
        }

        if (request.Profiles.Count > MaxImportBatchSize)
        {
            throw new DomainValidationException(
                $"Es können maximal {MaxImportBatchSize} Artprofile pro Import verarbeitet werden.");
        }

        var nowUtc = _clock.UtcNow;
        var created = 0;
        var updated = 0;

        // Track profiles within this batch case-insensitively to prevent duplicate inserts / UNIQUE violations.
        var batchByBotanicalName = new Dictionary<string, (SpeciesProfile Entity, bool IsNew)>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in request.Profiles)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.BotanicalName))
            {
                throw new DomainValidationException(
                    "Jedes zu importierende Artprofil benötigt einen nicht-leeren botanischen Namen.");
            }

            var normalizedName = item.BotanicalName.Trim();
            var normalizedSource = string.IsNullOrWhiteSpace(item.DataSource)
                ? "external-import"
                : item.DataSource.Trim();

            if (batchByBotanicalName.TryGetValue(normalizedName, out var inBatch))
            {
                inBatch.Entity.UpdateFromImport(
                    item.CommonNameDe,
                    item.MoisturePreference,
                    item.RecommendedCheckIntervalDays,
                    item.RecommendedCheckMethod,
                    item.PreferredSubstrateType,
                    item.FertilizingGuidance,
                    item.SeasonalGrowthNotes,
                    normalizedSource,
                    item.SourceUpdatedAtUtc,
                    item.UncertaintyNotes,
                    nowUtc);
                continue;
            }

            var existing = await _repository.GetByBotanicalNameAsync(normalizedName, cancellationToken);
            if (existing is null)
            {
                var profile = SpeciesProfile.Create(
                    normalizedName,
                    item.CommonNameDe,
                    item.MoisturePreference,
                    item.RecommendedCheckIntervalDays,
                    item.RecommendedCheckMethod,
                    item.PreferredSubstrateType,
                    item.FertilizingGuidance,
                    item.SeasonalGrowthNotes,
                    normalizedSource,
                    item.SourceUpdatedAtUtc,
                    item.UncertaintyNotes,
                    nowUtc);

                await _repository.AddAsync(profile, cancellationToken);
                batchByBotanicalName[normalizedName] = (profile, true);
                created++;
            }
            else
            {
                existing.UpdateFromImport(
                    item.CommonNameDe,
                    item.MoisturePreference,
                    item.RecommendedCheckIntervalDays,
                    item.RecommendedCheckMethod,
                    item.PreferredSubstrateType,
                    item.FertilizingGuidance,
                    item.SeasonalGrowthNotes,
                    normalizedSource,
                    item.SourceUpdatedAtUtc,
                    item.UncertaintyNotes,
                    nowUtc);

                batchByBotanicalName[normalizedName] = (existing, false);
                updated++;
            }
        }

        await _repository.SaveChangesAsync(cancellationToken);

        var resultProfiles = batchByBotanicalName.Values
            .Select(entry => Map(entry.Entity))
            .ToList();

        return new ImportSpeciesProfilesResult(created, updated, resultProfiles);
    }

    public static SpeciesProfileDto Map(SpeciesProfile p) =>
        new(
            p.Id,
            p.BotanicalName,
            p.CommonNameDe,
            p.MoisturePreference,
            p.RecommendedCheckIntervalDays,
            p.RecommendedCheckMethod,
            p.PreferredSubstrateType,
            p.FertilizingGuidance,
            p.SeasonalGrowthNotes,
            p.DataSource,
            p.SourceUpdatedAtUtc,
            p.UncertaintyNotes);
}
