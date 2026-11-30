using System.Text.RegularExpressions;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed partial class Sensor
{
    public const int MaxSourceSystemLength = 64;
    public const int MaxExternalDeviceIdLength = 128;
    public const int MaxDisplayNameLength = 120;
    public const int DefaultStaleAfterMinutes = 180;
    public const int MinStaleAfterMinutes = 5;
    public const int MaxStaleAfterMinutes = 43200; // 30 days

    private readonly List<SensorAssignment> _assignments = [];
    private readonly List<SensorCalibration> _calibrations = [];
    private readonly List<Measurement> _measurements = [];

    private Sensor()
    {
    }

    public Guid Id { get; private set; }
    public string SourceSystem { get; private set; } = string.Empty;
    public string ExternalDeviceId { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public SensorKind SensorKind { get; private set; }
    public int StaleAfterMinutes { get; private set; }
    public SensorAvailability Availability { get; private set; }
    public DateTimeOffset? LastSeenAtUtc { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<SensorAssignment> Assignments => _assignments.AsReadOnly();
    public IReadOnlyCollection<SensorCalibration> Calibrations => _calibrations.AsReadOnly();
    public IReadOnlyCollection<Measurement> Measurements => _measurements.AsReadOnly();

    public static Sensor Create(
        string sourceSystem,
        string externalDeviceId,
        string displayName,
        SensorKind sensorKind,
        int? staleAfterMinutes,
        DateTimeOffset nowUtc)
    {
        var normalizedSource = NormalizeSourceSystem(sourceSystem);
        var normalizedDeviceId = NormalizeRequired(externalDeviceId, MaxExternalDeviceIdLength, "Externe Geräte-ID");
        var normalizedDisplayName = NormalizeRequired(displayName, MaxDisplayNameLength, "Anzeigename");
        var staleMinutes = ValidateStaleAfterMinutes(staleAfterMinutes ?? DefaultStaleAfterMinutes);
        var utcNow = nowUtc.ToUniversalTime();

        return new Sensor
        {
            Id = Guid.NewGuid(),
            SourceSystem = normalizedSource,
            ExternalDeviceId = normalizedDeviceId,
            DisplayName = normalizedDisplayName,
            SensorKind = sensorKind,
            StaleAfterMinutes = staleMinutes,
            Availability = SensorAvailability.Unknown,
            LastSeenAtUtc = null,
            IsActive = true,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Update(
        string displayName,
        SensorKind sensorKind,
        int staleAfterMinutes,
        bool isActive,
        DateTimeOffset nowUtc)
    {
        DisplayName = NormalizeRequired(displayName, MaxDisplayNameLength, "Anzeigename");
        SensorKind = sensorKind;
        StaleAfterMinutes = ValidateStaleAfterMinutes(staleAfterMinutes);
        IsActive = isActive;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void RecordContact(
        DateTimeOffset seenAtUtc,
        SensorAvailability? reportedAvailability,
        DateTimeOffset nowUtc)
    {
        var utcSeen = seenAtUtc.ToUniversalTime();
        var isNewerOrFirst = !LastSeenAtUtc.HasValue || utcSeen >= LastSeenAtUtc.Value;

        if (isNewerOrFirst)
        {
            LastSeenAtUtc = utcSeen;
            if (reportedAvailability.HasValue)
            {
                Availability = reportedAvailability.Value;
            }
            else if (Availability == SensorAvailability.Unknown)
            {
                Availability = SensorAvailability.Online;
            }
        }

        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public static string NormalizeSourceSystem(string sourceSystem)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem))
        {
            throw new DomainValidationException("Quellsystem (sourceSystem) darf nicht leer sein.");
        }

        var normalized = sourceSystem.Trim().ToLowerInvariant();
        if (normalized.Length > MaxSourceSystemLength || !SourceSystemPattern().IsMatch(normalized))
        {
            throw new DomainValidationException(
                "Quellsystem (sourceSystem) muss klein geschrieben sein und darf nur Buchstaben (a-z), Ziffern, '.', '_' oder '-' enthalten (max. 64 Zeichen).");
        }

        return normalized;
    }

    private static string NormalizeRequired(string value, int maxLength, string fieldLabel)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException($"{fieldLabel} darf nicht leer sein.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldLabel} darf höchstens {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }

    private static int ValidateStaleAfterMinutes(int minutes)
    {
        if (minutes < MinStaleAfterMinutes || minutes > MaxStaleAfterMinutes)
        {
            throw new DomainValidationException(
                $"Veraltensgrenze muss zwischen {MinStaleAfterMinutes} und {MaxStaleAfterMinutes} Minuten liegen.");
        }

        return minutes;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,63}$")]
    private static partial Regex SourceSystemPattern();
}
