using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class LocationHistoryEntry
{
    private LocationHistoryEntry()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public string? PreviousLocationName { get; private set; }
    public string? NewLocationName { get; private set; }
    public DateTimeOffset ChangedAtUtc { get; private set; }

    public Plant? Plant { get; private set; }

    public static LocationHistoryEntry Create(
        Guid plantId,
        string? previousLocationName,
        string? newLocationName,
        DateTimeOffset changedAtUtc)
    {
        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        return new LocationHistoryEntry
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            PreviousLocationName = string.IsNullOrWhiteSpace(previousLocationName) ? null : previousLocationName.Trim(),
            NewLocationName = string.IsNullOrWhiteSpace(newLocationName) ? null : newLocationName.Trim(),
            ChangedAtUtc = changedAtUtc.ToUniversalTime()
        };
    }
}
