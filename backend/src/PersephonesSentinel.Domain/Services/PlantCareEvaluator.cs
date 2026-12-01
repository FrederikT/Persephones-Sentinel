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

public sealed record ActiveSensorSnapshot(
    Sensor Sensor,
    SensorAssignment Assignment,
    Measurement? LatestMoistureMeasurement,
    SensorCalibration? ActiveCalibration,
    Measurement? LatestBatteryMeasurement);

public sealed record MossPoleAssessment(
    SubstrateType SubstrateType,
    int CheckIntervalDays,
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    DateTimeOffset? MoistureObservedAtUtc);

public sealed record PlantEvaluationContext(
    Plant Plant,
    DateTimeOffset AsOfUtc,
    ContainerConflictAssessment? ContainerConflict = null,
    ManualCheck? LatestManualCheck = null,
    ActiveSensorSnapshot? ActiveSensor = null,
    IReadOnlyList<ManualCheck>? RecentManualChecks = null,
    ManualCheck? LatestMossPoleManualCheck = null);

public sealed record PlantCareAssessment(
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    DateTimeOffset? LastFertilizedAtUtc,
    DateTimeOffset? LastRepottedAtUtc,
    string? FertilizingStatusNote,
    SensorSuitability SubstrateSensorSuitability,
    EffectiveProfileGuidance EffectiveProfile,
    ContainerConflictAssessment? ContainerConflict,
    SensorFreshness SensorFreshness = SensorFreshness.NoData,
    DateTimeOffset? MoistureObservedAtUtc = null,
    string? SensorDisplayName = null,
    double? LatestMoistureRawValue = null,
    string? LatestMoistureUnit = null,
    bool IsSensorCalibrated = false,
    string? SensorSuitabilityWarning = null,
    AdaptiveIntervalInfo? AdaptiveInterval = null,
    MossPoleAssessment? MossPole = null);

public static class PlantCareEvaluator
{
    public const int DefaultSensorlessCheckIntervalDays = 3;
    public const int DefaultPreFertilizedSubstrateWeeks = 4;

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
        ContainerConflictAssessment? containerConflict = null) =>
        Evaluate(new PlantEvaluationContext(plant, asOfUtc, containerConflict));

    public static PlantCareAssessment Evaluate(PlantEvaluationContext context)
    {
        var plant = context.Plant;
        var utcNow = context.AsOfUtc.ToUniversalTime();
        var containerConflict = context.ContainerConflict;
        var effectiveProfile = ResolveEffectiveProfile(plant);
        var effectiveSubstrate = plant.GetEffectiveSubstrateType();

        var activeEvents = plant.CareEvents.Where(e => !e.IsCancelled).ToList();

        var lastWatering = activeEvents
            .Where(e => e.EventType == CareEventType.Watering && e.Target == CareTarget.Pot)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .FirstOrDefault();

        var mossPoleAssessment = plant.HasMossPole
            ? EvaluateMossPole(plant, activeEvents, context.LatestMossPoleManualCheck, utcNow)
            : null;

        var lastFertilizing = activeEvents
            .Where(e => e.EventType == CareEventType.Fertilizing && e.Target == CareTarget.Pot)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .FirstOrDefault();

        var lastRepotting = activeEvents
            .Where(e => e.EventType == CareEventType.Repotting && e.Target == CareTarget.Pot)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .FirstOrDefault();

        DateTimeOffset? lastWateredAtUtc = lastWatering?.OccurredAtUtc;
        int? daysSinceLastWatering = lastWateredAtUtc.HasValue
            ? Math.Max(0, (int)Math.Floor((utcNow - lastWateredAtUtc.Value).TotalDays))
            : null;

        DateTimeOffset? lastFertilizedAtUtc = lastFertilizing?.OccurredAtUtc;
        DateTimeOffset? lastRepottedAtUtc = lastRepotting?.OccurredAtUtc;
        string? fertilizingStatusNote = EvaluateFertilizingStatusNote(lastRepotting, lastFertilizing, utcNow);

        var sensorSuitability = GetSubstrateSensorSuitability(effectiveSubstrate, context.ActiveSensor?.Sensor.SensorKind);
        var suitabilityWarning = BuildSensorSuitabilityWarning(sensorSuitability, context.ActiveSensor);

        var sensorEval = EvaluateSensorSnapshot(
            context.ActiveSensor,
            effectiveSubstrate,
            sensorSuitability,
            lastWateredAtUtc,
            utcNow);
        var baseCheckIntervalDays = effectiveProfile.CheckIntervalDays ?? DefaultSensorlessCheckIntervalDays;
        var isAdaptiveEnabled = plant.ProfileOverride?.AdaptiveIntervalEnabled ?? true;
        var checksForAdaptive = context.RecentManualChecks
            ?? (context.LatestManualCheck is not null ? [context.LatestManualCheck] : Array.Empty<ManualCheck>());
        var adaptiveInterval = CareTaskEvaluator.EvaluateAdaptiveInterval(
            baseCheckIntervalDays,
            isAdaptiveEnabled,
            checksForAdaptive,
            activeEvents,
            utcNow);
        var checkIntervalDays = adaptiveInterval.EffectiveIntervalDays;

        if (plant.IsArchived)
        {
            return new PlantCareAssessment(
                MoistureStatus: MoistureStatus.Unknown,
                MoistureDataSource: MoistureDataSource.None,
                RecommendedAction: RecommendedActionType.None,
                DataBasisLabel: "Archiviert",
                RecommendationReason: "Pflanze ist archiviert – es werden keine neuen Pflegeerinnerungen erzeugt.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: null,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: null,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        // Determine whether a recent manual check is still valid.
        // Per PS-NT-007 / PS-RU-013, a TooWet warning is NOT cleared by logging a watering event;
        // it stays active until a newer moisture evaluation confirms recovery.
        var manualCheck = context.LatestManualCheck is { Target: CareTarget.Pot } potCheck ? potCheck : null;
        var isManualCheckFresh = manualCheck is not null
            && (utcNow - manualCheck.ObservedAtUtc).TotalDays < checkIntervalDays
            && (!lastWateredAtUtc.HasValue
                || manualCheck.ObservedAtUtc >= lastWateredAtUtc.Value
                || manualCheck.MoistureStatus == MoistureStatus.TooWet);

        // Choose the most recent usable moisture signal (manual check vs. calibrated/valid current sensor).
        var moistureStatus = MoistureStatus.Unknown;
        var dataSource = MoistureDataSource.None;
        DateTimeOffset? moistureObservedAtUtc = null;

        var sensorUsable = sensorEval.UsableStatus.HasValue && sensorEval.ObservedAtUtc.HasValue;
        if (isManualCheckFresh && sensorUsable)
        {
            if (manualCheck!.ObservedAtUtc >= sensorEval.ObservedAtUtc!.Value)
            {
                moistureStatus = manualCheck.MoistureStatus;
                dataSource = MoistureDataSource.ManualCheck;
                moistureObservedAtUtc = manualCheck.ObservedAtUtc;
            }
            else
            {
                moistureStatus = sensorEval.UsableStatus!.Value;
                dataSource = MoistureDataSource.Sensor;
                moistureObservedAtUtc = sensorEval.ObservedAtUtc;
            }
        }
        else if (isManualCheckFresh)
        {
            moistureStatus = manualCheck!.MoistureStatus;
            dataSource = MoistureDataSource.ManualCheck;
            moistureObservedAtUtc = manualCheck.ObservedAtUtc;
        }
        else if (sensorUsable)
        {
            moistureStatus = sensorEval.UsableStatus!.Value;
            dataSource = MoistureDataSource.Sensor;
            moistureObservedAtUtc = sensorEval.ObservedAtUtc;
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
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: fertilizingStatusNote,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: moistureObservedAtUtc,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        if (moistureStatus != MoistureStatus.Unknown)
        {
            var (action, reason) = DeriveActionFromKnownMoisture(
                moistureStatus,
                dataSource,
                effectiveProfile,
                context.ActiveSensor?.Sensor.DisplayName,
                sensorEval.IsCalibrated,
                manualCheck?.CheckMethod);

            var dataBasis = dataSource == MoistureDataSource.Sensor
                ? (sensorEval.IsCalibrated ? "Sensorgestützt (kalibriert)" : "Sensorgestützt")
                : "Manuelle Kontrolle";

            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: action,
                DataBasisLabel: dataBasis,
                RecommendationReason: reason,
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: fertilizingStatusNote,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: moistureObservedAtUtc,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        // Defensive handling when an active sensor is assigned but cannot provide a reliable moisture status.
        if (sensorEval.DiagnosticReason is not null)
        {
            return new PlantCareAssessment(
                MoistureStatus: MoistureStatus.Unknown,
                MoistureDataSource: MoistureDataSource.None,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: sensorEval.DiagnosticBasisLabel ?? "Sensordaten unsicher",
                RecommendationReason: sensorEval.DiagnosticReason,
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: fertilizingStatusNote,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: null,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        var hasProfileGuidance = effectiveProfile.CheckIntervalDays.HasValue
            || effectiveProfile.MoisturePreference != MoisturePreference.Unknown;

        if (!lastWateredAtUtc.HasValue)
        {
            var methodHint = effectiveProfile.RecommendedCheckMethod is not null
                ? $" Empfohlene Kontrolle: {effectiveProfile.RecommendedCheckMethod}"
                : string.Empty;

            return new PlantCareAssessment(
                MoistureStatus: MoistureStatus.Unknown,
                MoistureDataSource: MoistureDataSource.None,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: hasProfileGuidance ? "Profilgestützt" : "Daten unzureichend",
                RecommendationReason: $"Kein aktueller Feuchtigkeitswert und noch kein Gießereignis vorhanden. Bitte Substrat manuell prüfen.{methodHint}",
                LastWateredAtUtc: null,
                DaysSinceLastWatering: null,
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: fertilizingStatusNote,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: null,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        if (daysSinceLastWatering >= checkIntervalDays)
        {
            var methodHint = effectiveProfile.RecommendedCheckMethod is not null
                ? $" ({effectiveProfile.RecommendedCheckMethod})"
                : string.Empty;

            return new PlantCareAssessment(
                MoistureStatus: MoistureStatus.Unknown,
                MoistureDataSource: MoistureDataSource.None,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: hasProfileGuidance ? "Profil- & Verlaufsgestützt" : "Verlaufsgestützt",
                RecommendationReason: $"Letztes Gießen vor {daysSinceLastWatering} Tagen ohne aktuellen Feuchtigkeitswert. Bitte Substrat vor dem Gießen prüfen{methodHint}.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                LastFertilizedAtUtc: lastFertilizedAtUtc,
                LastRepottedAtUtc: lastRepottedAtUtc,
                FertilizingStatusNote: fertilizingStatusNote,
                SubstrateSensorSuitability: sensorSuitability,
                EffectiveProfile: effectiveProfile,
                ContainerConflict: containerConflict,
                SensorFreshness: sensorEval.Freshness,
                MoistureObservedAtUtc: null,
                SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
                LatestMoistureRawValue: sensorEval.RawValue,
                LatestMoistureUnit: sensorEval.Unit,
                IsSensorCalibrated: sensorEval.IsCalibrated,
                SensorSuitabilityWarning: suitabilityWarning,
                AdaptiveInterval: adaptiveInterval,
                MossPole: mossPoleAssessment);
        }

        return new PlantCareAssessment(
            MoistureStatus: MoistureStatus.Unknown,
            MoistureDataSource: MoistureDataSource.None,
            RecommendedAction: RecommendedActionType.None,
            DataBasisLabel: "Verlaufsgestützt",
            RecommendationReason: "Kürzlich gegossen; kein aktueller Sensorwert vorhanden.",
            LastWateredAtUtc: lastWateredAtUtc,
            DaysSinceLastWatering: daysSinceLastWatering,
            LastFertilizedAtUtc: lastFertilizedAtUtc,
            LastRepottedAtUtc: lastRepottedAtUtc,
            FertilizingStatusNote: fertilizingStatusNote,
            SubstrateSensorSuitability: sensorSuitability,
            EffectiveProfile: effectiveProfile,
            ContainerConflict: containerConflict,
            SensorFreshness: sensorEval.Freshness,
            MoistureObservedAtUtc: null,
            SensorDisplayName: context.ActiveSensor?.Sensor.DisplayName,
            LatestMoistureRawValue: sensorEval.RawValue,
            LatestMoistureUnit: sensorEval.Unit,
            IsSensorCalibrated: sensorEval.IsCalibrated,
            SensorSuitabilityWarning: suitabilityWarning,
            AdaptiveInterval: adaptiveInterval,
            MossPole: mossPoleAssessment);
    }

    private static MossPoleAssessment EvaluateMossPole(
        Plant plant,
        IReadOnlyList<CareEvent> activeEvents,
        ManualCheck? latestMossPoleCheck,
        DateTimeOffset utcNow)
    {
        var intervalDays = plant.MossPoleCheckIntervalDays ?? Plant.DefaultMossPoleCheckIntervalDays;
        var lastMossWatering = activeEvents
            .Where(e => e.EventType == CareEventType.Watering && e.Target == CareTarget.MossPole)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .FirstOrDefault();

        DateTimeOffset? lastWateredAtUtc = lastMossWatering?.OccurredAtUtc;
        int? daysSinceLastWatering = lastWateredAtUtc.HasValue
            ? Math.Max(0, (int)Math.Floor((utcNow - lastWateredAtUtc.Value).TotalDays))
            : null;

        if (plant.IsArchived)
        {
            return new MossPoleAssessment(
                plant.MossPoleSubstrateType,
                intervalDays,
                MoistureStatus.Unknown,
                MoistureDataSource.None,
                RecommendedActionType.None,
                "Archiviert",
                "Pflanze ist archiviert – es werden keine neuen Moosstab-Aufgaben erzeugt.",
                lastWateredAtUtc,
                daysSinceLastWatering,
                null);
        }

        var check = latestMossPoleCheck is { Target: CareTarget.MossPole } ? latestMossPoleCheck : null;
        var isCheckFresh = check is not null
            && (utcNow - check.ObservedAtUtc).TotalDays < intervalDays
            && (!lastWateredAtUtc.HasValue
                || check.ObservedAtUtc >= lastWateredAtUtc.Value
                || check.MoistureStatus == MoistureStatus.TooWet);

        if (isCheckFresh)
        {
            var status = check!.MoistureStatus;
            var (action, reason) = status switch
            {
                MoistureStatus.Dry => (
                    RecommendedActionType.Water,
                    "Moosstab laut aktueller manueller Kontrolle trocken – Moosstab gezielt befeuchten/gießen."),
                MoistureStatus.TooWet => (
                    RecommendedActionType.HoldWatering,
                    "Moosstab laut aktueller manueller Kontrolle sehr nass – bitte vorerst nicht weiter befeuchten."),
                MoistureStatus.SlightlyMoist => (
                    RecommendedActionType.CheckMoisture,
                    "Moosstab nur noch leicht feucht – bald erneut prüfen oder nachbefeuchten."),
                _ => (
                    RecommendedActionType.None,
                    "Moosstab laut aktueller manueller Kontrolle ausreichend feucht.")
            };

            return new MossPoleAssessment(
                plant.MossPoleSubstrateType,
                intervalDays,
                status,
                MoistureDataSource.ManualCheck,
                action,
                "Manuelle Kontrolle (Moosstab)",
                reason,
                lastWateredAtUtc,
                daysSinceLastWatering,
                check.ObservedAtUtc);
        }

        if (!lastWateredAtUtc.HasValue)
        {
            return new MossPoleAssessment(
                plant.MossPoleSubstrateType,
                intervalDays,
                MoistureStatus.Unknown,
                MoistureDataSource.None,
                RecommendedActionType.CheckMoisture,
                "Daten unzureichend",
                "Noch kein Moosstab-Gießereignis und keine aktuelle Moosstab-Kontrolle vorhanden. Bitte Moosstab manuell prüfen.",
                null,
                null,
                null);
        }

        if (daysSinceLastWatering >= intervalDays)
        {
            return new MossPoleAssessment(
                plant.MossPoleSubstrateType,
                intervalDays,
                MoistureStatus.Unknown,
                MoistureDataSource.None,
                RecommendedActionType.CheckMoisture,
                "Verlaufsgestützt (Moosstab)",
                $"Moosstab zuletzt vor {daysSinceLastWatering} Tagen gegossen (Kontrollintervall: {intervalDays} Tage). Bitte Moosstab prüfen.",
                lastWateredAtUtc,
                daysSinceLastWatering,
                null);
        }

        return new MossPoleAssessment(
            plant.MossPoleSubstrateType,
            intervalDays,
            MoistureStatus.Unknown,
            MoistureDataSource.None,
            RecommendedActionType.None,
            "Verlaufsgestützt (Moosstab)",
            "Moosstab kürzlich gegossen – aktuell kein akuter Bedarf.",
            lastWateredAtUtc,
            daysSinceLastWatering,
            null);
    }

    private sealed record SensorEvaluationResult(
        SensorFreshness Freshness,
        MoistureStatus? UsableStatus,
        DateTimeOffset? ObservedAtUtc,
        double? RawValue,
        string? Unit,
        bool IsCalibrated,
        string? DiagnosticBasisLabel,
        string? DiagnosticReason);

    private static SensorEvaluationResult EvaluateSensorSnapshot(
        ActiveSensorSnapshot? snapshot,
        SubstrateType effectiveSubstrate,
        SensorSuitability substrateSuitability,
        DateTimeOffset? lastWateredAtUtc,
        DateTimeOffset utcNow)
    {
        if (snapshot is null)
        {
            return new SensorEvaluationResult(SensorFreshness.NoData, null, null, null, null, false, null, null);
        }

        var sensor = snapshot.Sensor;
        var measurement = snapshot.LatestMoistureMeasurement is not null
            && snapshot.LatestMoistureMeasurement.ObservedAtUtc >= snapshot.Assignment.AssignedFromUtc
            ? snapshot.LatestMoistureMeasurement
            : null;

        var calibration = snapshot.ActiveCalibration;
        var hasMatchingCalibration = calibration is not null
            && effectiveSubstrate != SubstrateType.Unknown
            && calibration.SubstrateType == effectiveSubstrate;

        if (!sensor.IsActive || sensor.Availability == SensorAvailability.Offline)
        {
            return new SensorEvaluationResult(
                SensorFreshness.Unreachable,
                null,
                null,
                measurement?.RawValue,
                measurement?.Unit,
                hasMatchingCalibration,
                "Sensor nicht erreichbar",
                $"Sensor „{sensor.DisplayName}“ ist als nicht erreichbar/offline gemeldet. Keine automatische Gießempfehlung – bitte Substrat manuell prüfen.");
        }

        if (measurement is null)
        {
            return new SensorEvaluationResult(
                SensorFreshness.NoData,
                null,
                null,
                null,
                null,
                hasMatchingCalibration,
                "Keine Sensordaten",
                $"Für den zugeordneten Sensor „{sensor.DisplayName}“ liegen seit der Zuordnung noch keine Bodenfeuchte-Messwerte vor. Bitte Substrat manuell prüfen.");
        }

        var ageMinutes = (utcNow - measurement.ObservedAtUtc).TotalMinutes;
        if (ageMinutes > sensor.StaleAfterMinutes)
        {
            var ageHours = Math.Round(ageMinutes / 60.0, 1);
            return new SensorEvaluationResult(
                SensorFreshness.Stale,
                null,
                null,
                measurement.RawValue,
                measurement.Unit,
                hasMatchingCalibration,
                "Sensordaten veraltet",
                $"Letzter Messwert von Sensor „{sensor.DisplayName}“ ist veraltet (ca. {ageHours:0.#} Std. alt, Grenze: {sensor.StaleAfterMinutes} Min.). Bitte Substrat manuell prüfen.");
        }

        if (measurement.Quality != MeasurementQuality.Valid)
        {
            return new SensorEvaluationResult(
                SensorFreshness.Current,
                null,
                null,
                measurement.RawValue,
                measurement.Unit,
                hasMatchingCalibration,
                "Sensorwert unplausibel",
                $"Aktueller Messwert von Sensor „{sensor.DisplayName}“ ist als {measurement.Quality} markiert und wird nicht für eine Gießempfehlung verwendet. Bitte manuell prüfen.");
        }

        if (substrateSuitability == SensorSuitability.NotRecommended)
        {
            return new SensorEvaluationResult(
                SensorFreshness.Current,
                null,
                null,
                measurement.RawValue,
                measurement.Unit,
                false,
                "Substrat ungeeignet für Sensor",
                $"Rohwert von Sensor „{sensor.DisplayName}“ liegt vor, aber Substrat/Sensortyp sind für Bodenfeuchtemessung nicht empfohlen. Bitte Substrat manuell prüfen.");
        }

        var wateredAfterMeasurement = lastWateredAtUtc.HasValue && measurement.ObservedAtUtc < lastWateredAtUtc.Value;

        if (measurement.ValueKind == MeasurementValueKind.Raw)
        {
            if (hasMatchingCalibration)
            {
                var status = calibration!.EvaluateQualitativeStatus(measurement.RawValue);
                // Per PS-NT-007 / PS-RU-013: watering after TooWet must NOT clear the TooWet warning.
                if (wateredAfterMeasurement && status != MoistureStatus.TooWet)
                {
                    return new SensorEvaluationResult(
                        SensorFreshness.Current,
                        null,
                        null,
                        measurement.RawValue,
                        measurement.Unit,
                        true,
                        null,
                        null);
                }

                return new SensorEvaluationResult(
                    SensorFreshness.Current,
                    status,
                    measurement.ObservedAtUtc,
                    measurement.RawValue,
                    measurement.Unit,
                    true,
                    null,
                    null);
            }

            if (wateredAfterMeasurement)
            {
                return new SensorEvaluationResult(
                    SensorFreshness.Current,
                    null,
                    null,
                    measurement.RawValue,
                    measurement.Unit,
                    false,
                    null,
                    null);
            }

            if (calibration is not null && calibration.SubstrateType != effectiveSubstrate)
            {
                return new SensorEvaluationResult(
                    SensorFreshness.Current,
                    null,
                    null,
                    measurement.RawValue,
                    measurement.Unit,
                    false,
                    "Kalibrierung passt nicht zum Substrat",
                    $"Die aktive Kalibrierung von Sensor „{sensor.DisplayName}“ gilt für ein anderes Substrat ({calibration.SubstrateType}) als das aktuelle Substrat ({effectiveSubstrate}). Bitte neu kalibrieren oder manuell prüfen.");
            }

            return new SensorEvaluationResult(
                SensorFreshness.Current,
                null,
                null,
                measurement.RawValue,
                measurement.Unit,
                false,
                "Sensor unkalibriert",
                $"Sensor „{sensor.DisplayName}“ liefert aktuelle Rohwerte ({measurement.RawValue:0.##} {measurement.Unit}), ist aber für dieses Substrat noch nicht kalibriert. Bitte kalibrieren oder manuell prüfen.");
        }

        if (measurement.ValueKind == MeasurementValueKind.Calibrated
            && string.Equals(measurement.Unit, "%", StringComparison.OrdinalIgnoreCase)
            && measurement.RawValue is >= 0 and <= 100)
        {
            var status = measurement.RawValue switch
            {
                < 15 => MoistureStatus.Dry,
                < 35 => MoistureStatus.SlightlyMoist,
                < 70 => MoistureStatus.Optimal,
                < 90 => MoistureStatus.Moist,
                _ => MoistureStatus.TooWet
            };

            if (wateredAfterMeasurement && status != MoistureStatus.TooWet)
            {
                return new SensorEvaluationResult(
                    SensorFreshness.Current,
                    null,
                    null,
                    measurement.RawValue,
                    measurement.Unit,
                    false,
                    null,
                    null);
            }

            return new SensorEvaluationResult(
                SensorFreshness.Current,
                status,
                measurement.ObservedAtUtc,
                measurement.RawValue,
                measurement.Unit,
                false,
                null,
                null);
        }

        if (wateredAfterMeasurement)
        {
            return new SensorEvaluationResult(
                SensorFreshness.Current,
                null,
                null,
                measurement.RawValue,
                measurement.Unit,
                false,
                null,
                null);
        }

        return new SensorEvaluationResult(
            SensorFreshness.Current,
            null,
            null,
            measurement.RawValue,
            measurement.Unit,
            false,
            "Sensorwert nicht interpretierbar",
            $"Sensor „{sensor.DisplayName}“ liefert Werte vom Typ {measurement.ValueKind} ({measurement.RawValue:0.##} {measurement.Unit}), die ohne passende Kalibrierung nicht sicher interpretiert werden können. Bitte manuell prüfen.");
    }

    private static (RecommendedActionType Action, string Reason) DeriveActionFromKnownMoisture(
        MoistureStatus status,
        MoistureDataSource source,
        EffectiveProfileGuidance profile,
        string? sensorName,
        bool isSensorCalibrated,
        string? manualMethod)
    {
        var sourceText = source == MoistureDataSource.Sensor
            ? (isSensorCalibrated
                ? $"kalibriertem Sensor „{sensorName}“"
                : $"Sensor „{sensorName}“ (geräteseitig skaliert)")
            : (string.IsNullOrWhiteSpace(manualMethod)
                ? "aktueller manueller Kontrolle"
                : $"aktueller manueller Kontrolle ({manualMethod})");

        return status switch
        {
            MoistureStatus.Dry => (
                RecommendedActionType.Water,
                $"Substrat laut {sourceText} trocken – Gießen empfohlen."),
            MoistureStatus.TooWet => (
                RecommendedActionType.HoldWatering,
                $"Substrat laut {sourceText} sehr nass – bitte nicht gießen und Staunässe prüfen."),
            MoistureStatus.SlightlyMoist when profile.MoisturePreference == MoisturePreference.ConsistentlyMoist => (
                RecommendedActionType.CheckMoisture,
                $"Substrat laut {sourceText} nur noch leicht feucht; diese Pflanze bevorzugt gleichmäßige Feuchte – bitte zeitnah prüfen."),
            MoistureStatus.SlightlyMoist => (
                RecommendedActionType.None,
                $"Substrat laut {sourceText} leicht feucht – aktuell kein sofortiger Gießbedarf."),
            MoistureStatus.Optimal => (
                RecommendedActionType.None,
                $"Substrat laut {sourceText} im optimalen Feuchtigkeitsbereich."),
            MoistureStatus.Moist => (
                RecommendedActionType.None,
                $"Substrat laut {sourceText} noch ausreichend feucht – kein Gießen nötig."),
            _ => (
                RecommendedActionType.CheckMoisture,
                "Feuchtigkeitszustand unklar – bitte Substrat manuell prüfen.")
        };
    }

    private static string? BuildSensorSuitabilityWarning(
        SensorSuitability suitability,
        ActiveSensorSnapshot? activeSensor)
    {
        if (suitability == SensorSuitability.NotRecommended)
        {
            return activeSensor is not null
                ? "Warnung: Dieses grobe Substrat (z. B. Orchideenrinde/Blähton) ist für Bodenfeuchtesensoren nicht geeignet. Sensorwerte werden daher defensiv ignoriert – bitte manuell prüfen."
                : "Hinweis: Grobe Substrate (z. B. Orchideenrinde/Blähton) eignen sich schlecht für Bodenfeuchtesensoren. Empfohlen ist die manuelle Kontrolle.";
        }

        if (suitability == SensorSuitability.Limited && activeSensor is not null)
        {
            return "Hinweis: Eingeschränkte Sensoreignung für dieses strukturreiche Substrat – Kalibrierung und gelegentliche manuelle Gegenkontrolle empfohlen.";
        }

        return null;
    }

    private static string? EvaluateFertilizingStatusNote(
        CareEvent? lastRepotting,
        CareEvent? lastFertilizing,
        DateTimeOffset utcNow)
    {
        if (lastRepotting is { RepottingPreFertilized: true })
        {
            var durationWeeks = lastRepotting.PreFertilizedDurationWeeks ?? DefaultPreFertilizedSubstrateWeeks;
            var daysSinceRepotting = Math.Max(0, (int)Math.Floor((utcNow - lastRepotting.OccurredAtUtc).TotalDays));
            if (daysSinceRepotting < durationWeeks * 7)
            {
                var durationLabel = lastRepotting.PreFertilizedDurationWeeks.HasValue
                    ? $"{durationWeeks} Wochen"
                    : $"ca. {durationWeeks} Wochen (geschätzter Schutzbereich, genaue Substratdauer unbekannt)";
                return $"Kürzlich in vorgedüngtes Substrat umgetopft ({durationLabel}): Düngung vorerst pausieren bzw. vorsichtig prüfen.";
            }
        }

        if (lastFertilizing is { FertilizerId: not null, Fertilizer.EffectDurationDays: int effectDays })
        {
            var daysSinceFertilizing = Math.Max(0, (int)Math.Floor((utcNow - lastFertilizing.OccurredAtUtc).TotalDays));
            if (daysSinceFertilizing < effectDays)
            {
                var remainingDays = effectDays - daysSinceFertilizing;
                return $"Aktive Düngerwirkung ({lastFertilizing.Fertilizer.Name}): noch ca. {remainingDays} Tage Wirkungsdauer verbleibend.";
            }
        }

        return null;
    }

    public static SensorSuitability GetSubstrateSensorSuitability(SubstrateType substrateType) =>
        GetSubstrateSensorSuitability(substrateType, null);

    public static SensorSuitability GetSubstrateSensorSuitability(
        SubstrateType substrateType,
        SensorKind? sensorKind)
    {
        var baseSuitability = substrateType switch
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

        if (sensorKind == SensorKind.ResistiveSoilMoisture)
        {
            return baseSuitability switch
            {
                SensorSuitability.Suitable => SensorSuitability.Limited,
                SensorSuitability.Limited => SensorSuitability.NotRecommended,
                _ => baseSuitability
            };
        }

        return baseSuitability;
    }

    public static string FormatMoisturePreferenceDe(MoisturePreference preference) =>
        preference switch
        {
            MoisturePreference.DryBetweenWaterings => "Zwischen dem Gießen deutlich abtrocknen lassen",
            MoisturePreference.LightlyMoist => "Leicht feucht halten, obere Schicht antrocknen lassen",
            MoisturePreference.ConsistentlyMoist => "Gleichmäßig leicht feucht halten",
            _ => "Unbekannt"
        };
}
