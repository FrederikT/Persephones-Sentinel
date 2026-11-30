using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class SensorAssignment
{
    public const int MaxNotesLength = 500;
    public static readonly DateTimeOffset MinAssignedFromUtc = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private SensorAssignment()
    {
    }

    public Guid Id { get; private set; }
    public Guid SensorId { get; private set; }
    public Sensor? Sensor { get; private set; }
    public Guid? PlantId { get; private set; }
    public Guid? ContainerId { get; private set; }
    public DateTimeOffset AssignedFromUtc { get; private set; }
    public DateTimeOffset? AssignedUntilUtc { get; private set; }
    public string? Notes { get; private set; }

    public bool IsActive => !AssignedUntilUtc.HasValue;

    public static SensorAssignment Create(
        Guid sensorId,
        Guid? plantId,
        Guid? containerId,
        DateTimeOffset assignedFromUtc,
        string? notes = null)
    {
        if (sensorId == Guid.Empty)
        {
            throw new DomainValidationException("Sensor-ID darf nicht leer sein.");
        }

        var hasPlant = plantId.HasValue && plantId.Value != Guid.Empty;
        var hasContainer = containerId.HasValue && containerId.Value != Guid.Empty;
        if (hasPlant == hasContainer)
        {
            throw new DomainValidationException(
                "Eine Sensorzuordnung muss genau einer Pflanze oder einem gemeinsamen Pflanzgefäß gelten.");
        }

        var utcFrom = assignedFromUtc.ToUniversalTime();
        if (utcFrom < MinAssignedFromUtc)
        {
            throw new DomainValidationException("Der Zuordnungszeitpunkt ist ungültig.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > MaxNotesLength)
            {
                throw new DomainValidationException($"Notizen dürfen höchstens {MaxNotesLength} Zeichen lang sein.");
            }
        }

        return new SensorAssignment
        {
            Id = Guid.NewGuid(),
            SensorId = sensorId,
            PlantId = hasPlant ? plantId : null,
            ContainerId = hasContainer ? containerId : null,
            AssignedFromUtc = assignedFromUtc.ToUniversalTime(),
            AssignedUntilUtc = null,
            Notes = normalizedNotes
        };
    }

    public void Close(DateTimeOffset untilUtc)
    {
        if (AssignedUntilUtc.HasValue)
        {
            return;
        }

        var utcUntil = untilUtc.ToUniversalTime();
        AssignedUntilUtc = utcUntil < AssignedFromUtc ? AssignedFromUtc : utcUntil;
    }
}
