using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class Measurement
{
    public const int MaxMetricTypeLength = 40;
    public const int MaxUnitLength = 24;
    public const int MaxExternalReadingIdLength = 128;
    public const double DuplicateTolerance = 1e-6;
    public static readonly DateTimeOffset MinObservedAtUtc = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public const string MetricSoilMoisture = "soil_moisture";
    public const string MetricBattery = "battery";

    public static readonly IReadOnlySet<string> SupportedStoredMetrics = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        MetricSoilMoisture,
        MetricBattery
    };

    public static readonly IReadOnlySet<string> IgnoredInteropMetrics = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "air_temperature",
        "relative_humidity",
        "illuminance",
        "co2"
    };

    private Measurement()
    {
    }

    public Guid Id { get; private set; }
    public Guid SensorId { get; private set; }
    public Sensor? Sensor { get; private set; }
    public DateTimeOffset ObservedAtUtc { get; private set; }
    public DateTimeOffset ReceivedAtUtc { get; private set; }
    public string MetricType { get; private set; } = string.Empty;
    public double RawValue { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public MeasurementValueKind ValueKind { get; private set; }
    public MeasurementQuality Quality { get; private set; }
    public string? ExternalReadingId { get; private set; }

    public static Measurement Create(
        Guid sensorId,
        DateTimeOffset observedAtUtc,
        DateTimeOffset receivedAtUtc,
        string metricType,
        double rawValue,
        string unit,
        MeasurementValueKind valueKind,
        MeasurementQuality quality,
        string? externalReadingId = null)
    {
        if (sensorId == Guid.Empty)
        {
            throw new DomainValidationException("Sensor-ID darf nicht leer sein.");
        }

        var utcObserved = observedAtUtc.ToUniversalTime();
        if (utcObserved < MinObservedAtUtc)
        {
            throw new DomainValidationException("Der Messzeitpunkt ist ungültig.");
        }

        if (string.IsNullOrWhiteSpace(metricType))
        {
            throw new DomainValidationException("Messgröße (metric) darf nicht leer sein.");
        }

        var normalizedMetric = metricType.Trim().ToLowerInvariant();
        if (normalizedMetric.Length > MaxMetricTypeLength)
        {
            throw new DomainValidationException($"Messgröße darf höchstens {MaxMetricTypeLength} Zeichen lang sein.");
        }

        if (!double.IsFinite(rawValue))
        {
            throw new DomainValidationException("Messwert muss eine endliche Zahl sein.");
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new DomainValidationException("Einheit (unit) darf nicht leer sein.");
        }

        var normalizedUnit = unit.Trim();
        if (normalizedUnit.Length > MaxUnitLength)
        {
            throw new DomainValidationException($"Einheit darf höchstens {MaxUnitLength} Zeichen lang sein.");
        }

        string? normalizedExternalReadingId = null;
        if (!string.IsNullOrWhiteSpace(externalReadingId))
        {
            normalizedExternalReadingId = externalReadingId.Trim();
            if (normalizedExternalReadingId.Length > MaxExternalReadingIdLength)
            {
                throw new DomainValidationException(
                    $"Externe Lese-ID darf höchstens {MaxExternalReadingIdLength} Zeichen lang sein.");
            }
        }

        return new Measurement
        {
            Id = Guid.NewGuid(),
            SensorId = sensorId,
            ObservedAtUtc = observedAtUtc.ToUniversalTime(),
            ReceivedAtUtc = receivedAtUtc.ToUniversalTime(),
            MetricType = normalizedMetric,
            RawValue = rawValue,
            Unit = normalizedUnit,
            ValueKind = valueKind,
            Quality = quality,
            ExternalReadingId = normalizedExternalReadingId
        };
    }

    public bool IsExactDuplicateOf(double rawValue, string unit, MeasurementValueKind valueKind)
    {
        return Math.Abs(RawValue - rawValue) <= DuplicateTolerance
            && string.Equals(Unit, unit.Trim(), StringComparison.OrdinalIgnoreCase)
            && ValueKind == valueKind;
    }
}
