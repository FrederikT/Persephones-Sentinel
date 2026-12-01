using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Domain.Services;

public sealed record AdaptiveIntervalInfo(
    int BaseIntervalDays,
    int EffectiveIntervalDays,
    bool IsEnabled,
    bool WasAdjusted,
    bool BlockedByGuardrail,
    string? Explanation);

public sealed record DerivedCareTask(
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

/// <summary>
/// Pure domain engine for cautious adaptive check-interval learning (PS-RE-004..006, PS-RU-010, QS-12)
/// and prioritized care-task derivation (PS-NT-001, PS-NT-005..007, PS-RU-011..014, QS-05, QS-06).
/// </summary>
public static class CareTaskEvaluator
{
    public const int MinEvidenceChecks = 3;
    public const int AbsoluteMinCheckIntervalDays = 2;
    public const int AbsoluteMaxCheckIntervalDays = 21;
    public const int MaxStepAdjustmentDays = 2;
    public const int AdaptiveHistoryWindowDays = 90;
    public const int MaxAdaptiveChecksEvaluated = 10;
    public const int DefaultFertilizingCheckIntervalDays = 28;

    public static AdaptiveIntervalInfo EvaluateAdaptiveInterval(
        int baseIntervalDays,
        bool isAdaptiveEnabled,
        IReadOnlyList<ManualCheck> recentManualChecks,
        IReadOnlyList<CareEvent> activeWaterings,
        DateTimeOffset? asOfUtc = null)
    {
        var safeBase = Math.Clamp(baseIntervalDays, 1, 90);

        if (!isAdaptiveEnabled)
        {
            return new AdaptiveIntervalInfo(
                BaseIntervalDays: safeBase,
                EffectiveIntervalDays: safeBase,
                IsEnabled: false,
                WasAdjusted: false,
                BlockedByGuardrail: false,
                Explanation: "Adaptive Kontrollintervalle sind für diese Pflanze deaktiviert; es gilt das feste Basisintervall.");
        }

        DateTimeOffset? cutoffUtc = asOfUtc.HasValue
            ? asOfUtc.Value.ToUniversalTime().AddDays(-AdaptiveHistoryWindowDays)
            : null;

        var scopedChecks = recentManualChecks
            .Where(c => c.Target == CareTarget.Pot && (!cutoffUtc.HasValue || c.ObservedAtUtc >= cutoffUtc.Value))
            .OrderByDescending(c => c.ObservedAtUtc)
            .ThenByDescending(c => c.RecordedAtUtc)
            .Take(MaxAdaptiveChecksEvaluated)
            .ToList();

        var orderedWaterings = activeWaterings
            .Where(w => !w.IsCancelled
                && w.EventType == CareEventType.Watering
                && w.Target == CareTarget.Pot
                && (!cutoffUtc.HasValue || w.OccurredAtUtc >= cutoffUtc.Value))
            .OrderByDescending(w => w.OccurredAtUtc)
            .Take(6)
            .ToList();

        // Guardrail (PS-RU-010, PS-RE-005): Detect repeated early watering without dry checks.
        if (HasRepeatedEarlyWateringPattern(safeBase, orderedWaterings, scopedChecks))
        {
            return new AdaptiveIntervalInfo(
                BaseIntervalDays: safeBase,
                EffectiveIntervalDays: safeBase,
                IsEnabled: true,
                WasAdjusted: false,
                BlockedByGuardrail: true,
                Explanation:
                    $"Wiederholt sehr frühes Gießen erkannt – das Kontrollintervall ({safeBase} Tage) wird aus biologischem Schutz nicht automatisch verkürzt.");
        }

        // Deduplicate checks to at most one per UTC day so repeated checks on the same day cannot game the interval.
        var distinctDayChecks = scopedChecks
            .GroupBy(c => c.ObservedAtUtc.UtcDateTime.Date)
            .Select(g => g.First())
            .Take(5)
            .ToList();

        if (distinctDayChecks.Count < MinEvidenceChecks)
        {
            return new AdaptiveIntervalInfo(
                BaseIntervalDays: safeBase,
                EffectiveIntervalDays: safeBase,
                IsEnabled: true,
                WasAdjusted: false,
                BlockedByGuardrail: false,
                Explanation: null);
        }

        var minAllowed = Math.Max(AbsoluteMinCheckIntervalDays, (int)Math.Floor(safeBase * 0.7));
        var maxAllowed = Math.Min(AbsoluteMaxCheckIntervalDays, (int)Math.Ceiling(safeBase * 1.5));

        var lastThree = distinctDayChecks.Take(MinEvidenceChecks).ToList();
        var allStillMoist = lastThree.All(c =>
            c.MoistureStatus is MoistureStatus.Optimal or MoistureStatus.Moist or MoistureStatus.TooWet);
        var allDry = lastThree.All(c => c.MoistureStatus == MoistureStatus.Dry);

        if (allStillMoist)
        {
            var step = distinctDayChecks.Count >= 4
                && distinctDayChecks.Take(4).All(c =>
                    c.MoistureStatus is MoistureStatus.Optimal or MoistureStatus.Moist or MoistureStatus.TooWet)
                ? MaxStepAdjustmentDays
                : 1;
            var extended = Math.Min(maxAllowed, safeBase + step);
            if (extended > safeBase)
            {
                return new AdaptiveIntervalInfo(
                    BaseIntervalDays: safeBase,
                    EffectiveIntervalDays: extended,
                    IsEnabled: true,
                    WasAdjusted: true,
                    BlockedByGuardrail: false,
                    Explanation:
                        $"Kontrollintervall vorsichtig von {safeBase} auf {extended} Tage verlängert, da die letzten {lastThree.Count} Kontrollen noch ausreichend feucht waren (Schutzgrenze max. {maxAllowed} Tage).");
            }
        }

        if (allDry)
        {
            var shortened = Math.Max(minAllowed, safeBase - 1);
            if (shortened < safeBase)
            {
                return new AdaptiveIntervalInfo(
                    BaseIntervalDays: safeBase,
                    EffectiveIntervalDays: shortened,
                    IsEnabled: true,
                    WasAdjusted: true,
                    BlockedByGuardrail: false,
                    Explanation:
                        $"Kontrollintervall vorsichtig von {safeBase} auf {shortened} Tage verkürzt, da die letzten {lastThree.Count} Kontrollen bereits trocken waren (Schutzgrenze min. {minAllowed} Tage).");
            }
        }

        return new AdaptiveIntervalInfo(
            BaseIntervalDays: safeBase,
            EffectiveIntervalDays: safeBase,
            IsEnabled: true,
            WasAdjusted: false,
            BlockedByGuardrail: false,
            Explanation: null);
    }

    public static IReadOnlyList<DerivedCareTask> DeriveTasksForPlant(
        Plant plant,
        PlantCareAssessment assessment,
        IReadOnlyDictionary<CareTaskCategory, CareTaskSnooze> snoozesByCategory,
        DateTimeOffset asOfUtc)
    {
        // Archived plants NEVER produce new care tasks (QS-06, PS-RU-014).
        if (plant.IsArchived)
        {
            return [];
        }

        var utcNow = asOfUtc.ToUniversalTime();
        var tasks = new List<DerivedCareTask>();
        var label = plant.GetPrimaryLabel();

        void AddTask(
            CareTaskCategory category,
            TaskPriority priority,
            string title,
            string reason,
            string dataBasis,
            string resolvingHint)
        {
            snoozesByCategory.TryGetValue(category, out var snooze);
            var isSnoozed = snooze is not null && snooze.SnoozedUntilUtc > utcNow;
            tasks.Add(new DerivedCareTask(
                PlantId: plant.Id,
                PlantLabel: label,
                LocationName: plant.LocationName,
                Category: category,
                Priority: priority,
                Title: title,
                Reason: reason,
                DataBasisLabel: dataBasis,
                ResolvingActionHint: resolvingHint,
                IsSnoozed: isSnoozed,
                SnoozedUntilUtc: isSnoozed ? snooze!.SnoozedUntilUtc : null,
                SnoozeReason: isSnoozed ? snooze!.Reason : null));
        }

        // 1. Container conflict (Critical, PS-RE-010, QS-07)
        if (assessment.ContainerConflict?.HasConflict == true)
        {
            AddTask(
                CareTaskCategory.ContainerConflict,
                TaskPriority.Critical,
                "Gefäßkonflikt prüfen",
                assessment.ContainerConflict.ConflictSummary!,
                "Gefäßkonflikt",
                "Pflegeansprüche oder Gefäßzuordnung der beteiligten Pflanzen prüfen.");
        }

        // 2. TooWet / HoldWatering warning (Critical, PS-NT-007, PS-RU-013)
        if (assessment.RecommendedAction == RecommendedActionType.HoldWatering
            || assessment.MoistureStatus == MoistureStatus.TooWet)
        {
            var wetBasis = assessment.MoistureDataSource == MoistureDataSource.Sensor
                ? "Sensorgestützt"
                : "Manuelle Kontrolle";
            var wetReason = assessment.RecommendedAction == RecommendedActionType.HoldWatering
                ? assessment.RecommendationReason
                : "Substrat ist laut aktueller Feuchtigkeitsbewertung zu nass – bitte nicht gießen und Staunässe prüfen.";

            AddTask(
                CareTaskCategory.HoldWateringWarning,
                TaskPriority.Critical,
                "Warnung: Substrat zu nass – nicht gießen",
                wetReason,
                wetBasis,
                "Bleibt bestehen, bis eine neue Feuchtigkeitskontrolle oder ein aktueller Sensorwert Entwarnung gibt.");
        }

        // 3. Sensor alert (Check, PS-SE-013, QS-10)
        if (assessment.SensorFreshness is SensorFreshness.Stale or SensorFreshness.Unreachable)
        {
            var isUnreachable = assessment.SensorFreshness == SensorFreshness.Unreachable;
            var sensorLabel = string.IsNullOrWhiteSpace(assessment.SensorDisplayName)
                ? "Zugeordneter Sensor"
                : $"Sensor „{assessment.SensorDisplayName}“";
            var alertTitle = isUnreachable
                ? $"{sensorLabel} nicht erreichbar"
                : $"Sensordaten von {sensorLabel} veraltet";
            var alertReason = isUnreachable
                ? $"{sensorLabel} ist als offline/nicht erreichbar gemeldet und liefert aktuell keine verlässlichen Bodenfeuchtewerte."
                : $"Der letzte Bodenfeuchte-Messwert von {sensorLabel} hat die konfigurierte Veraltensgrenze überschritten.";

            AddTask(
                CareTaskCategory.SensorAlert,
                TaskPriority.Check,
                alertTitle,
                alertReason,
                isUnreachable ? "Sensor nicht erreichbar" : "Sensordaten veraltet",
                "Sensorverbindung/Batterie prüfen oder Sensorzuordnung lösen.");
        }

        // 4. Water recommended (CareRecommended, PS-RE-001, PS-RE-002)
        if (assessment.RecommendedAction == RecommendedActionType.Water)
        {
            AddTask(
                CareTaskCategory.Water,
                TaskPriority.CareRecommended,
                "Gießen empfohlen",
                assessment.RecommendationReason,
                assessment.DataBasisLabel,
                "Erledigt durch ein dokumentiertes Gießereignis oder eine neue Feuchtigkeitskontrolle.");
        }
        // 5. Moisture check due (Check, PS-RE-001, QS-05, PS-RU-012)
        else if (assessment.RecommendedAction == RecommendedActionType.CheckMoisture
            && assessment.ContainerConflict?.HasConflict != true)
        {
            AddTask(
                CareTaskCategory.CheckMoisture,
                TaskPriority.Check,
                "Feuchtigkeit prüfen",
                assessment.RecommendationReason,
                assessment.DataBasisLabel,
                "Erledigt durch eine manuelle Feuchtigkeitskontrolle, ein Gießereignis oder einen gültigen Sensorwert (nicht allein durch Düngen).");
        }

        // 6. Fertilizing check (Info / CareRecommended, PS-RE-007, PS-RE-008)
        if (ShouldSuggestFertilizingCheck(assessment, utcNow, out var fertReason))
        {
            AddTask(
                CareTaskCategory.FertilizeCheck,
                TaskPriority.Info,
                "Düngebedarf prüfen",
                fertReason,
                assessment.EffectiveProfile.ProfileDataSource is not null ? "Profil- & Verlaufsgestützt" : "Verlaufsgestützt",
                "Erledigt durch ein dokumentiertes Düngeereignis oder Umstellung der Wachstumsphase (z. B. Ruhephase).");
        }

        // 7. Moss pole tasks (PS-RE-013, PS-RU-019, QS-17) — strictly independent from pot status/tasks!
        if (plant.HasMossPole && assessment.MossPole is { } mp)
        {
            if (mp.RecommendedAction == RecommendedActionType.HoldWatering || mp.MoistureStatus == MoistureStatus.TooWet)
            {
                AddTask(
                    CareTaskCategory.HoldMossPoleWateringWarning,
                    TaskPriority.Critical,
                    "Warnung: Moosstab zu nass – nicht befeuchten",
                    mp.RecommendationReason,
                    mp.DataBasisLabel,
                    "Bleibt bestehen, bis eine neue Moosstab-Kontrolle Entwarnung gibt.");
            }
            else if (mp.RecommendedAction == RecommendedActionType.Water)
            {
                AddTask(
                    CareTaskCategory.WaterMossPole,
                    TaskPriority.CareRecommended,
                    "Moosstab gießen",
                    mp.RecommendationReason,
                    mp.DataBasisLabel,
                    "Erledigt durch ein Moosstab-Gießereignis oder eine neue Moosstab-Kontrolle.");
            }
            else if (mp.RecommendedAction == RecommendedActionType.CheckMoisture)
            {
                AddTask(
                    CareTaskCategory.CheckMossPole,
                    TaskPriority.Check,
                    "Moosstab prüfen",
                    mp.RecommendationReason,
                    mp.DataBasisLabel,
                    "Erledigt durch eine manuelle Moosstab-Kontrolle oder ein Moosstab-Gießereignis (unabhängig vom Topf).");
            }
        }

        return tasks;
    }

    private static bool ShouldSuggestFertilizingCheck(
        PlantCareAssessment assessment,
        DateTimeOffset utcNow,
        out string reason)
    {
        reason = string.Empty;

        // Do not suggest fertilizing during Dormant phase or if pre-fertilized substrate / active fertilizer effect is noted.
        if (assessment.EffectiveProfile.GrowthPhase == GrowthPhase.Dormant)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(assessment.FertilizingStatusNote))
        {
            return false;
        }

        // Only suggest fertilizing when the plant is explicitly in ActiveGrowth or has explicit fertilizing guidance.
        var hasGuidance = !string.IsNullOrWhiteSpace(assessment.EffectiveProfile.FertilizingGuidance);
        if (assessment.EffectiveProfile.GrowthPhase != GrowthPhase.ActiveGrowth && !hasGuidance)
        {
            return false;
        }

        if (!assessment.LastFertilizedAtUtc.HasValue)
        {
            if (assessment.EffectiveProfile.GrowthPhase == GrowthPhase.ActiveGrowth)
            {
                reason = "Aktive Wachstumsphase und noch keine Düngung dokumentiert – Düngebedarf prüfen (kein gemessener Nährstoffmangel).";
                return true;
            }

            return false;
        }

        var daysSinceFertilized = (int)Math.Floor((utcNow - assessment.LastFertilizedAtUtc.Value).TotalDays);
        if (daysSinceFertilized >= DefaultFertilizingCheckIntervalDays)
        {
            reason = $"Letzte Düngung vor {daysSinceFertilized} Tagen – Düngebedarf anhand von Art und Wachstumsphase prüfen (kein gemessener Nährstoffmangel).";
            return true;
        }

        return false;
    }

    private static bool HasRepeatedEarlyWateringPattern(
        int baseIntervalDays,
        IReadOnlyList<CareEvent> recentWateringsDesc,
        IReadOnlyList<ManualCheck> recentChecks)
    {
        if (recentWateringsDesc.Count < 3)
        {
            return false;
        }

        var earlyThresholdDays = Math.Max(1.0, baseIntervalDays * 0.5);
        var earlyCount = 0;

        for (var i = 0; i < recentWateringsDesc.Count - 1; i++)
        {
            var newer = recentWateringsDesc[i];
            var older = recentWateringsDesc[i + 1];
            var gapDays = (newer.OccurredAtUtc - older.OccurredAtUtc).TotalDays;
            if (gapDays < earlyThresholdDays)
            {
                // Check whether a Dry manual check occurred just before the newer watering.
                var hadDryCheck = recentChecks.Any(c =>
                    c.MoistureStatus == MoistureStatus.Dry
                    && c.ObservedAtUtc >= older.OccurredAtUtc
                    && c.ObservedAtUtc <= newer.OccurredAtUtc);
                if (!hadDryCheck)
                {
                    earlyCount++;
                }
            }
        }

        return earlyCount >= 2;
    }
}
