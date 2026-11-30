using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class SpeciesProfile
{
    public const int MaxNameLength = 140;
    public const int MaxTextLength = 2000;
    public const int MaxSourceLength = 120;

    private SpeciesProfile()
    {
    }

    public Guid Id { get; private set; }
    public string BotanicalName { get; private set; } = string.Empty;
    public string? CommonNameDe { get; private set; }
    public MoisturePreference MoisturePreference { get; private set; }
    public int? RecommendedCheckIntervalDays { get; private set; }
    public string? RecommendedCheckMethod { get; private set; }
    public SubstrateType? PreferredSubstrateType { get; private set; }
    public string? FertilizingGuidance { get; private set; }
    public string? SeasonalGrowthNotes { get; private set; }
    public string DataSource { get; private set; } = "local-curated";
    public DateTimeOffset? SourceUpdatedAtUtc { get; private set; }
    public string? UncertaintyNotes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static SpeciesProfile Create(
        string botanicalName,
        string? commonNameDe,
        MoisturePreference moisturePreference,
        int? recommendedCheckIntervalDays,
        string? recommendedCheckMethod,
        SubstrateType? preferredSubstrateType,
        string? fertilizingGuidance,
        string? seasonalGrowthNotes,
        string? dataSource,
        DateTimeOffset? sourceUpdatedAtUtc,
        string? uncertaintyNotes,
        DateTimeOffset nowUtc,
        Guid? explicitId = null)
    {
        if (string.IsNullOrWhiteSpace(botanicalName))
        {
            throw new DomainValidationException("Der botanische Name eines Artprofils darf nicht leer sein.");
        }

        var trimmedBotanical = botanicalName.Trim();
        if (trimmedBotanical.Length > MaxNameLength)
        {
            throw new DomainValidationException($"Der botanische Name darf maximal {MaxNameLength} Zeichen lang sein.");
        }

        ValidateEnumsAndInterval(moisturePreference, preferredSubstrateType, recommendedCheckIntervalDays);

        var utcNow = nowUtc.ToUniversalTime();
        var normalizedSource = NormalizeDataSource(dataSource, fallback: "local-curated");

        return new SpeciesProfile
        {
            Id = explicitId ?? Guid.NewGuid(),
            BotanicalName = trimmedBotanical,
            CommonNameDe = NormalizeOptional(commonNameDe, MaxNameLength, "Deutscher Trivialname"),
            MoisturePreference = moisturePreference,
            RecommendedCheckIntervalDays = recommendedCheckIntervalDays,
            RecommendedCheckMethod = NormalizeOptional(recommendedCheckMethod, MaxTextLength, "Kontrollmethode"),
            PreferredSubstrateType = preferredSubstrateType,
            FertilizingGuidance = NormalizeOptional(fertilizingGuidance, MaxTextLength, "Düngehinweis"),
            SeasonalGrowthNotes = NormalizeOptional(seasonalGrowthNotes, MaxTextLength, "Wachstumsphasen-Hinweis"),
            DataSource = normalizedSource,
            SourceUpdatedAtUtc = sourceUpdatedAtUtc?.ToUniversalTime(),
            UncertaintyNotes = NormalizeOptional(uncertaintyNotes, MaxTextLength, "Unsicherheitshinweis"),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void UpdateFromImport(
        string? commonNameDe,
        MoisturePreference moisturePreference,
        int? recommendedCheckIntervalDays,
        string? recommendedCheckMethod,
        SubstrateType? preferredSubstrateType,
        string? fertilizingGuidance,
        string? seasonalGrowthNotes,
        string? dataSource,
        DateTimeOffset? sourceUpdatedAtUtc,
        string? uncertaintyNotes,
        DateTimeOffset nowUtc)
    {
        ValidateEnumsAndInterval(moisturePreference, preferredSubstrateType, recommendedCheckIntervalDays);

        CommonNameDe = NormalizeOptional(commonNameDe, MaxNameLength, "Deutscher Trivialname");
        MoisturePreference = moisturePreference;
        RecommendedCheckIntervalDays = recommendedCheckIntervalDays;
        RecommendedCheckMethod = NormalizeOptional(recommendedCheckMethod, MaxTextLength, "Kontrollmethode");
        PreferredSubstrateType = preferredSubstrateType;
        FertilizingGuidance = NormalizeOptional(fertilizingGuidance, MaxTextLength, "Düngehinweis");
        SeasonalGrowthNotes = NormalizeOptional(seasonalGrowthNotes, MaxTextLength, "Wachstumsphasen-Hinweis");
        DataSource = NormalizeDataSource(dataSource, fallback: "external-import");
        SourceUpdatedAtUtc = sourceUpdatedAtUtc?.ToUniversalTime();
        UncertaintyNotes = NormalizeOptional(uncertaintyNotes, MaxTextLength, "Unsicherheitshinweis");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    private static void ValidateEnumsAndInterval(
        MoisturePreference moisturePreference,
        SubstrateType? preferredSubstrateType,
        int? recommendedCheckIntervalDays)
    {
        if (!Enum.IsDefined(moisturePreference))
        {
            throw new DomainValidationException("Ungültige Feuchtigkeitspräferenz.");
        }

        if (preferredSubstrateType.HasValue && !Enum.IsDefined(preferredSubstrateType.Value))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        if (recommendedCheckIntervalDays.HasValue && (recommendedCheckIntervalDays.Value < 1 || recommendedCheckIntervalDays.Value > 90))
        {
            throw new DomainValidationException("Das empfohlene Kontrollintervall muss zwischen 1 und 90 Tagen liegen oder unbekannt bleiben.");
        }
    }

    private static string NormalizeDataSource(string? dataSource, string fallback)
    {
        var normalized = string.IsNullOrWhiteSpace(dataSource) ? fallback : dataSource.Trim();
        if (normalized.Length > MaxSourceLength)
        {
            throw new DomainValidationException($"Die Datenherkunft darf maximal {MaxSourceLength} Zeichen lang sein.");
        }

        return normalized;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldName} darf maximal {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
