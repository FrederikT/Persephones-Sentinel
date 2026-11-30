using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone4DomainTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ManualCheck_EnforcesXorTarget_AndRejectsUnknownOrFutureStatus()
    {
        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(null, null, MoistureStatus.Dry, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), Guid.NewGuid(), MoistureStatus.Dry, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), null, MoistureStatus.Unknown, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), null, MoistureStatus.Dry, BaseUtc.AddMinutes(10), null, null, BaseUtc));
    }

    [Fact]
    public void SensorCalibration_HandlesInvertedCapacitiveScale_WithoutMutatingRawValues()
    {
        var calibration = SensorCalibration.Create(
            Guid.NewGuid(),
            SubstrateType.UniversalPottingMix,
            dryRawValue: 850,
            wetRawValue: 350,
            validFromUtc: BaseUtc.AddDays(-1),
            notes: "Kapazitiv in Blumenerde",
            createdAtUtc: BaseUtc.AddDays(-1));

        Assert.True(calibration.InvertedScale);
        Assert.Equal(MoistureStatus.Dry, calibration.EvaluateQualitativeStatus(830));
        Assert.Equal(MoistureStatus.SlightlyMoist, calibration.EvaluateQualitativeStatus(725));
        Assert.Equal(MoistureStatus.Optimal, calibration.EvaluateQualitativeStatus(600));
        Assert.Equal(MoistureStatus.Moist, calibration.EvaluateQualitativeStatus(450));
        Assert.Equal(MoistureStatus.TooWet, calibration.EvaluateQualitativeStatus(360));
    }

    [Fact]
    public void Evaluate_OrchidInBark_UsesManualCheck_AndWarnsAgainstSensor()
    {
        var orchid = Plant.Create(
            "Orchidee Fenster",
            "Phalaenopsis",
            "Schmetterlingsorchidee",
            "Wohnzimmer",
            SubstrateType.OrchidBark,
            null,
            null,
            BaseUtc.AddDays(-10));

        var check = ManualCheck.Create(
            orchid.Id,
            null,
            MoistureStatus.Dry,
            BaseUtc.AddHours(-2),
            "Wurzeln silbrig-grau, Topf leicht",
            null,
            BaseUtc);

        var assessment = PlantCareEvaluator.Evaluate(
            new PlantEvaluationContext(orchid, BaseUtc, LatestManualCheck: check));

        Assert.Equal(SensorSuitability.NotRecommended, assessment.SubstrateSensorSuitability);
        Assert.Equal(MoistureDataSource.ManualCheck, assessment.MoistureDataSource);
        Assert.Equal(MoistureStatus.Dry, assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, assessment.RecommendedAction);
        Assert.NotNull(assessment.SensorSuitabilityWarning);

        // Once watered after the manual check, the stale dry check is superseded.
        orchid.RecordWatering(BaseUtc.AddMinutes(-30), 150, null, BaseUtc);
        var afterWatering = PlantCareEvaluator.Evaluate(
            new PlantEvaluationContext(orchid, BaseUtc, LatestManualCheck: check));

        Assert.Equal(MoistureDataSource.None, afterWatering.MoistureDataSource);
        Assert.Equal(MoistureStatus.Unknown, afterWatering.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, afterWatering.RecommendedAction);
    }

    [Fact]
    public void Evaluate_CalibratedCurrentSensor_DerivesWaterOrHoldAction()
    {
        var plant = Plant.Create("Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var sensor = Sensor.Create("zigbee2mqtt", "0x00158d000001", "Sensor Wohnzimmer", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-15), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddDays(-5));
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));

        var dryReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-15), BaseUtc.AddMinutes(-14), Measurement.MetricSoilMoisture, 780, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);
        var dryAssessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, dryReading, calibration, null)));

        Assert.Equal(SensorFreshness.Current, dryAssessment.SensorFreshness);
        Assert.Equal(MoistureDataSource.Sensor, dryAssessment.MoistureDataSource);
        Assert.Equal(MoistureStatus.Dry, dryAssessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, dryAssessment.RecommendedAction);
        Assert.True(dryAssessment.IsSensorCalibrated);

        var wetReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-10), BaseUtc.AddMinutes(-9), Measurement.MetricSoilMoisture, 310, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);
        var wetAssessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, wetReading, calibration, null)));

        Assert.Equal(MoistureStatus.TooWet, wetAssessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.HoldWatering, wetAssessment.RecommendedAction);
    }

    [Fact]
    public void Evaluate_UncalibratedRawSensor_StaleSensor_AndOfflineSensor_StayDefensive()
    {
        var plant = Plant.Create("Ficus", "Ficus elastica", null, "Flur", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var sensor = Sensor.Create("http-push", "dev-01", "Flur-Sensor", SensorKind.CapacitiveSoilMoisture, 120, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-10), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddDays(-5));

        // 1) Uncalibrated raw ADC -> Unknown + CheckMoisture (no fabricated %)
        var rawReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-10), BaseUtc.AddMinutes(-9), Measurement.MetricSoilMoisture, 620, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);
        var uncalibrated = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, rawReading, null, null)));

        Assert.Equal(SensorFreshness.Current, uncalibrated.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, uncalibrated.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, uncalibrated.RecommendedAction);

        // 2) Stale reading (> 120 min) -> Stale + CheckMoisture (never Water)
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));
        var staleReading = Measurement.Create(sensor.Id, BaseUtc.AddHours(-6), BaseUtc.AddHours(-6), Measurement.MetricSoilMoisture, 790, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);
        var stale = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, staleReading, calibration, null)));

        Assert.Equal(SensorFreshness.Stale, stale.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, stale.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, stale.RecommendedAction);

        // 3) Offline sensor -> Unreachable + CheckMoisture
        sensor.RecordContact(BaseUtc.AddMinutes(-5), SensorAvailability.Offline, BaseUtc);
        var offline = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, rawReading, calibration, null)));

        Assert.Equal(SensorFreshness.Unreachable, offline.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, offline.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, offline.RecommendedAction);
    }

    [Fact]
    public void Evaluate_SensorReadingBeforeAssignmentStart_IsIgnoredAfterSensorSwap()
    {
        var plant = Plant.Create("Calathea", "Goeppertia", null, "Bad", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var sensor = Sensor.Create("http-push", "swap-01", "Wechsel-Sensor", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-5), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddMinutes(-10));
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));

        // Reading is from BEFORE the sensor was assigned to this plant (belongs to previous plant).
        var oldPlantReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-30), BaseUtc.AddMinutes(-29), Measurement.MetricSoilMoisture, 790, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        var assessment = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, oldPlantReading, calibration, null)));

        Assert.Equal(SensorFreshness.NoData, assessment.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, assessment.RecommendedAction);
    }
}
