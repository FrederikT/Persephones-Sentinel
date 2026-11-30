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
    public void AdaptiveInterval_ExtendsCautiouslyAfterConsecutiveMoistChecks_AndRespectsDisableToggle()
    {
        var plantId = Guid.NewGuid();
        var moistChecks = new[]
        {
            ManualCheck.Create(plantId, null, MoistureStatus.Moist, BaseUtc.AddDays(-1), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Optimal, BaseUtc.AddDays(-4), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Moist, BaseUtc.AddDays(-8), null, null, BaseUtc),
            ManualCheck.Create(plantId, null, MoistureStatus.Optimal, BaseUtc.AddDays(-12), null, null, BaseUtc)
        };

        var extended = CareTaskEvaluator.EvaluateAdaptiveInterval(
            baseIntervalDays: 4,
            isAdaptiveEnabled: true,
            recentManualChecks: moistChecks,
            activeWaterings: []);

        Assert.True(extended.WasAdjusted);
        Assert.False(extended.BlockedByGuardrail);
        Assert.Equal(6, extended.EffectiveIntervalDays); // +2 capped at ceil(4 * 1.5) = 6
        Assert.NotNull(extended.Explanation);

        // Toggle off (PS-RE-006) -> returns exact base interval
        var disabled = CareTaskEvaluator.EvaluateAdaptiveInterval(
            baseIntervalDays: 4,
            isAdaptiveEnabled: false,
            recentManualChecks: moistChecks,
            activeWaterings: []);

        Assert.False(disabled.IsEnabled);
        Assert.False(disabled.WasAdjusted);
        Assert.Equal(4, disabled.EffectiveIntervalDays);
    }

    [Fact]
    public void AdaptiveInterval_BlocksShorteningOnRepeatedEarlyWatering_PS_RU_010()
    {
        var plant = Plant.Create("Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-30));
        // Base interval = 6 days; user waters every 1 day without any Dry manual check!
        plant.RecordWatering(BaseUtc.AddDays(-3), 100, null, BaseUtc);
        plant.RecordWatering(BaseUtc.AddDays(-2), 100, null, BaseUtc);
        plant.RecordWatering(BaseUtc.AddDays(-1), 100, null, BaseUtc);

        var dryChecks = new[]
        {
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-10), null, null, BaseUtc),
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-15), null, null, BaseUtc),
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-20), null, null, BaseUtc)
        };

        var result = CareTaskEvaluator.EvaluateAdaptiveInterval(
            baseIntervalDays: 6,
            isAdaptiveEnabled: true,
            recentManualChecks: dryChecks,
            activeWaterings: plant.CareEvents.ToList());

        Assert.True(result.BlockedByGuardrail);
        Assert.False(result.WasAdjusted);
        Assert.Equal(6, result.EffectiveIntervalDays);
        Assert.Contains("biologischem Schutz", result.Explanation);
    }

    [Fact]
    public void DeriveTasks_FertilizingDoesNotClearDueMoistureCheck_QS_05()
    {
        var plant = Plant.Create("Ficus", "Ficus elastica", null, "Flur", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        plant.RecordWatering(BaseUtc.AddDays(-10), 200, null, BaseUtc);
        // User logs fertilizing today, but NOT watering and NOT a manual moisture check
        plant.RecordCareEvent(CareEventType.Fertilizing, BaseUtc.AddHours(-1), BaseUtc, dosageText: "5 ml");

        var assessment = PlantCareEvaluator.Evaluate(plant, BaseUtc);
        var tasks = CareTaskEvaluator.DeriveTasksForPlant(
            plant,
            assessment,
            new Dictionary<CareTaskCategory, CareTaskSnooze>(),
            BaseUtc);

        Assert.Contains(tasks, t => t.Category == CareTaskCategory.CheckMoisture && t.Priority == TaskPriority.Check);
    }

    [Fact]
    public void DeriveTasks_TooWetWarningPersistsAfterPruning_AndArchivedPlantYieldsZeroTasks()
    {
        var plant = Plant.Create("Calathea", "Goeppertia", null, "Bad", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var tooWetCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.TooWet, BaseUtc.AddHours(-2), "Fingerprobe", null, BaseUtc);
        // Unrelated care event (pruning) must NOT clear TooWet warning (PS-RU-013, PS-NT-007)
        plant.RecordCareEvent(CareEventType.Pruning, BaseUtc.AddHours(-1), BaseUtc, notes: "Trockenes Blatt entfernt");

        var assessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: tooWetCheck));
        var tasks = CareTaskEvaluator.DeriveTasksForPlant(
            plant,
            assessment,
            new Dictionary<CareTaskCategory, CareTaskSnooze>(),
            BaseUtc);

        Assert.Contains(tasks, t => t.Category == CareTaskCategory.HoldWateringWarning && t.Priority == TaskPriority.Critical);

        // Archiving suppresses all tasks (QS-06, PS-RU-014)
        plant.Archive(BaseUtc);
        var archivedAssessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: tooWetCheck));
        var archivedTasks = CareTaskEvaluator.DeriveTasksForPlant(
            plant,
            archivedAssessment,
            new Dictionary<CareTaskCategory, CareTaskSnooze>(),
            BaseUtc);

        Assert.Empty(archivedTasks);
    }

    [Fact]
    public void NotificationPreference_RejectsInvalidWebhookUrlsAndCredentials()
    {
        var pref = NotificationPreference.CreateDefault(BaseUtc);
        Assert.False(pref.CriticalAlertsEnabled); // Opt-in default (PS-NT-003)

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "ftp://example.local/hook", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, "https://user:secret@example.local/hook", 24, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            pref.Update(true, 8, "UTC", false, true, null, 24, BaseUtc));
    }

    [Fact]
    public void CareTaskSnooze_EnforcesTimeWindowBounds()
    {
        Assert.Throws<DomainValidationException>(() =>
            CareTaskSnooze.Create(Guid.NewGuid(), CareTaskCategory.CheckMoisture, BaseUtc.AddMinutes(10), null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            CareTaskSnooze.Create(Guid.NewGuid(), CareTaskCategory.CheckMoisture, BaseUtc.AddDays(45), null, BaseUtc));

        var valid = CareTaskSnooze.Create(Guid.NewGuid(), CareTaskCategory.CheckMoisture, BaseUtc.AddDays(2), "Wochenende", BaseUtc);
        Assert.Equal("Wochenende", valid.Reason);
    }
}
