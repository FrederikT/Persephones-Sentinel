using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class ManualCheck
{
    public const int MaxCheckMethodLength = 200;
    public const int MaxNotesLength = 1000;
    public static readonly DateTimeOffset MinObservedAtUtc = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    private ManualCheck()
    {
    }

    public Guid Id { get; private set; }
    public Guid? PlantId { get; private set; }
    public Guid? ContainerId { get; private set; }
    public CareTarget Target { get; private set; } = CareTarget.Pot;
    public DateTimeOffset ObservedAtUtc { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }
    public string? CheckMethod { get; private set; }
    public MoistureStatus MoistureStatus { get; private set; }
    public string? Notes { get; private set; }

    public static ManualCheck Create(
        Guid? plantId,
        Guid? containerId,
        MoistureStatus moistureStatus,
        DateTimeOffset? observedAtUtc,
        string? checkMethod,
        string? notes,
        DateTimeOffset recordedAtUtc,
        CareTarget target = CareTarget.Pot)
    {
        var hasPlant = plantId.HasValue && plantId.Value != Guid.Empty;
        var hasContainer = containerId.HasValue && containerId.Value != Guid.Empty;
        if (hasPlant == hasContainer)
        {
            throw new DomainValidationException(
                "Eine manuelle Feuchtigkeitskontrolle muss genau einer Pflanze oder einem gemeinsamen Pflanzgefäß zugeordnet sein.");
        }

        if (!Enum.IsDefined(target))
        {
            throw new DomainValidationException("Ungültiges Pflegeziel (CareTarget).");
        }

        if (target == CareTarget.MossPole && !hasPlant)
        {
            throw new DomainValidationException(
                "Eine Moosstab-Feuchtigkeitskontrolle muss einer konkreten Pflanze zugeordnet sein.");
        }

        if (!Enum.IsDefined(moistureStatus) || moistureStatus == MoistureStatus.Unknown)
        {
            throw new DomainValidationException(
                "Bitte einen konkreten qualitativen Feuchtigkeitszustand (z. B. Trocken, Leicht feucht, Optimal, Feucht, Zu nass) auswählen.");
        }

        var recorded = recordedAtUtc.ToUniversalTime();
        var observed = (observedAtUtc ?? recorded).ToUniversalTime();
        if (observed < MinObservedAtUtc)
        {
            throw new DomainValidationException("Der Kontrollzeitpunkt ist ungültig.");
        }

        if (observed > recorded.Add(MaxFutureSkew))
        {
            throw new DomainValidationException(
                "Der Kontrollzeitpunkt darf nicht in der Zukunft liegen.");
        }

        var normalizedMethod = NormalizeOptional(checkMethod, MaxCheckMethodLength, "Kontrollmethode");
        var normalizedNotes = NormalizeOptional(notes, MaxNotesLength, "Notizen");

        return new ManualCheck
        {
            Id = Guid.NewGuid(),
            PlantId = hasPlant ? plantId : null,
            ContainerId = hasContainer ? containerId : null,
            Target = target,
            ObservedAtUtc = observed,
            RecordedAtUtc = recorded,
            CheckMethod = normalizedMethod,
            MoistureStatus = moistureStatus,
            Notes = normalizedNotes
        };
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldLabel)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldLabel} darf höchstens {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
