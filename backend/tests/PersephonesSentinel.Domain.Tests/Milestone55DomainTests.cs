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

        // Archiving clears moss pole tasks as well (PS-RE-013)
        plant.Archive(BaseUtc);
        var archivedTasks = CareTaskEvaluator.DeriveTasksForPlant(plant, eval, new Dictionary<CareTaskCategory, CareTaskSnooze>(), BaseUtc);
        Assert.Empty(archivedTasks);
    }

    [Fact]
    public void ManualCheck_RejectsMossPoleTargetOnContainer()
    {
        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(null, Guid.NewGuid(), MoistureStatus.Dry, BaseUtc, null, null, BaseUtc, CareTarget.MossPole));
    }
}
