using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class PlantContainer
{
    public const int MaxNameLength = 120;
    public const int MaxLocationLength = 100;
    public const int MaxNotesLength = 2000;

    private readonly List<Plant> _plants = [];

    private PlantContainer()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? LocationName { get; private set; }
    public SubstrateType SubstrateType { get; private set; }
    public string? SubstrateNotes { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<Plant> Plants => _plants.AsReadOnly();

    public static PlantContainer Create(
        string name,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc)
    {
        if (!Enum.IsDefined(substrateType))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        var normalizedName = RequireName(name);
        var utcNow = nowUtc.ToUniversalTime();

        return new PlantContainer
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            LocationName = NormalizeOptional(locationName, MaxLocationLength, "Standort"),
            SubstrateType = substrateType,
            SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz"),
            Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen"),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Update(
        string name,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc)
    {
        if (!Enum.IsDefined(substrateType))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        Name = RequireName(name);
        LocationName = NormalizeOptional(locationName, MaxLocationLength, "Standort");
        SubstrateType = substrateType;
        SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz");
        Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    private static string RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Ein Pflanzgefäß benötigt einen Namen.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainValidationException($"Der Gefäßname darf maximal {MaxNameLength} Zeichen lang sein.");
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldName} darf maximal {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
