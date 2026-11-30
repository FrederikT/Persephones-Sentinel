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

    [Fact]
    public void RepottingWithUnknownPreFertilizedDuration_UsesConservativeUncertaintyNoteAndExpiresAtBoundary_PS_RU_009()
    {
        var plant = Plant.Create("Ficus", null, "Birkenfeige", "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-60));
        var repot = plant.RecordCareEvent(
            CareEventType.Repotting,
            occurredAtUtc: FixedNow.AddDays(-27), // 4 weeks = 28 days -> still inside window
            nowUtc: FixedNow,
            repottingPreFertilized: true,
            preFertilizedDurationWeeks: null);

        var insideWindow = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.Contains("geschätzter Schutzbereich", insideWindow.FertilizingStatusNote);

        // At exact expiry (28 days) the note clears
        var atExpiry = PlantCareEvaluator.Evaluate(plant, FixedNow.AddDays(1));
        Assert.Null(atExpiry.FertilizingStatusNote);

        // Cancelling the repotting clears the note immediately (PS-CA-013)
        repot.Cancel("Korrektur", FixedNow);
        var afterCancel = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.Null(afterCancel.FertilizingStatusNote);
    }

    [Fact]
    public void CancelNewestWatering_FallsBackToPreviousActiveWatering_PS_CA_013()
    {
        var plant = Plant.Create("Efeutute", "Epipremnum aureum", null, "Flur", SubstrateType.AroidMix, null, null, FixedNow.AddDays(-20));
        var older = plant.RecordWatering(FixedNow.AddDays(-5), 200, "Älteres Gießen", FixedNow);
        var newer = plant.RecordWatering(FixedNow.AddHours(-2), 150, "Versehentliches Gießen", FixedNow);

        newer.Cancel("Doppelklick", FixedNow);
        newer.Cancel("Doppelklick", FixedNow); // idempotent

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);
        Assert.Equal(older.OccurredAtUtc, assessment.LastWateredAtUtc);
        Assert.Equal(5, assessment.DaysSinceLastWatering);
        Assert.Equal(RecommendedActionType.CheckMoisture, assessment.RecommendedAction);
    }

    [Fact]
    public void RepottingInSharedContainer_DoesNotOverwriteIndividualSubstrateType_PS_PL_010()
    {
        var containerId = Guid.NewGuid();
        var plant = Plant.Create("Topfmitglied", null, null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow, containerId: containerId);
        plant.RecordCareEvent(CareEventType.Repotting, FixedNow, FixedNow, newSubstrateType: SubstrateType.AroidMix);

        Assert.Equal(SubstrateType.UniversalPottingMix, plant.SubstrateType);
    }

    [Fact]
    public void CareEvent_InvalidPreFertilizedDuration_ThrowsDomainValidationException()
    {
        var plant = Plant.Create("Test", null, null, null, SubstrateType.Unknown, null, null, FixedNow);
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Repotting, FixedNow, FixedNow, repottingPreFertilized: true, preFertilizedDurationWeeks: 0));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Repotting, FixedNow, FixedNow, repottingPreFertilized: true, preFertilizedDurationWeeks: 53));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Repotting, FixedNow, FixedNow, repottingPreFertilized: false, preFertilizedDurationWeeks: 4));
    }

    [Fact]
    public void Repotting_RetroactiveAndCancel_KeepPlantSubstrateConsistentThroughAggregate()
    {
        var plant = Plant.Create("Monsti", null, null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-60));
        var recent = plant.RecordCareEvent(CareEventType.Repotting, FixedNow.AddDays(-2), FixedNow, newSubstrateType: SubstrateType.AroidMix);
        Assert.Equal(SubstrateType.AroidMix, plant.SubstrateType);

        // Older retroactive repotting must NOT overwrite newer substrate
        var older = plant.RecordCareEvent(CareEventType.Repotting, FixedNow.AddDays(-30), FixedNow, newSubstrateType: SubstrateType.OrchidBark);
        Assert.Equal(SubstrateType.AroidMix, plant.SubstrateType);

        // Cancelling the newer repotting falls back to the older active repotting's substrate
        plant.CancelCareEvent(recent.Id, "Fehleintrag", FixedNow);
        Assert.Equal(SubstrateType.OrchidBark, plant.SubstrateType);

        // Updating the remaining active repotting updates plant substrate
        plant.UpdateCareEvent(older.Id, FixedNow.AddDays(-25), null, null, null, null, null, SubstrateType.MineralSubstrate, null, null, FixedNow);
        Assert.Equal(SubstrateType.MineralSubstrate, plant.SubstrateType);
    }

    [Fact]
    public void RepottingWithoutSubstrateChange_EditAndIdempotentCancel_PreserveExistingSubstrate()
    {
        var plant = Plant.Create("Orchi", "Phalaenopsis", null, "Fensterbank", SubstrateType.OrchidBark, null, null, FixedNow.AddDays(-20));
        var repot = plant.RecordCareEvent(CareEventType.Repotting, FixedNow.AddDays(-1), FixedNow, newSubstrateType: null, notes: "Nur größerer Topf, gleiches Substrat");
        Assert.Equal(SubstrateType.OrchidBark, plant.SubstrateType);

        // Editing note on repotting with NewSubstrateType == null must preserve OrchidBark
        plant.UpdateCareEvent(repot.Id, FixedNow.AddDays(-1), null, null, null, null, null, null, null, "Korrigierte Notiz", FixedNow);
        Assert.Equal(SubstrateType.OrchidBark, plant.SubstrateType);

        // Cancelling repotting with NewSubstrateType == null (even twice) must preserve OrchidBark
        plant.CancelCareEvent(repot.Id, "Doch nicht umgetopft", FixedNow);
        plant.CancelCareEvent(repot.Id, "Idempotent", FixedNow);
        Assert.Equal(SubstrateType.OrchidBark, plant.SubstrateType);
    }

    [Fact]
    public void CareEvent_MismatchedTypeFieldsAndArchivedPlant_Rejected()
    {
        var plant = Plant.Create("Test", null, null, null, SubstrateType.Unknown, null, null, FixedNow);

        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Fertilizing, FixedNow, FixedNow, waterAmountMl: 100));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Watering, FixedNow, FixedNow, dosageText: "5ml"));
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordCareEvent(CareEventType.Watering, default(DateTimeOffset), FixedNow));

        plant.Archive(FixedNow);
        Assert.Throws<DomainValidationException>(() =>
            plant.RecordWatering(FixedNow, 100, null, FixedNow));
    }
}
