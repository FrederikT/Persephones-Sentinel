using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone55DomainTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MossPoleWateringAndManualCheck_AreCompletelyIsolatedFromPotCycle_QS_17()
    {
        var monstera = Plant.Create(
            "Monstera Moosstab",
            "Monstera deliciosa",
            null,
            "Wohnzimmer",
            SubstrateType.AroidMix,
            null,
            null,
            BaseUtc.AddDays(-20),
            hasMossPole: true,
            mossPoleSubstrateType: SubstrateType.SphagnumMoss,
            mossPoleCheckIntervalDays: 2);

        // Water ONLY the moss pole today; pot has never been watered!
        monstera.RecordWatering(BaseUtc.AddHours(-1), 150, "Moosstab durchfeuchtet", BaseUtc, CareTarget.MossPole);

        var evalAfterMossWater = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(monstera, BaseUtc));

        Assert.Null(evalAfterMossWater.LastWateredAtUtc);
        Assert.Equal(RecommendedActionType.CheckMoisture, evalAfterMossWater.RecommendedAction);
        Assert.NotNull(evalAfterMossWater.MossPole);
        Assert.NotNull(evalAfterMossWater.MossPole!.LastWateredAtUtc);
        Assert.Equal(RecommendedActionType.None, evalAfterMossWater.MossPole.RecommendedAction);

        // Now record a Dry manual check on the moss pole -> WaterMossPole task without marking pot Dry!
        var mossDryCheck = ManualCheck.Create(
            monstera.Id,
            null,
            MoistureStatus.Dry,
            BaseUtc.AddMinutes(-10),
            "Moos oben knusprig trocken",
            null,
            BaseUtc,
            CareTarget.MossPole);

        var evalAfterMossDry = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            monstera,
            BaseUtc,
            LatestMossPoleManualCheck: mossDryCheck));

        Assert.Equal(MoistureStatus.Unknown, evalAfterMossDry.MoistureStatus);
        Assert.Equal(MoistureStatus.Dry, evalAfterMossDry.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, evalAfterMossDry.MossPole.RecommendedAction);

        var tasks = CareTaskEvaluator.DeriveTasksForPlant(
            monstera,
            evalAfterMossDry,
            new Dictionary<CareTaskCategory, CareTaskSnooze>(),
            BaseUtc);

        Assert.Contains(tasks, t => t.Category == CareTaskCategory.CheckMoisture);
        Assert.Contains(tasks, t => t.Category == CareTaskCategory.WaterMossPole && t.Priority == TaskPriority.CareRecommended);
    }

    [Fact]
    public void MossPoleTooWet_SurvivesWatering_AndRequiresActiveMossPole_PS_RU_019()
    {
        var plantWithoutPole = Plant.Create("Ficus", "Ficus elastica", null, "Flur", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-5));
        Assert.Throws<DomainValidationException>(() =>
            plantWithoutPole.RecordWatering(BaseUtc, 100, null, BaseUtc, CareTarget.MossPole));

        var plant = Plant.Create("Philodendron", "Philodendron melanochrysum", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, BaseUtc.AddDays(-10), hasMossPole: true);
        var wetCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.TooWet, BaseUtc.AddHours(-2), "Tropfnass", null, BaseUtc, CareTarget.MossPole);
        plant.RecordWatering(BaseUtc.AddHours(-1), 50, null, BaseUtc, CareTarget.MossPole);

        var eval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestMossPoleManualCheck: wetCheck));
        Assert.Equal(MoistureStatus.TooWet, eval.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.HoldWatering, eval.MossPole.RecommendedAction);

        var tasks = CareTaskEvaluator.DeriveTasksForPlant(plant, eval, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Contains(tasks, t => t.Category == CareTaskCategory.HoldMossPoleWateringWarning && t.Priority == TaskPriority.Critical);

        // Archiving clears moss pole assessment action and tasks (PS-RE-013)
        plant.Archive(BaseUtc);
        var archivedEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestMossPoleManualCheck: wetCheck));
        Assert.NotNull(archivedEval.MossPole);
        Assert.Equal(MoistureStatus.Unknown, archivedEval.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, archivedEval.MossPole.RecommendedAction);

        var archivedTasks = CareTaskEvaluator.DeriveTasksForPlant(plant, archivedEval, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Empty(archivedTasks);
    }

    [Fact]
    public void PotWateringAndChecks_DoNotMutateMossPoleState_AndMossPoleDoesNotOverwriteKnownPotStatus_PS_RU_019()
    {
        var plant = Plant.Create(
            "Monstera",
            "Monstera deliciosa",
            null,
            "Wohnzimmer",
            SubstrateType.AroidMix,
            null,
            null,
            BaseUtc.AddDays(-20),
            hasMossPole: true,
            mossPoleSubstrateType: SubstrateType.SphagnumMoss,
            mossPoleCheckIntervalDays: 3);

        // Pot is watered today and checked Optimal; MossPole was watered 4 days ago (interval expired!)
        plant.RecordWatering(BaseUtc.AddHours(-2), 300, "Topf gegossen", BaseUtc, CareTarget.Pot);
        plant.RecordWatering(BaseUtc.AddDays(-4), 100, "Moosstab vor 4 Tagen", BaseUtc.AddDays(-4), CareTarget.MossPole);

        var potOptimalCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.Optimal, BaseUtc.AddHours(-1), "Topf optimal", null, BaseUtc, CareTarget.Pot);
        var mossSlightlyMoistCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.SlightlyMoist, BaseUtc.AddHours(-1), "Moos leicht feucht", null, BaseUtc, CareTarget.MossPole);

        // 1) MossPole interval expired without newer check -> CheckMossPole task while Pot stays Optimal/None
        var evalExpired = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(plant, BaseUtc, LatestManualCheck: potOptimalCheck));
        Assert.Equal(MoistureStatus.Optimal, evalExpired.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, evalExpired.RecommendedAction);
        Assert.Equal(RecommendedActionType.CheckMoisture, evalExpired.MossPole!.RecommendedAction);
        Assert.Equal(BaseUtc.AddDays(-4), evalExpired.MossPole.LastWateredAtUtc);

        var tasksExpired = CareTaskEvaluator.DeriveTasksForPlant(plant, evalExpired, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Contains(tasksExpired, t => t.Category == CareTaskCategory.CheckMossPole);
        Assert.DoesNotContain(tasksExpired, t => t.Category == CareTaskCategory.CheckMoisture || t.Category == CareTaskCategory.Water);

        // 2) SlightlyMoist on MossPole -> CheckMossPole, while Pot stays Optimal
        var evalSlightly = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant, BaseUtc, LatestManualCheck: potOptimalCheck, LatestMossPoleManualCheck: mossSlightlyMoistCheck));
        Assert.Equal(MoistureStatus.Optimal, evalSlightly.MoistureStatus);
        Assert.Equal(MoistureStatus.SlightlyMoist, evalSlightly.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, evalSlightly.MossPole.RecommendedAction);

        // 3) Optimal on MossPole -> None
        var mossOptimalCheck = ManualCheck.Create(plant.Id, null, MoistureStatus.Optimal, BaseUtc.AddMinutes(-5), "Moos optimal", null, BaseUtc, CareTarget.MossPole);
        var evalOptimal = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant, BaseUtc, LatestManualCheck: potOptimalCheck, LatestMossPoleManualCheck: mossOptimalCheck));
        Assert.Equal(MoistureStatus.Optimal, evalOptimal.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, evalOptimal.MossPole.RecommendedAction);
    }

    [Fact]
    public void AdaptivePotInterval_IgnoresMossPoleChecksAndWaterings_PS_CA_014_PS_RU_019()
    {
        var plant = Plant.Create(
            "Philodendron Verrucosum",
            "Philodendron verrucosum",
            null,
            "Wohnzimmer",
            SubstrateType.AroidMix,
            null,
            null,
            BaseUtc.AddDays(-30),
            hasMossPole: true,
            mossPoleCheckIntervalDays: 2);

        // 4 rapid moss-pole waterings + 4 distinct-day moss-pole Dry checks (must NOT touch pot adaptive interval!)
        plant.RecordWatering(BaseUtc.AddDays(-6), 100, null, BaseUtc.AddDays(-6), CareTarget.MossPole);
        plant.RecordWatering(BaseUtc.AddDays(-4), 100, null, BaseUtc.AddDays(-4), CareTarget.MossPole);
        plant.RecordWatering(BaseUtc.AddDays(-2), 100, null, BaseUtc.AddDays(-2), CareTarget.MossPole);
        plant.RecordWatering(BaseUtc.AddDays(-1), 100, null, BaseUtc.AddDays(-1), CareTarget.MossPole);

        var mossChecks = new[]
        {
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-7), null, null, BaseUtc.AddDays(-7), CareTarget.MossPole),
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-5), null, null, BaseUtc.AddDays(-5), CareTarget.MossPole),
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-3), null, null, BaseUtc.AddDays(-3), CareTarget.MossPole),
            ManualCheck.Create(plant.Id, null, MoistureStatus.Dry, BaseUtc.AddDays(-1), null, null, BaseUtc.AddDays(-1), CareTarget.MossPole)
        };

        var eval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            RecentManualChecks: mossChecks,
            LatestMossPoleManualCheck: mossChecks[^1]));

        Assert.NotNull(eval.AdaptiveInterval);
        Assert.False(eval.AdaptiveInterval!.WasAdjusted);
        Assert.False(eval.AdaptiveInterval.BlockedByGuardrail);
        Assert.Equal(eval.AdaptiveInterval.BaseIntervalDays, eval.AdaptiveInterval.EffectiveIntervalDays);
    }

    [Fact]
    public void SharedContainer_MossPoleValidation_AndCareEventRestrictions()
    {
        var container = PlantContainer.Create("Pflanzkasten", "Wohnzimmer", SubstrateType.AroidMix, null, null, BaseUtc);
        var plant = Plant.Create(
            "Efeutute",
            "Epipremnum aureum",
            null,
            "Wohnzimmer",
            SubstrateType.AroidMix,
            null,
            null,
            BaseUtc,
            containerId: container.Id,
            hasMossPole: true,
            mossPoleCheckIntervalDays: 3);

        var mossWater = plant.RecordWatering(BaseUtc, 80, null, BaseUtc, CareTarget.MossPole);
        Assert.Null(mossWater.ContainerId);

        var potWater = plant.RecordWatering(BaseUtc, 200, null, BaseUtc, CareTarget.Pot);
        Assert.Equal(container.Id, potWater.ContainerId);

        // Non-watering/non-note events on MossPole are rejected (PS-RU-019)
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Fertilizing, BaseUtc, BaseUtc, target: CareTarget.MossPole));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Repotting, BaseUtc, BaseUtc, target: CareTarget.MossPole));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Pruning, BaseUtc, BaseUtc, target: CareTarget.MossPole));

        // MossPoleCheckIntervalDays must be within 1..60
        Assert.Throws<DomainValidationException>(() =>
            Plant.Create("Test", "Test", null, null, SubstrateType.AroidMix, null, null, BaseUtc, hasMossPole: true, mossPoleCheckIntervalDays: 0));
        Assert.Throws<DomainValidationException>(() =>
            Plant.Create("Test", "Test", null, null, SubstrateType.AroidMix, null, null, BaseUtc, hasMossPole: true, mossPoleCheckIntervalDays: 61));
    }

    [Fact]
    public void ManualCheck_RejectsMossPoleTargetOnContainer()
    {
        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(null, Guid.NewGuid(), MoistureStatus.Dry, BaseUtc, null, null, BaseUtc, CareTarget.MossPole));
    }
}
