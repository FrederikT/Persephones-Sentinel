using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class SensorCalibration
{
    public const int MaxNotesLength = 500;
    public static readonly DateTimeOffset MinValidFromUtc = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const double MinSpan = 1e-6;

    private SensorCalibration()
    {
    }

    public Guid Id { get; private set; }
    public Guid SensorId { get; private set; }
    public Sensor? Sensor { get; private set; }
    public SubstrateType SubstrateType { get; private set; }
    public DateTimeOffset ValidFromUtc { get; private set; }
    public DateTimeOffset? ValidUntilUtc { get; private set; }
    public double DryRawValue { get; private set; }
    public double WetRawValue { get; private set; }
    public bool InvertedScale { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsActive => !ValidUntilUtc.HasValue;

    public static SensorCalibration Create(
        Guid sensorId,
        SubstrateType substrateType,
        double dryRawValue,
        double wetRawValue,
        DateTimeOffset validFromUtc,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (sensorId == Guid.Empty)
        {
            throw new DomainValidationException("Sensor-ID darf nicht leer sein.");
        }

        if (!Enum.IsDefined(substrateType) || substrateType == SubstrateType.Unknown)
        {
            throw new DomainValidationException("Bitte einen konkreten Substrattyp für die Kalibrierung angeben.");
        }

        if (!double.IsFinite(dryRawValue) || !double.IsFinite(wetRawValue))
        {
            throw new DomainValidationException("Trocken- und Nass-Rohwerte müssen endliche Zahlen sein.");
        }

        if (Math.Abs(dryRawValue - wetRawValue) < MinSpan)
        {
            throw new DomainValidationException("Trocken- und Nass-Rohwert dürfen nicht identisch sein.");
        }

        var utcValidFrom = validFromUtc.ToUniversalTime();
        if (utcValidFrom < MinValidFromUtc)
        {
            throw new DomainValidationException("Der Gültigkeitszeitpunkt der Kalibrierung ist ungültig.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > MaxNotesLength)
            {
                throw new DomainValidationException($"Kalibrierungsnotiz darf höchstens {MaxNotesLength} Zeichen lang sein.");
            }
        }

        return new SensorCalibration
        {
            Id = Guid.NewGuid(),
            SensorId = sensorId,
            SubstrateType = substrateType,
            ValidFromUtc = validFromUtc.ToUniversalTime(),
            ValidUntilUtc = null,
            DryRawValue = dryRawValue,
            WetRawValue = wetRawValue,
            InvertedScale = dryRawValue > wetRawValue,
            Notes = normalizedNotes,
            CreatedAtUtc = createdAtUtc.ToUniversalTime()
        };
    }

    public void Close(DateTimeOffset untilUtc)
    {
        if (ValidUntilUtc.HasValue)
        {
            return;
        }

        var utcUntil = untilUtc.ToUniversalTime();
        ValidUntilUtc = utcUntil < ValidFromUtc ? ValidFromUtc : utcUntil;
    }

    public double ComputeNormalizedRatio(double rawValue)
    {
        return (rawValue - DryRawValue) / (WetRawValue - DryRawValue);
    }

    public MoistureStatus EvaluateQualitativeStatus(double rawValue)
    {
        if (!double.IsFinite(rawValue))
        {
            return MoistureStatus.Unknown;
        }

        var ratio = ComputeNormalizedRatio(rawValue);
        return ratio switch
        {
            < 0.15 => MoistureStatus.Dry,
            < 0.35 => MoistureStatus.SlightlyMoist,
            < 0.70 => MoistureStatus.Optimal,
            < 0.90 => MoistureStatus.Moist,
            _ => MoistureStatus.TooWet
        };
    }
}
