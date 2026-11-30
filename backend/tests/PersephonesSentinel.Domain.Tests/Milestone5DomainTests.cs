using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone5DomainTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AdaptiveInterval_ExtendsAndShortensWithinGuardrails_DeduplicatesSameDay_AndRespectsDisableToggle()
    {
        var plantId = Guid.NewGuid();
        var moistChecks = new[]
        {
            ManualCheck.Create(plantId, null, MoistureStatus.Moist, BaseUtc.AddDays(-1), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Optimal, BaseUtc.AddDays(-4), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Moist, BaseUtc.AddDays(-8), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Optimal, BaseUtc.AddDays(-12), null, null, BaseUtc)
        };

        var extended = CareTaskEvaluator.EvaluateAdaptiveInterval(4, true, moistChecks, [], BaseUtc);
        Assert.True(extended.WasAdjusted);
        Assert.False(extended.BlockedByGuardrail);
        Assert.Equal(6, extended.EffectiveIntervalDays);

        // Toggle off (PS-RE-006) -> returns exact base interval
        var disabled = CareTaskEvaluator.EvaluateAdaptiveInterval(4, false, moistChecks, [], BaseUtc);
        Assert.False(disabled.IsEnabled);
        Assert.False(disabled.WasAdjusted);
        Assert.Equal(4, disabled.EffectiveIntervalDays);

        // Shortening path on 3 distinct-day Dry checks, respecting min guardrail max(2, floor(base * 0.7))
        var dryChecks = new[]
        {
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddDays(-1), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddDays(-5), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddDays(-9), null, null, BaseUtc)
        };
        var shortened = CareTaskEvaluator.EvaluateAdaptiveInterval(5, true, dryChecks, [], BaseUtc);
        Assert.True(shortened.WasAdjusted);
        Assert.Equal(4, shortened.EffectiveIntervalDays);

        // Min clamp at 2 days
        var clampedMin = CareTaskEvaluator.EvaluateAdaptiveInterval(2, true, dryChecks, [], BaseUtc);
        Assert.False(clampedMin.WasAdjusted);
        Assert.Equal(2, clampedMin.EffectiveIntervalDays);

        // Same-day UTC deduplication: 3 checks on the SAME UTC day must NOT adjust
        var sameDayChecks = new[]
        {
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddHours(-1), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddHours(-2), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Dry, BaseUtc.AddHours(-3), null, null, BaseUtc)
        };
        var sameDay = CareTaskEvaluator.EvaluateAdaptiveInterval(5, true, sameDayChecks, [], BaseUtc);
        Assert.False(sameDay.WasAdjusted);
        Assert.Equal(5, sameDay.EffectiveIntervalDays);
    }

    [Fact]
    public void PlantCareEvaluator_PreservesAdaptiveIntervalAndGuardrailAfterRecentWatering_PS_RU_010()
    {
        var plant = Plant.Create("Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-30));
        plant.SetProfileOverride(MoisturePreference.LightlyMoist, 6, null, null, GrowthPhase.ActiveGrowth, null, BaseUtc.AddDays(-25), adaptiveIntervalEnabled: true);
        // Repeated early watering every 1 day without Dry manual checks
        plant.RecordWatering(BaseUtc.AddDays(-3), 100, null, BaseUtc);
        plant.RecordWatering(BaseUtc.AddDays(-2), 100, null, BaseUtc);
        plant.RecordWatering(BaseUtc.AddDays(-1), 100, null, BaseUtc);

        var assessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc));

        Assert.Equal(RecommendedActionType.None, assessment.RecommendedAction);
        Assert.NotNull(assessment.AdaptiveInterval);
        Assert.True(assessment.AdaptiveInterval!.BlockedByGuardrail);
        Assert.Equal(6, assessment.AdaptiveInterval.EffectiveIntervalDays);
        Assert.Contains("biologischem Schutz", assessment.AdaptiveInterval.Explanation);
    }

    [Fact]
    public void DeriveTasks_TooWetSurvivesWateringAndPruning_AndClearsOnlyOnNewMoistureEvaluation_PS_RU_013()
    {
        var plant = Plant.Create("Calathea", "Goeppertia", null, "Bad", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var tooWetCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.TooWet, BaseUtc.AddHours(-3), "Fingerprobe", null, BaseUtc);
        // Even logging Watering or Pruning after TooWet MUST NOT clear HoldWateringWarning!
        plant.RecordWatering(BaseUtc.AddHours(-1), 150, null, BaseUtc);
        plant.RecordCareEvent(CareEventType.Pruning, BaseUtc.AddMinutes(-30), BaseUtc);

        var afterWatering = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: tooWetCheck));
        var tasksAfterWatering = CareTaskEvaluator.DeriveTasksForPlant(plant, afterWatering, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);

        Assert.Equal(MoistureStatus.TooWet, afterWatering.MoistureStatus);
        Assert.Equal(RecommendedActionType.HoldWatering, afterWatering.RecommendedAction);
        Assert.Contains(tasksAfterWatering, t => t.Category == CareTaskCategory.HoldWateringWarning && t.Priority == TaskPriority.Critical);

        // A NEW manual check reporting Optimal clears HoldWateringWarning
        var recoveryCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.Optimal, BaseUtc.AddMinutes(-5), "Fingerprobe", null, BaseUtc);
        var afterRecovery = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: recoveryCheck));
        var tasksAfterRecovery = CareTaskEvaluator.DeriveTasksForPlant(plant, afterRecovery, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);

        Assert.DoesNotContain(tasksAfterRecovery, t => t.Category == CareTaskCategory.HoldWateringWarning);

        // Archiving suppresses all tasks (QS-06)
        plant.Archive(BaseUtc);
        var archivedTasks = CareTaskEvaluator.DeriveTasksForPlant(plant, afterWatering, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Empty(archivedTasks);
    }

    [Fact]
    public void DeriveTasks_CoversFertilizeCheck_ContainerConflict_SensorAlert_AndPositiveCheckMoistureResolution()
    {
        // 1) FertilizeCheck: ActiveGrowth triggers Info task; Dormant or pre-fertilized repotting suppresses it
        var plant = Plant.Create("Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-40));
        plant.SetProfileOverride(MoisturePreference.LightlyMoist, 5, null, null, GrowthPhase.ActiveGrowth, null, BaseUtc.AddDays(-35));
        plant.RecordWatering(BaseUtc.AddDays(-10), 200, null, BaseUtc);
        // Fertilizing alone does NOT clear CheckMoisture (QS-05)
        plant.RecordCareEvent(CareEventType.Fertilizing, BaseUtc.AddDays(-35), BaseUtc, dosageText: "5 ml");

        var eval = PlantCareEvaluator.Evaluate(plant, BaseUtc);
        var tasks = CareTaskEvaluator.DeriveTasksForPlant(plant, eval, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Contains(tasks, t => t.Category == CareTaskCategory.CheckMoisture);
        Assert.Contains(tasks, t => t.Category == CareTaskCategory.FertilizeCheck && t.Priority == TaskPriority.Info);

        // Positive resolution: Optimal manual check clears CheckMoisture; switching to Dormant clears FertilizeCheck
        var optimalCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.Optimal, BaseUtc.AddMinutes(-10), "Fingerprobe", null, BaseUtc);
        plant.SetProfileOverride(MoisturePreference.LightlyMoist, 5, null, null, GrowthPhase.Dormant, null, BaseUtc);
        var evalResolved = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: optimalCheck));
        var tasksResolved = CareTaskEvaluator.DeriveTasksForPlant(plant, evalResolved, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.DoesNotContain(tasksResolved, t => t.Category == CareTaskCategory.CheckMoisture);
        Assert.DoesNotContain(tasksResolved, t => t.Category == CareTaskCategory.FertilizeCheck);

        // 2) SensorAlert keeps its dedicated sensor diagnostic reason even when a fresh Optimal ManualCheck exists!
        var sensor = Sensor.Create("http-push", "stale-1", "Wohnzimmer-Sensor", SensorKind.CapacitiveSoilMoisture, 60, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddHours(-5), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddDays(-5));
        var staleReading = Measurement.Create(sensor.Id, BaseUtc.AddHours(-5), BaseUtc.AddHours(-5), Measurement.MetricSoilMoisture, 500, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        var evalStaleWithCheck = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            LatestManualCheck: optimalCheck,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, staleReading, null, null)));
        var staleTasks = CareTaskEvaluator.DeriveTasksForPlant(plant, evalStaleWithCheck, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);

        var sensorAlert = Assert.Single(staleTasks, t => t.Category == CareTaskCategory.SensorAlert);
        Assert.Contains("Veraltensgrenze", sensorAlert.Reason);
        Assert.Equal("Sensordaten veraltet", sensorAlert.DataBasisLabel);

        // 3) ContainerConflict emits Critical task and suppresses duplicate CheckMoisture
        var conflict = new ContainerConflictAssessment(true, "Pflegekonflikt im Gefäß", ["Trocken", "Feucht"]);
        var evalConflict = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, ContainerConflict: conflict));
        var conflictTasks = CareTaskEvaluator.DeriveTasksForPlant(plant, evalConflict, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Contains(conflictTasks, t => t.Category == CareTaskCategory.ContainerConflict && t.Priority == TaskPriority.Critical);
        Assert.DoesNotContain(conflictTasks, t => t.Category == CareTaskCategory.CheckMoisture);
    }

    [Fact]
    public void NotificationPreference_RejectsInvalidWebhookUrls_Credentials_AndLoopbackMetadataHosts()
    {
        var pref = NotificationPreference.CreateDefault(BaseUtc);
        Assert.False(pref.CriticalAlertsEnabled);
        Assert.Equal(NotificationPreference.DefaultSingletonId, pref.Id);

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "ftp://example.local/hook", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "https://user:secret@example.local/hook", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "http://127.0.0.1:8080/api/v1/plants", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "http://localhost:8080/hook", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "http://169.254.169.254/latest/meta-data", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, null, 24, BaseUtc));
    }

    [Fact]
    public void CareTaskSnooze_EnforcesTimeWindowBounds_AndExpiredSnoozeIsNotActive()
    {
        Assert.Throws<DomainValidationException>(() =>
            CareTaskSnooze.Create(Guid.NewGuid(), CareTaskCategory.CheckMoisture, BaseUtc.AddMinutes(10), null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            CareTaskSnooze.Create(Guid.NewGuid(), CareTaskCategory.CheckMoisture, BaseUtc.AddDays(45), null, BaseUtc));

        var plant = Plant.Create("Ficus", "Ficus", null, "Flur", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-10));
        var snooze = CareTaskSnooze.Create(plant.Id, CareTaskCategory.CheckMoisture, BaseUtc.AddHours(2), "Kurz", BaseUtc);
        var assessment = PlantCareEvaluator.Evaluate(plant, BaseUtc.AddHours(3));
        var tasks = CareTaskEvaluator.DeriveTasksForPlant(
            plant,
            assessment,
            new Dictionary<CareTaskCategory, CareTaskSnooze> { [CareTaskCategory.CheckMoisture] = snooze },
            BaseUtc.AddHours(3)); // after snooze expiry!

        var checkTask = Assert.Single(tasks, t => t.Category == CareTaskCategory.CheckMoisture);
        Assert.False(checkTask.IsSnoozed);
    }
}
