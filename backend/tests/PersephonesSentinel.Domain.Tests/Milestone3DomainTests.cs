using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone3DomainTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 30, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Fertilizer_CreateAndValidate_WorksAndRejectsInvalidDuration_PS_CA_004_PS_CA_005()
    {
        var fert = Fertilizer.Create("Grünpflanzen-Flüssig", FertilizerType.Liquid, "7-3-6", 14, "5 ml auf 1 L", null, FixedNow);
        Assert.Equal("Grünpflanzen-Flüssig", fert.Name);
        Assert.Equal(FertilizerType.Liquid, fert.Type);
        Assert.Equal(14, fert.EffectDurationDays);

        Assert.Throws<DomainValidationException>(() =>
            Fertilizer.Create("Schlecht", FertilizerType.SlowRelease, null, 0, null, null, FixedNow));
        Assert.Throws<DomainValidationException>(() =>
            Fertilizer.Create("Schlecht", (FertilizerType)99, null, 30, null, null, FixedNow));
    }

    [Fact]
    public void RepottingWithPreFertilizedSubstrate_ProducesDeferFertilizingNote_PS_CA_009_PS_RU_009()
    {
        var plant = Plant.Create("Monsti", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-30));
        plant.RecordCareEvent(
            CareEventType.Repotting,
            occurredAtUtc: FixedNow.AddDays(-7),
            nowUtc: FixedNow,
            repottingPreFertilized: true,
            preFertilizedDurationWeeks: 6,
            newSubstrateType: SubstrateType.AroidMix,
            notes: "In frischen vorgedüngten Mix umgetopft");

        Assert.Equal(SubstrateType.AroidMix, plant.SubstrateType);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.NotNull(assessment.LastRepottedAtUtc);
        Assert.Contains("vorgedüngtes Substrat", assessment.FertilizingStatusNote);
        Assert.Contains("6 Wochen", assessment.FertilizingStatusNote);
    }

    [Fact]
    public void CancelCareEvent_ExcludesCancelledWateringFromAssessmentAndBlocksFurtherEdits_PS_CA_013()
    {
        var plant = Plant.Create("Farn", null, "Schwertfarn", "Bad", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-10));
        var watering = plant.RecordWatering(FixedNow.AddHours(-2), 200, "Versehentlich eingetragen", FixedNow);

        var beforeCancel = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.NotNull(beforeCancel.LastWateredAtUtc);
        Assert.Equal(RecommendedActionType.None, beforeCancel.RecommendedAction);

        watering.Cancel("Fehlbedienung", FixedNow);

        var afterCancel = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.Null(afterCancel.LastWateredAtUtc);
        Assert.Equal(RecommendedActionType.CheckMoisture, afterCancel.RecommendedAction);

        Assert.Throws<DomainValidationException>(() =>
            watering.Update(FixedNow.AddHours(-1), 150, null, null, null, null, null, null, null, FixedNow));
    }

    [Fact]
    public void ActiveSlowReleaseFertilizer_ShowsRemainingEffectDuration_PS_CA_005()
    {
        var fert = Fertilizer.Create("Langzeit-Stäbchen", FertilizerType.SlowRelease, "10-5-7", 60, null, null, FixedNow.AddDays(-20));
        var plant = Plant.Create("Ficus", "Ficus benjamina", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-30));

        var ev = plant.RecordCareEvent(CareEventType.Fertilizing, FixedNow.AddDays(-10), FixedNow, fertilizerId: fert.Id, dosageText: null);
        typeof(CareEvent).GetProperty(nameof(CareEvent.Fertilizer))!.SetValue(ev, fert);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.NotNull(assessment.LastFertilizedAtUtc);
        Assert.Contains("50 Tage", assessment.FertilizingStatusNote);
    }
}
