using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class PlantDomainTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithNicknameOnly_AllowsUnknownSpecies_PS_PL_004()
    {
        var plant = Plant.Create(
            nickname: "Alfons",
            speciesName: null,
            commonName: null,
            locationName: "Wohnzimmer",
            substrateType: SubstrateType.Unknown,
            substrateNotes: null,
            notes: "Noch unbekannte Art",
            nowUtc: FixedNow);

        Assert.Equal("Alfons", plant.GetPrimaryLabel());
        Assert.Null(plant.GetSecondaryLabel());
        Assert.Equal("Wohnzimmer", plant.LocationName);
        Assert.False(plant.IsArchived);
    }

    [Fact]
    public void Create_WithNicknameAndSpecies_SeparatesLabels_PS_PL_002()
    {
        var plant = Plant.Create(
            nickname: "Alfons",
            speciesName: "Monstera deliciosa",
            commonName: "Fensterblatt",
            locationName: "Wohnzimmer",
            substrateType: SubstrateType.AroidMix,
            substrateNotes: null,
            notes: null,
            nowUtc: FixedNow);

        Assert.Equal("Alfons", plant.GetPrimaryLabel());
        Assert.Equal("Fensterblatt (Monstera deliciosa)", plant.GetSecondaryLabel());
    }

    [Fact]
    public void Create_WithoutAnyIdentifier_ThrowsDomainValidationException()
    {
        Assert.Throws<DomainValidationException>(() => Plant.Create(
            nickname: "   ",
            speciesName: null,
            commonName: "",
            locationName: "Küche",
            substrateType: SubstrateType.UniversalPottingMix,
            substrateNotes: null,
            notes: null,
            nowUtc: FixedNow));
    }

    [Fact]
    public void RecordWatering_WithoutAmount_IsValid_PS_CA_002_PS_RU_007()
    {
        var plant = Plant.Create("Berta", "Phalaenopsis", "Orchidee", "Fensterbank", SubstrateType.OrchidBark, null, null, FixedNow);

        var watering = plant.RecordWatering(
            occurredAtUtc: FixedNow,
            waterAmountMl: null,
            notes: "Kurz getaucht",
            nowUtc: FixedNow);

        Assert.Null(watering.WaterAmountMl);
        Assert.Equal(CareEventType.Watering, watering.EventType);
        Assert.Single(plant.CareEvents);
    }

    [Fact]
    public void RecordWatering_WithNonPositiveAmount_ThrowsDomainValidationException()
    {
        var plant = Plant.Create("Berta", null, null, null, SubstrateType.Unknown, null, null, FixedNow);

        Assert.Throws<DomainValidationException>(() =>
            plant.RecordWatering(FixedNow, waterAmountMl: 0, notes: null, nowUtc: FixedNow));
    }

    [Fact]
    public void RecordWatering_InFuture_ThrowsDomainValidationException()
    {
        var plant = Plant.Create("Berta", null, null, null, SubstrateType.Unknown, null, null, FixedNow);

        Assert.Throws<DomainValidationException>(() =>
            plant.RecordWatering(FixedNow.AddHours(2), waterAmountMl: 200, notes: null, nowUtc: FixedNow));
    }

    [Fact]
    public void Evaluate_SensorlessPlant_NeverFabricatesMoistureStatus_PS_SE_010_PS_RU_001()
    {
        var plant = Plant.Create("Orchi", "Phalaenopsis", "Orchidee", "Bad", SubstrateType.OrchidBark, null, null, FixedNow);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);

        Assert.Equal(MoistureStatus.Unknown, assessment.MoistureStatus);
        Assert.Equal(MoistureDataSource.None, assessment.MoistureDataSource);
        Assert.Equal(RecommendedActionType.CheckMoisture, assessment.RecommendedAction);
        Assert.Equal(SensorSuitability.NotRecommended, assessment.SubstrateSensorSuitability);
    }

    [Fact]
    public void Evaluate_RetroactiveWatering_UsesActualOccurredTimestamp_PS_CA_008_PS_RU_015()
    {
        var plant = Plant.Create("Monsti", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, FixedNow.AddDays(-10));
        plant.RecordWatering(FixedNow.AddDays(-1), 250, "Gestern gegossen", FixedNow);
        plant.RecordWatering(FixedNow.AddDays(-5), 200, "Nachtrag", FixedNow);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);

        Assert.Equal(FixedNow.AddDays(-1), assessment.LastWateredAtUtc);
        Assert.Equal(1, assessment.DaysSinceLastWatering);
        Assert.Equal(RecommendedActionType.None, assessment.RecommendedAction);
        Assert.Equal(MoistureStatus.Unknown, assessment.MoistureStatus);
    }

    [Fact]
    public void Evaluate_ArchivedPlant_ProducesNoCareReminder_PS_PL_007_PS_RU_014()
    {
        var plant = Plant.Create("Alte Yucca", "Yucca elephantipes", "Yucca-Palme", "Flur", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-20));
        plant.Archive(FixedNow);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);

        Assert.True(plant.IsArchived);
        Assert.Equal(RecommendedActionType.None, assessment.RecommendedAction);
        Assert.Equal("Archiviert", assessment.DataBasisLabel);
    }

    [Fact]
    public void Evaluate_WithoutProfileAndWatering_ReportsInsufficientData_PS_PF_007()
    {
        var plant = Plant.Create("Unbekannte Pflanze", null, null, "Flur", SubstrateType.Unknown, null, null, FixedNow);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);

        Assert.Equal(MoistureStatus.Unknown, assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, assessment.RecommendedAction);
        Assert.Equal("Daten unzureichend", assessment.DataBasisLabel);
    }

    [Theory]
    [InlineData(2, null, RecommendedActionType.None, "Verlaufsgestützt")]
    [InlineData(3, null, RecommendedActionType.CheckMoisture, "Verlaufsgestützt")]
    [InlineData(8, 9, RecommendedActionType.None, "Verlaufsgestützt")]
    [InlineData(9, 9, RecommendedActionType.CheckMoisture, "Profil- & Verlaufsgestützt")]
    public void Evaluate_CheckIntervalBoundary_SwitchesAtExactThreshold_PS_PF_004(
        int daysSinceWatering,
        int? overrideIntervalDays,
        RecommendedActionType expectedAction,
        string expectedDataBasis)
    {
        var plant = Plant.Create("Testpflanze", null, null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, FixedNow.AddDays(-20));
        if (overrideIntervalDays.HasValue)
        {
            plant.SetProfileOverride(null, overrideIntervalDays, null, null, GrowthPhase.Unknown, null, FixedNow);
        }

        plant.RecordWatering(FixedNow.AddDays(-daysSinceWatering), 150, null, FixedNow);

        var assessment = PlantCareEvaluator.Evaluate(plant, FixedNow);

        Assert.Equal(expectedAction, assessment.RecommendedAction);
        Assert.Equal(expectedDataBasis, assessment.DataBasisLabel);
    }
}
