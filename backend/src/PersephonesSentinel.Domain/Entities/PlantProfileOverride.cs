using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class PlantProfileOverride
{
    public const int MaxTextLength = 2000;

    private PlantProfileOverride()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public MoisturePreference? MoisturePreferenceOverride { get; private set; }
    public int? CheckIntervalDaysOverride { get; private set; }
    public string? CheckMethodOverride { get; private set; }
    public string? FertilizingGuidanceOverride { get; private set; }
    public GrowthPhase GrowthPhaseOverride { get; private set; }
    public bool AdaptiveIntervalEnabled { get; private set; } = true;
    public string? CustomNotes { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Plant? Plant { get; private set; }

    public static PlantProfileOverride Create(
        Guid plantId,
        MoisturePreference? moisturePreferenceOverride,
        int? checkIntervalDaysOverride,
        string? checkMethodOverride,
        string? fertilizingGuidanceOverride,
        GrowthPhase growthPhaseOverride,
        string? customNotes,
        DateTimeOffset nowUtc,
        bool adaptiveIntervalEnabled = true)
    {
        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        Validate(moisturePreferenceOverride, growthPhaseOverride, checkIntervalDaysOverride);

        return new PlantProfileOverride
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            MoisturePreferenceOverride = moisturePreferenceOverride,
            CheckIntervalDaysOverride = checkIntervalDaysOverride,
            CheckMethodOverride = NormalizeOptional(checkMethodOverride, "Kontrollmethode"),
            FertilizingGuidanceOverride = NormalizeOptional(fertilizingGuidanceOverride, "Düngehinweis"),
            GrowthPhaseOverride = growthPhaseOverride,
            AdaptiveIntervalEnabled = adaptiveIntervalEnabled,
            CustomNotes = NormalizeOptional(customNotes, "Individuelle Profilnotiz"),
            UpdatedAtUtc = nowUtc.ToUniversalTime()
        };
    }

    public void Update(
        MoisturePreference? moisturePreferenceOverride,
        int? checkIntervalDaysOverride,
        string? checkMethodOverride,
        string? fertilizingGuidanceOverride,
        GrowthPhase growthPhaseOverride,
        string? customNotes,
        DateTimeOffset nowUtc,
        bool adaptiveIntervalEnabled = true)
    {
        Validate(moisturePreferenceOverride, growthPhaseOverride, checkIntervalDaysOverride);

        MoisturePreferenceOverride = moisturePreferenceOverride;
        CheckIntervalDaysOverride = checkIntervalDaysOverride;
        CheckMethodOverride = NormalizeOptional(checkMethodOverride, "Kontrollmethode");
        FertilizingGuidanceOverride = NormalizeOptional(fertilizingGuidanceOverride, "Düngehinweis");
        GrowthPhaseOverride = growthPhaseOverride;
        AdaptiveIntervalEnabled = adaptiveIntervalEnabled;
        CustomNotes = NormalizeOptional(customNotes, "Individuelle Profilnotiz");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    private static void Validate(
        MoisturePreference? moisturePreferenceOverride,
        GrowthPhase growthPhaseOverride,
        int? checkIntervalDays)
    {
        if (moisturePreferenceOverride.HasValue && !Enum.IsDefined(moisturePreferenceOverride.Value))
        {
            throw new DomainValidationException("Ungültige Feuchtigkeitspräferenz.");
        }

        if (!Enum.IsDefined(growthPhaseOverride))
        {
            throw new DomainValidationException("Ungültige Wachstumsphase.");
        }

        if (checkIntervalDays.HasValue && (checkIntervalDays.Value < 1 || checkIntervalDays.Value > 90))
        {
            throw new DomainValidationException("Das individuelle Kontrollintervall muss zwischen 1 und 90 Tagen liegen.");
        }
    }

    private static string? NormalizeOptional(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > MaxTextLength)
        {
            throw new DomainValidationException($"{fieldName} darf maximal {MaxTextLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
