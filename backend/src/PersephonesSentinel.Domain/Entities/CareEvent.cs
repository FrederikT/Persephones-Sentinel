using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class CareEvent
{
    public const int MaxWaterAmountMl = 50_000;
    public const int MaxNotesLength = 2000;
    public static readonly TimeSpan AllowedFutureClockSkew = TimeSpan.FromMinutes(5);

    private CareEvent()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public CareEventType EventType { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }
    public int? WaterAmountMl { get; private set; }
    public string? Notes { get; private set; }

    public Plant? Plant { get; private set; }

    public static CareEvent CreateWatering(
        Guid plantId,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset recordedAtUtc,
        int? waterAmountMl,
        string? notes)
    {
        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        var occurredUtc = occurredAtUtc.ToUniversalTime();
        var recordedUtc = recordedAtUtc.ToUniversalTime();

        if (occurredUtc > recordedUtc.Add(AllowedFutureClockSkew))
        {
            throw new DomainValidationException(
                "Der Zeitpunkt eines Pflegeereignisses darf nicht in der Zukunft liegen.");
        }

        if (waterAmountMl.HasValue && (waterAmountMl.Value <= 0 || waterAmountMl.Value > MaxWaterAmountMl))
        {
            throw new DomainValidationException(
                $"Die Gießmenge muss zwischen 1 und {MaxWaterAmountMl} ml liegen oder leer bleiben.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > MaxNotesLength)
            {
                throw new DomainValidationException(
                    $"Notizen dürfen maximal {MaxNotesLength} Zeichen lang sein.");
            }
        }

        return new CareEvent
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            EventType = CareEventType.Watering,
            OccurredAtUtc = occurredUtc,
            RecordedAtUtc = recordedUtc,
            WaterAmountMl = waterAmountMl,
            Notes = normalizedNotes
        };
    }
}
