using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Domain.Services;

public sealed record EffectiveProfileGuidance(
    MoisturePreference MoisturePreference,
    bool IsMoisturePreferenceOverridden,
    int? CheckIntervalDays,
    bool IsCheckIntervalOverridden,
    string? RecommendedCheckMethod,
    string? FertilizingGuidance,
    string? SeasonalGrowthNotes,
    GrowthPhase GrowthPhase,
    string? ProfileDataSource,
    DateTimeOffset? ProfileSourceUpdatedAtUtc,
    string? ProfileUncertaintyNotes);

public sealed record ContainerConflictAssessment(
    bool HasConflict,
    string? ConflictSummary,
    IReadOnlyList<string> ConflictingPreferences);

public sealed record PlantCareAssessment(
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    SensorSuitability SubstrateSensorSuitability,
    EffectiveProfileGuidance EffectiveProfile,
    ContainerConflictAssessment? ContainerConflict);

public static class PlantCareEvaluator
{
    public const int DefaultSensorlessCheckIntervalDays = 3;

    public static EffectiveProfileGuidance ResolveEffectiveProfile(Plant plant)
    {
        var profile = plant.SpeciesProfile;
        var ov = plant.ProfileOverride;

        var moisturePreference = ov?.MoisturePreferenceOverride
            ?? profile?.MoisturePreference
            ?? MoisturePreference.Unknown;

        var checkIntervalDays = ov?.CheckIntervalDaysOverride
            ?? profile?.RecommendedCheckIntervalDays;

        var checkMethod = ov?.CheckMethodOverride
            ?? profile?.RecommendedCheckMethod;

        var growthPhase = ov?.GrowthPhaseOverride ?? GrowthPhase.Unknown;

        var hasCustomFertilizingOverride = ov?.FertilizingGuidanceOverride is not null;
        var rawFertilizing = ov?.FertilizingGuidanceOverride
            ?? profile?.FertilizingGuidance;

        string? fertilizingGuidance = rawFertilizing;
        if (growthPhase == GrowthPhase.Dormant && !hasCustomFertilizingOverride)
        {
            fertilizingGuidance = rawFertilizing is null
                ? "Ruhephase angegeben – Düngung in der Regel pausieren oder stark reduzieren."
                : $"Ruhephase aktiv – Düngung in der Regel pausieren oder stark reduzieren. (Allgemeiner Arthinweis: {rawFertilizing})";
        }
        else if (rawFertilizing is not null && growthPhase == GrowthPhase.Unknown)
        {
            fertilizingGuidance = $"{rawFertilizing} (Hinweis: Aktuelle Wachstumsphase unbekannt – Düngebedarf vorsichtig prüfen.)";
        }

        return new EffectiveProfileGuidance(
            MoisturePreference: moisturePreference,
            IsMoisturePreferenceOverridden: ov?.MoisturePreferenceOverride.HasValue == true,
            CheckIntervalDays: checkIntervalDays,
            IsCheckIntervalOverridden: ov?.CheckIntervalDaysOverride.HasValue == true,
            RecommendedCheckMethod: checkMethod,
            FertilizingGuidance: fertilizingGuidance,
            SeasonalGrowthNotes: profile?.SeasonalGrowthNotes,
            GrowthPhase: growthPhase,
            ProfileDataSource: profile?.DataSource,
            ProfileSourceUpdatedAtUtc: profile?.SourceUpdatedAtUtc,
            ProfileUncertaintyNotes: profile?.UncertaintyNotes);
    }

    public static ContainerConflictAssessment EvaluateContainerConflicts(PlantContainer container)
    {
        var activePlants = container.Plants.Where(p => !p.IsArchived).ToList();
        var preferencesByPlant = activePlants
            .Select(p => new
            {
                Label = p.GetPrimaryLabel(),
                Preference = ResolveEffectiveProfile(p).MoisturePreference
            })
            .Where(x => x.Preference != MoisturePreference.Unknown)
            .ToList();

        var distinctPreferences = preferencesByPlant
            .Select(x => x.Preference)
            .Distinct()
            .ToList();

        if (distinctPreferences.Count <= 1)
        {
            return new ContainerConflictAssessment(false, null, []);
        }

        var preferenceLabels = distinctPreferences
            .Select(FormatMoisturePreferenceDe)
            .ToList();

        var details = string.Join(", ", preferencesByPlant.Select(x =>
            $"{x.Label} ({FormatMoisturePreferenceDe(x.Preference)})"));

        var summary =
            $"Pflegekonflikt im gemeinsamen Gefäß „{container.Name}“: Unterschiedliche Feuchtigkeitsansprüche ({details}). " +
            "Es wird kein gemeinsamer Zielwert errechnet – bitte Substrat und Pflanzen individuell prüfen.";

        return new ContainerConflictAssessment(true, summary, preferenceLabels);
    }

    public static PlantCareAssessment Evaluate(
        Plant plant,
        DateTimeOffset asOfUtc,
        ContainerConflictAssessment? containerConflict = null)
    {
        var utcNow = asOfUtc.ToUniversalTime();
        var effectiveProfile = ResolveEffectiveProfile(plant);
        var effectiveSubstrate = plant.GetEffectiveSubstrateType();

        var lastWatering = plant.CareEvents
            .Where(e => e.EventType == CareEventType.Watering)
            .OrderByDescending(e => e.OccurredAtUtc)
            .FirstOrDefault();

        DateTimeOffset? lastWateredAtUtc = lastWatering?.OccurredAtUtc;
        int? daysSinceLastWatering = lastWateredAtUtc.HasValue
            ? Math.Max(0, (int)Math.Floor((utcNow - lastWateredAtUtc.Value).TotalDays))
            : null;

        var sensorSuitability = GetSubstrateSensorSuitability(effectiveSubstrate);

        // Sensorless plants without a recent manual check never receive fabricated moisture values.
        const MoistureStatus moistureStatus = MoistureStatus.Unknown;
        const MoistureDataSource dataSource = MoistureDataSource.None;

        if (plant.IsArchived)
        {
            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.None,
                DataBasisLabel: "Archiviert",
                RecommendationReason: "Pflanze ist archiviert – es werden keine neuen Pflegeerinnerungen erzeugt.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict);
        }

        if (containerConflict?.HasConflict == true)
        {
            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: "Gefäßkonflikt",
                RecommendationReason: containerConflict.ConflictSummary!,
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict);
        }

        var checkIntervalDays = effectiveProfile.CheckIntervalDays ?? DefaultSensorlessCheckIntervalDays;
        var hasProfileGuidance = effectiveProfile.CheckIntervalDays.HasValue
            || effectiveProfile.MoisturePreference != MoisturePreference.Unknown;

        if (!lastWateredAtUtc.HasValue)
        {
            var methodHint = effectiveProfile.RecommendedCheckMethod is not null
                ? $" Empfohlene Kontrolle: {effectiveProfile.RecommendedCheckMethod}"
                : string.Empty;

            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: hasProfileGuidance ? "Profilgestützt" : "Daten unzureichend",
                RecommendationReason: $"Kein aktueller Feuchtigkeitswert und noch kein Gießereignis vorhanden. Bitte Substrat manuell prüfen.{methodHint}",
                LastWateredAtUtc: null,
                DaysSinceLastWatering: null,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict);
        }

        if (daysSinceLastWatering >= checkIntervalDays)
        {
            var methodHint = effectiveProfile.RecommendedCheckMethod is not null
                ? $" ({effectiveProfile.RecommendedCheckMethod})"
                : string.Empty;

            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: hasProfileGuidance ? "Profil- & Verlaufsgestützt" : "Verlaufsgestützt",
                RecommendationReason: $"Letztes Gießen vor {daysSinceLastWatering} Tagen ohne aktuellen Feuchtigkeitswert. Bitte Substrat vor dem Gießen prüfen{methodHint}.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict);
        }

        return new PlantCareAssessment(
            MoistureStatus: moistureStatus,
            MoistureDataSource: dataSource,
            RecommendedAction: RecommendedActionType.None,
            DataBasisLabel: "Verlaufsgestützt",
            RecommendationReason: "Kürzlich gegossen; kein aktueller Sensorwert vorhanden.",
            LastWateredAtUtc: lastWateredAtUtc,
            DaysSinceLastWatering: daysSinceLastWatering,
            SubstrateSensorSuitability: sensorSuitability,
            EffectiveProfile: effectiveProfile,
            ContainerConflict: containerConflict);
    }

    public static SensorSuitability GetSubstrateSensorSuitability(SubstrateType substrateType) =>
        substrateType switch
        {
            SubstrateType.UniversalPottingMix => SensorSuitability.Suitable,
            SubstrateType.CactusSucculentMix => SensorSuitability.Suitable,
            SubstrateType.AroidMix => SensorSuitability.Limited,
            SubstrateType.SphagnumMoss => SensorSuitability.Limited,
            SubstrateType.MineralSubstrate => SensorSuitability.Limited,
            SubstrateType.OrchidBark => SensorSuitability.NotRecommended,
            SubstrateType.ExpandedClayLeca => SensorSuitability.NotRecommended,
            _ => SensorSuitability.Unknown
        };

    public static string FormatMoisturePreferenceDe(MoisturePreference preference) =>
        preference switch
        {
            MoisturePreference.DryBetweenWaterings => "Zwischen dem Gießen deutlich abtrocknen lassen",
            MoisturePreference.LightlyMoist => "Leicht feucht halten, obere Schicht antrocknen lassen",
            MoisturePreference.ConsistentlyMoist => "Gleichmäßig leicht feucht halten",
            _ => "Unbekannt"
        };
}
