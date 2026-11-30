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
    public void ManualCheck_EnforcesXorTarget_AndRejectsUnknownOrInvalidTimestamps()
    {
        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(null, null, MoistureStatus.Dry, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), Guid.NewGuid(), MoistureStatus.Dry, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), null, MoistureStatus.Unknown, BaseUtc, null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), null, MoistureStatus.Dry, BaseUtc.AddMinutes(10), null, null, BaseUtc));

        Assert.Throws<DomainValidationException>(() =>
            ManualCheck.Create(Guid.NewGuid(), null, MoistureStatus.Dry, default(DateTimeOffset), null, null, BaseUtc));
    }

    [Fact]
    public void SensorCalibration_HandlesInvertedAndNormalScales_AndRejectsIdenticalBounds()
    {
        var inverted = SensorCalibration.Create(
            Guid.NewGuid(),
            SubstrateType.UniversalPottingMix,
            dryRawValue: 850,
            wetRawValue: 350,
            validFromUtc: BaseUtc.AddDays(-1),
            notes: "Kapazitiv in Blumenerde",
            createdAtUtc: BaseUtc.AddDays(-1));

        Assert.True(inverted.InvertedScale);
        Assert.Equal(MoistureStatus.Dry, inverted.EvaluateQualitativeStatus(830));
        Assert.Equal(MoistureStatus.SlightlyMoist, inverted.EvaluateQualitativeStatus(725));
        Assert.Equal(MoistureStatus.Optimal, inverted.EvaluateQualitativeStatus(600));
        Assert.Equal(MoistureStatus.Moist, inverted.EvaluateQualitativeStatus(450));
        Assert.Equal(MoistureStatus.TooWet, inverted.EvaluateQualitativeStatus(360));

        var normal = SensorCalibration.Create(
            Guid.NewGuid(),
            SubstrateType.UniversalPottingMix,
            dryRawValue: 100,
            wetRawValue: 600,
            validFromUtc: BaseUtc.AddDays(-1),
            notes: null,
            createdAtUtc: BaseUtc.AddDays(-1));

        Assert.False(normal.InvertedScale);
        Assert.Equal(MoistureStatus.Dry, normal.EvaluateQualitativeStatus(120));
        Assert.Equal(MoistureStatus.TooWet, normal.EvaluateQualitativeStatus(590));

        Assert.Throws<DomainValidationException>(() =>
            SensorCalibration.Create(Guid.NewGuid(), SubstrateType.UniversalPottingMix, 500, 500, BaseUtc, null, BaseUtc));
    }

    [Fact]
    public void Evaluate_OrchidInBarkWithAttachedCalibratedSensor_DefensivelyIgnoresSensor_AndAcceptsManualCheck()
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

        var sensor = Sensor.Create("zigbee2mqtt", "0x00158d000099", "Bark-Sensor", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-10), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, orchid.Id, null, BaseUtc.AddDays(-5));
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.OrchidBark, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));
        var dryReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-10), BaseUtc.AddMinutes(-9), Measurement.MetricSoilMoisture, 790, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        // Even with a fresh, calibrated, valid sensor reading "Dry", OrchidBark MUST suppress sensor watering (PS-SE-012, PS-RU-005).
        var sensorOnly = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            orchid,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, dryReading, calibration, null)));

        Assert.Equal(SensorSuitability.NotRecommended, sensorOnly.SubstrateSensorSuitability);
        Assert.Equal(SensorFreshness.Current, sensorOnly.SensorFreshness);
        Assert.Equal(MoistureStatus.Unknown, sensorOnly.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, sensorOnly.RecommendedAction);
        Assert.NotNull(sensorOnly.SensorSuitabilityWarning);

        // A manual check on the same orchid IS accepted and retains the suitability warning (QS-01).
        var check = ManualCheck.Create(
            orchid.Id,
            null,
            MoistureStatus.Dry,
            BaseUtc.AddHours(-2),
            "Wurzeln silbrig-grau, Topf leicht",
            null,
            BaseUtc);

        var withManualCheck = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            orchid,
            BaseUtc,
            LatestManualCheck: check,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, dryReading, calibration, null)));

        Assert.Equal(MoistureDataSource.ManualCheck, withManualCheck.MoistureDataSource);
        Assert.Equal(MoistureStatus.Dry, withManualCheck.MoistureStatus);
        Assert.Equal(RecommendedActionType.Water, withManualCheck.RecommendedAction);
        Assert.NotNull(withManualCheck.SensorSuitabilityWarning);

        // Once watered after the manual check, the stale dry check is superseded.
        orchid.RecordWatering(BaseUtc.AddMinutes(-30), 150, null, BaseUtc);
        var afterWatering = PlantCareEvaluator.Evaluate(
            new PlantEvaluationContext(orchid, BaseUtc, LatestManualCheck: check));

        Assert.Equal(MoistureDataSource.None, afterWatering.MoistureDataSource);
        Assert.Equal(MoistureStatus.Unknown, afterWatering.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, afterWatering.RecommendedAction);
    }

    [Fact]
    public void Evaluate_LimitedSubstrateAroidMix_WorksWithCapacitiveCalibration_AndWarnsOnResistiveSensor()
    {
        var aroid = Plant.Create("Monstera Aroid", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, BaseUtc.AddDays(-10));
        var capSensor = Sensor.Create("http-push", "cap-aroid", "Kapazitiv", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-2));
        capSensor.RecordContact(BaseUtc.AddMinutes(-5), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(capSensor.Id, aroid.Id, null, BaseUtc.AddDays(-2));
        var calibration = SensorCalibration.Create(capSensor.Id, SubstrateType.AroidMix, 800, 300, BaseUtc.AddDays(-2), null, BaseUtc.AddDays(-2));
        var reading = Measurement.Create(capSensor.Id, BaseUtc.AddMinutes(-5), BaseUtc.AddMinutes(-4), Measurement.MetricSoilMoisture, 550, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        var capEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            aroid,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(capSensor, assignment, reading, calibration, null)));

        Assert.Equal(SensorSuitability.Limited, capEval.SubstrateSensorSuitability);
        Assert.Equal(MoistureStatus.Optimal, capEval.MoistureStatus);
        Assert.NotNull(capEval.SensorSuitabilityWarning);

        // Resistive sensor in AroidMix is downgraded to NotRecommended (PS-SE-012)
        var resSensor = Sensor.Create("http-push", "res-aroid", "Resistiv", SensorKind.ResistiveSoilMoisture, 180, BaseUtc.AddDays(-2));
        resSensor.RecordContact(BaseUtc.AddMinutes(-5), SensorAvailability.Online, BaseUtc);
        var resAssignment = SensorAssignment.Create(resSensor.Id, aroid.Id, null, BaseUtc.AddDays(-2));
        var resEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            aroid,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(resSensor, resAssignment, reading, calibration, null)));

        Assert.Equal(SensorSuitability.NotRecommended, resEval.SubstrateSensorSuitability);
        Assert.Equal(MoistureStatus.Unknown, resEval.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, resEval.RecommendedAction);
    }

    [Fact]
    public void Evaluate_CalibrationSubstrateMismatch_AndMixedValueKind_AreHandledSafely()
    {
        var plant = Plant.Create("Kaktus", "Echinocactus", null, "Südfenster", SubstrateType.CactusSucculentMix, null, null, BaseUtc.AddDays(-20));
        var sensor = Sensor.Create("http-push", "cal-mismatch", "Sensor", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-10), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddDays(-5));

        // Calibration is for UniversalPottingMix, NOT CactusSucculentMix!
        var wrongSubCal = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));
        var rawReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-10), BaseUtc.AddMinutes(-9), Measurement.MetricSoilMoisture, 780, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        var mismatchEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, rawReading, wrongSubCal, null)));

        Assert.Equal(MoistureStatus.Unknown, mismatchEval.MoistureStatus);
        Assert.Equal(RecommendedActionType.CheckMoisture, mismatchEval.RecommendedAction);
        Assert.False(mismatchEval.IsSensorCalibrated);

        // Device-calibrated "%" reading bypasses Raw ADC calibration and uses conservative % bands
        var calibratedPctReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-5), BaseUtc.AddMinutes(-4), Measurement.MetricSoilMoisture, 45, "%", MeasurementValueKind.Calibrated, MeasurementQuality.Valid);
        var pctEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, calibratedPctReading, wrongSubCal, null)));

        Assert.Equal(MoistureDataSource.Sensor, pctEval.MoistureDataSource);
        Assert.Equal(MoistureStatus.Optimal, pctEval.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, pctEval.RecommendedAction);
    }

    [Fact]
    public void Evaluate_WateringAfterDrySensorReading_SupersedesWaterRecommendation()
    {
        var plant = Plant.Create("Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        var sensor = Sensor.Create("zigbee2mqtt", "0x00158d000001", "Sensor Wohnzimmer", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-20), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, plant.Id, null, BaseUtc.AddDays(-5));
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));
        var dryReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-20), BaseUtc.AddMinutes(-19), Measurement.MetricSoilMoisture, 780, "raw", MeasurementValueKind.Raw, MeasurementQuality.Valid);

        // Before watering -> Water recommended
        var before = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, dryReading, calibration, null)));
        Assert.Equal(RecommendedActionType.Water, before.RecommendedAction);

        // User waters at BaseUtc - 5 min -> supersedes the 20-minute-old Dry reading
        plant.RecordWatering(BaseUtc.AddMinutes(-5), 250, null, BaseUtc);
        var after = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
            plant,
            BaseUtc,
            ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, dryReading, calibration, null)));

        Assert.Equal(MoistureStatus.Unknown, after.MoistureStatus);
        Assert.Equal(RecommendedActionType.None, after.RecommendedAction);
        Assert.Equal(780, after.LatestMoistureRawValue);
    }

    [Fact]
    public void Evaluate_SuspectAndOutOfRangeReadings_StayDefensive_AndRespectProfileMoisturePreference()
    {
        var fern = Plant.Create("Farn", "Nephrolepis", null, "Bad", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        fern.SetProfileOverride(MoisturePreference.ConsistentlyMoist, 3, null, null, GrowthPhase.ActiveGrowth, null, BaseUtc.AddDays(-10));

        var cactus = Plant.Create("Sukkulent", "Crassula", null, "Fenster", SubstrateType.UniversalPottingMix, null, null, BaseUtc.AddDays(-20));
        cactus.SetProfileOverride(MoisturePreference.DryBetweenWaterings, 7, null, null, GrowthPhase.ActiveGrowth, null, BaseUtc.AddDays(-10));

        var sensor = Sensor.Create("http-push", "qual-01", "Qual-Sensor", SensorKind.CapacitiveSoilMoisture, 180, BaseUtc.AddDays(-5));
        sensor.RecordContact(BaseUtc.AddMinutes(-5), SensorAvailability.Online, BaseUtc);
        var assignment = SensorAssignment.Create(sensor.Id, fern.Id, null, BaseUtc.AddDays(-5));
        var calibration = SensorCalibration.Create(sensor.Id, SubstrateType.UniversalPottingMix, 800, 300, BaseUtc.AddDays(-5), null, BaseUtc.AddDays(-5));

        // 1) Suspect / OutOfRange -> Unknown + CheckMoisture (PS-SE-013, QS-10)
        foreach (var badQuality in new[] { MeasurementQuality.Suspect, MeasurementQuality.OutOfRange })
        {
            var badReading = Measurement.Create(sensor.Id, BaseUtc.AddMinutes(-5), BaseUtc.AddMinutes(-4), Measurement.MetricSoilMoisture, 780, "raw", MeasurementValueKind.Raw, badQuality);
            var eval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(
                fern,
                BaseUtc,
                ActiveSensor: new ActiveSensorSnapshot(sensor, assignment, badReading, calibration, null)));

            Assert.Equal(MoistureStatus.Unknown, eval.MoistureStatus);
            Assert.Equal(RecommendedActionType.CheckMoisture, eval.RecommendedAction);
        }

        // 2) Same qualitative SlightlyMoist status yields CheckMoisture for ConsistentlyMoist fern vs None for DryBetweenWaterings succulent (PS-SE-007)
        var fernCheck = ManualCheck.Create(fern.Id, null, MoistureStatus.SlightlyMoist, BaseUtc.AddHours(-1), "Fingerprobe", null, BaseUtc);
        var cactusCheck = ManualCheck.Create(cactus.Id, null, MoistureStatus.SlightlyMoist, BaseUtc.AddHours(-1), "Fingerprobe", null, BaseUtc);

        var fernEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(fern, BaseUtc, LatestManualCheck: fernCheck));
        var cactusEval = PlantCareEvaluator.Evaluate(new PlantEvaluationContext(cactus, BaseUtc, LatestManualCheck: cactusCheck));

        Assert.Equal(RecommendedActionType.CheckMoisture, fernEval.RecommendedAction);
        Assert.Equal(RecommendedActionType.None, cactusEval.RecommendedAction);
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
