using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Domain.Services;

public sealed record PlantCareAssessment(
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    SensorSuitability SubstrateSensorSuitability);

public static class PlantCareEvaluator
{
    public const int DefaultSensorlessCheckIntervalDays = 3;

    public static PlantCareAssessment Evaluate(Plant plant, DateTimeOffset asOfUtc)
    {
        var utcNow = asOfUtc.ToUniversalTime();
        var lastWatering = plant.CareEvents
            .Where(e => e.EventType == CareEventType.Watering)
            .OrderByDescending(e => e.OccurredAtUtc)
            .FirstOrDefault();

        DateTimeOffset? lastWateredAtUtc = lastWatering?.OccurredAtUtc;
        int? daysSinceLastWatering = lastWateredAtUtc.HasValue
            ? Math.Max(0, (int)Math.Floor((utcNow - lastWateredAtUtc.Value).TotalDays))
            : null;

        var sensorSuitability = GetSubstrateSensorSuitability(plant.SubstrateType);

        // Slice 1 operates without sensors or manual moisture checks:
        // Never fabricate a moisture status or percentage (PS-SE-010, PS-RU-001, PS-EX-004).
        const MoistureStatus moistureStatus = MoistureStatus.Unknown;
        const MoistureDataSource dataSource = MoistureDataSource.None;

        if (plant.IsArchived)
        {
            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.None,
                DataBasisLabel: "Archiviert",
                RecommendationReason: "Pflanze ist archiviert – es werden keine neuen Pflegeerinnerungen erzeugt.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                SubstrateSensorSuitability: sensorSuitability);
        }

        if (!lastWateredAtUtc.HasValue)
        {
            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: "Daten unzureichend",
                RecommendationReason: "Kein aktueller Feuchtigkeitswert und noch kein Gießereignis vorhanden. Bitte Substrat manuell prüfen.",
                LastWateredAtUtc: null,
                DaysSinceLastWatering: null,
                SubstrateSensorSuitability: sensorSuitability);
        }

        if (daysSinceLastWatering >= DefaultSensorlessCheckIntervalDays)
        {
            return new PlantCareAssessment(
                MoistureStatus: moistureStatus,
                MoistureDataSource: dataSource,
                RecommendedAction: RecommendedActionType.CheckMoisture,
                DataBasisLabel: "Verlaufsgestützt",
                RecommendationReason: $"Letztes Gießen vor {daysSinceLastWatering} Tagen ohne aktuellen Feuchtigkeitswert. Bitte Substrat vor dem Gießen prüfen.",
                LastWateredAtUtc: lastWateredAtUtc,
                DaysSinceLastWatering: daysSinceLastWatering,
                SubstrateSensorSuitability: sensorSuitability);
        }

        return new PlantCareAssessment(
            MoistureStatus: moistureStatus,
            MoistureDataSource: dataSource,
            RecommendedAction: RecommendedActionType.None,
            DataBasisLabel: "Verlaufsgestützt",
            RecommendationReason: "Kürzlich gegossen; kein aktueller Sensorwert vorhanden.",
            LastWateredAtUtc: lastWateredAtUtc,
            DaysSinceLastWatering: daysSinceLastWatering,
            SubstrateSensorSuitability: sensorSuitability);
    }

    public static SensorSuitability GetSubstrateSensorSuitability(SubstrateType substrateType) =>
        substrateType switch
        {
            SubstrateType.UniversalPottingMix => SensorSuitability.Suitable,
            SubstrateType.CactusSucculentMix => SensorSuitability.Suitable,
            SubstrateType.AroidMix => SensorSuitability.Limited,
            SubstrateType.SphagnumMoss => SensorSuitability.Limited,
            SubstrateType.MineralSubstrate => SensorSuitability.Limited,
            SubstrateType.OrchidBark => SensorSuitability.NotRecommended,
            SubstrateType.ExpandedClayLeca => SensorSuitability.NotRecommended,
            _ => SensorSuitability.Unknown
        };
}
