using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Species;

public sealed class SpeciesProfileService
{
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
        ImportSpeciesProfilesRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Profiles is null || request.Profiles.Count == 0)
        {
            throw new DomainValidationException("Der Import muss mindestens ein Artprofil enthalten.");
        }

        var nowUtc = _clock.UtcNow;
        var created = 0;
        var updated = 0;
        var resultProfiles = new List<SpeciesProfileDto>(request.Profiles.Count);

        foreach (var item in request.Profiles)
        {
            var existing = await _repository.GetByBotanicalNameAsync(item.BotanicalName.Trim(), cancellationToken);
            if (existing is null)
            {
                var profile = SpeciesProfile.Create(
                    item.BotanicalName,
                    item.CommonNameDe,
                    item.MoisturePreference,
                    item.RecommendedCheckIntervalDays,
                    item.RecommendedCheckMethod,
                    item.PreferredSubstrateType,
                    item.FertilizingGuidance,
                    item.SeasonalGrowthNotes,
                    item.DataSource ?? "external-import",
                    item.SourceUpdatedAtUtc,
                    item.UncertaintyNotes,
                    nowUtc);

                await _repository.AddAsync(profile, cancellationToken);
                created++;
                resultProfiles.Add(Map(profile));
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
                    item.DataSource,
                    item.SourceUpdatedAtUtc,
                    item.UncertaintyNotes,
                    nowUtc);

                updated++;
                resultProfiles.Add(Map(existing));
            }
        }

        await _repository.SaveChangesAsync(cancellationToken);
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
