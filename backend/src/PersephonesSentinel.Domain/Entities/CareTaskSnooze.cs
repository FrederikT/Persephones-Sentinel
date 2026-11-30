using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

/// <summary>
/// Persists a user-initiated task snooze/postpone (PS-NT-005, PS-RU-011).
/// Postponing changes the reminder time ONLY and never creates a fabricated CareEvent.
/// </summary>
public sealed class CareTaskSnooze
{
    public const int MaxReasonLength = 300;
    public const int MinSnoozeMinutes = 60;
    public const int MaxSnoozeDays = 30;

    private CareTaskSnooze()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public CareTaskCategory Category { get; private set; }
    public DateTimeOffset SnoozedUntilUtc { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static CareTaskSnooze Create(
        Guid plantId,
        CareTaskCategory category,
        DateTimeOffset snoozedUntilUtc,
        string? reason,
        DateTimeOffset nowUtc)
    {
        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new DomainValidationException("Ungültige Aufgabenkategorie.");
        }

        var utcNow = nowUtc.ToUniversalTime();
        var utcUntil = ValidateSnoozeUntil(snoozedUntilUtc, utcNow);
        var normalizedReason = NormalizeReason(reason);

        return new CareTaskSnooze
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            Category = category,
            SnoozedUntilUtc = utcUntil,
            Reason = normalizedReason,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Update(DateTimeOffset snoozedUntilUtc, string? reason, DateTimeOffset nowUtc)
    {
        var utcNow = nowUtc.ToUniversalTime();
        SnoozedUntilUtc = ValidateSnoozeUntil(snoozedUntilUtc, utcNow);
        Reason = NormalizeReason(reason);
        UpdatedAtUtc = utcNow;
    }

    private static DateTimeOffset ValidateSnoozeUntil(DateTimeOffset snoozedUntilUtc, DateTimeOffset utcNow)
    {
        var utcUntil = snoozedUntilUtc.ToUniversalTime();
        if (utcUntil < utcNow.AddMinutes(MinSnoozeMinutes))
        {
            throw new DomainValidationException(
                $"Eine Aufgabe muss mindestens {MinSnoozeMinutes} Minuten in die Zukunft verschoben werden.");
        }

        if (utcUntil > utcNow.AddDays(MaxSnoozeDays))
        {
            throw new DomainValidationException(
                $"Eine Aufgabe darf höchstens {MaxSnoozeDays} Tage verschoben werden.");
        }

        return utcUntil;
    }

    private static string? NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        var trimmed = reason.Trim();
        if (trimmed.Length > MaxReasonLength)
        {
            throw new DomainValidationException($"Der Grund darf maximal {MaxReasonLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
