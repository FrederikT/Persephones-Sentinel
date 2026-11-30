using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class Plant
{
    public const int MaxNameLength = 120;
    public const int MaxLocationLength = 100;
    public const int MaxNotesLength = 2000;

    private readonly List<CareEvent> _careEvents = [];

    private Plant()
    {
    }

    public Guid Id { get; private set; }
    public string? Nickname { get; private set; }
    public string? SpeciesName { get; private set; }
    public string? CommonName { get; private set; }
    public string? LocationName { get; private set; }
    public SubstrateType SubstrateType { get; private set; }
    public string? SubstrateNotes { get; private set; }
    public string? Notes { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTimeOffset? ArchivedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<CareEvent> CareEvents => _careEvents.AsReadOnly();

    public static Plant Create(
        string? nickname,
        string? speciesName,
        string? commonName,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc)
    {
        var normalizedNickname = NormalizeOptional(nickname, MaxNameLength, "Spitzname");
        var normalizedSpecies = NormalizeOptional(speciesName, MaxNameLength, "Botanischer Artname");
        var normalizedCommon = NormalizeOptional(commonName, MaxNameLength, "Trivialname");

        EnsureHasIdentifier(normalizedNickname, normalizedSpecies, normalizedCommon);

        var utcNow = nowUtc.ToUniversalTime();

        return new Plant
        {
            Id = Guid.NewGuid(),
            Nickname = normalizedNickname,
            SpeciesName = normalizedSpecies,
            CommonName = normalizedCommon,
            LocationName = NormalizeOptional(locationName, MaxLocationLength, "Standort"),
            SubstrateType = substrateType,
            SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz"),
            Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen"),
            IsArchived = false,
            ArchivedAtUtc = null,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Update(
        string? nickname,
        string? speciesName,
        string? commonName,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc)
    {
        var normalizedNickname = NormalizeOptional(nickname, MaxNameLength, "Spitzname");
        var normalizedSpecies = NormalizeOptional(speciesName, MaxNameLength, "Botanischer Artname");
        var normalizedCommon = NormalizeOptional(commonName, MaxNameLength, "Trivialname");

        EnsureHasIdentifier(normalizedNickname, normalizedSpecies, normalizedCommon);

        Nickname = normalizedNickname;
        SpeciesName = normalizedSpecies;
        CommonName = normalizedCommon;
        LocationName = NormalizeOptional(locationName, MaxLocationLength, "Standort");
        SubstrateType = substrateType;
        SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz");
        Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void Archive(DateTimeOffset nowUtc)
    {
        if (IsArchived)
        {
            return;
        }

        var utcNow = nowUtc.ToUniversalTime();
        IsArchived = true;
        ArchivedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void Restore(DateTimeOffset nowUtc)
    {
        if (!IsArchived)
        {
            return;
        }

        var utcNow = nowUtc.ToUniversalTime();
        IsArchived = false;
        ArchivedAtUtc = null;
        UpdatedAtUtc = utcNow;
    }

    public CareEvent RecordWatering(
        DateTimeOffset? occurredAtUtc,
        int? waterAmountMl,
        string? notes,
        DateTimeOffset nowUtc)
    {
        var careEvent = CareEvent.CreateWatering(
            Id,
            occurredAtUtc ?? nowUtc,
            nowUtc,
            waterAmountMl,
            notes);

        _careEvents.Add(careEvent);
        UpdatedAtUtc = nowUtc.ToUniversalTime();
        return careEvent;
    }

    public string GetPrimaryLabel() =>
        Nickname ?? CommonName ?? SpeciesName ?? "Unbenannte Pflanze";

    public string? GetSecondaryLabel()
    {
        if (Nickname is not null)
        {
            return CommonName is not null && SpeciesName is not null
                ? $"{CommonName} ({SpeciesName})"
                : CommonName ?? SpeciesName;
        }

        if (CommonName is not null && SpeciesName is not null)
        {
            return SpeciesName;
        }

        return null;
    }

    private static void EnsureHasIdentifier(string? nickname, string? speciesName, string? commonName)
    {
        if (nickname is null && speciesName is null && commonName is null)
        {
            throw new DomainValidationException(
                "Mindestens Spitzname, Trivialname oder botanischer Artname muss angegeben werden.");
        }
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
            throw new DomainValidationException(
                $"{fieldName} darf maximal {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
