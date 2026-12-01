using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class Plant
{
    public const int MaxNameLength = 120;
    public const int MaxLocationLength = 100;
    public const int MaxNotesLength = 2000;
    public const int DefaultMossPoleCheckIntervalDays = 3;
    public const int MaxMossPoleCheckIntervalDays = 60;

    private readonly List<CareEvent> _careEvents = [];
    private readonly List<LocationHistoryEntry> _locationHistory = [];

    private Plant()
    {
    }

    public Guid Id { get; private set; }
    public string? Nickname { get; private set; }
    public string? SpeciesName { get; private set; }
    public string? CommonName { get; private set; }
    public Guid? SpeciesProfileId { get; private set; }
    public Guid? ContainerId { get; private set; }
    public string? LocationName { get; private set; }
    public SubstrateType SubstrateType { get; private set; }
    public string? SubstrateNotes { get; private set; }
    public bool HasMossPole { get; private set; }
    public SubstrateType MossPoleSubstrateType { get; private set; } = SubstrateType.SphagnumMoss;
    public int? MossPoleCheckIntervalDays { get; private set; }
    public string? Notes { get; private set; }
    public bool IsArchived { get; private set; }
    public DateTimeOffset? ArchivedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public SpeciesProfile? SpeciesProfile { get; private set; }
    public PlantContainer? Container { get; private set; }
    public PlantProfileOverride? ProfileOverride { get; private set; }
    public IReadOnlyCollection<CareEvent> CareEvents => _careEvents.AsReadOnly();
    public IReadOnlyCollection<LocationHistoryEntry> LocationHistory => _locationHistory.AsReadOnly();

    public static Plant Create(
        string? nickname,
        string? speciesName,
        string? commonName,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc,
        Guid? speciesProfileId = null,
        Guid? containerId = null,
        bool hasMossPole = false,
        SubstrateType? mossPoleSubstrateType = null,
        int? mossPoleCheckIntervalDays = null)
    {
        var normalizedNickname = NormalizeOptional(nickname, MaxNameLength, "Spitzname");
        var normalizedSpecies = NormalizeOptional(speciesName, MaxNameLength, "Botanischer Artname");
        var normalizedCommon = NormalizeOptional(commonName, MaxNameLength, "Trivialname");

        EnsureHasIdentifier(normalizedNickname, normalizedSpecies, normalizedCommon);
        if (!Enum.IsDefined(substrateType))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        var (resolvedMossSubstrate, resolvedMossInterval) = ValidateMossPoleConfig(
            hasMossPole,
            mossPoleSubstrateType,
            mossPoleCheckIntervalDays);

        var utcNow = nowUtc.ToUniversalTime();
        var normalizedLocation = NormalizeOptional(locationName, MaxLocationLength, "Standort");

        var plant = new Plant
        {
            Id = Guid.NewGuid(),
            Nickname = normalizedNickname,
            SpeciesName = normalizedSpecies,
            CommonName = normalizedCommon,
            SpeciesProfileId = speciesProfileId,
            ContainerId = containerId,
            LocationName = normalizedLocation,
            SubstrateType = substrateType,
            SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz"),
            HasMossPole = hasMossPole,
            MossPoleSubstrateType = resolvedMossSubstrate,
            MossPoleCheckIntervalDays = resolvedMossInterval,
            Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen"),
            IsArchived = false,
            ArchivedAtUtc = null,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        if (normalizedLocation is not null)
        {
            plant._locationHistory.Add(
                LocationHistoryEntry.Create(plant.Id, null, normalizedLocation, utcNow));
        }

        return plant;
    }

    public LocationHistoryEntry? Update(
        string? nickname,
        string? speciesName,
        string? commonName,
        string? locationName,
        SubstrateType substrateType,
        string? substrateNotes,
        string? notes,
        DateTimeOffset nowUtc,
        Guid? speciesProfileId = null,
        Guid? containerId = null,
        bool hasMossPole = false,
        SubstrateType? mossPoleSubstrateType = null,
        int? mossPoleCheckIntervalDays = null)
    {
        var normalizedNickname = NormalizeOptional(nickname, MaxNameLength, "Spitzname");
        var normalizedSpecies = NormalizeOptional(speciesName, MaxNameLength, "Botanischer Artname");
        var normalizedCommon = NormalizeOptional(commonName, MaxNameLength, "Trivialname");

        EnsureHasIdentifier(normalizedNickname, normalizedSpecies, normalizedCommon);
        if (!Enum.IsDefined(substrateType))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        var (resolvedMossSubstrate, resolvedMossInterval) = ValidateMossPoleConfig(
            hasMossPole,
            mossPoleSubstrateType ?? MossPoleSubstrateType,
            mossPoleCheckIntervalDays);

        var utcNow = nowUtc.ToUniversalTime();
        var normalizedLocation = NormalizeOptional(locationName, MaxLocationLength, "Standort");

        LocationHistoryEntry? historyEntry = null;
        if (!string.Equals(LocationName, normalizedLocation, StringComparison.Ordinal))
        {
            historyEntry = LocationHistoryEntry.Create(Id, LocationName, normalizedLocation, utcNow);
            _locationHistory.Add(historyEntry);
        }

        Nickname = normalizedNickname;
        SpeciesName = normalizedSpecies;
        CommonName = normalizedCommon;
        SpeciesProfileId = speciesProfileId;
        ContainerId = containerId;
        LocationName = normalizedLocation;
        SubstrateType = substrateType;
        SubstrateNotes = NormalizeOptional(substrateNotes, MaxNotesLength, "Substratnotiz");
        HasMossPole = hasMossPole;
        MossPoleSubstrateType = resolvedMossSubstrate;
        MossPoleCheckIntervalDays = resolvedMossInterval;
        Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen");
        UpdatedAtUtc = utcNow;

        return historyEntry;
    }

    public PlantProfileOverride SetProfileOverride(
        MoisturePreference? moisturePreferenceOverride,
        int? checkIntervalDaysOverride,
        string? checkMethodOverride,
        string? fertilizingGuidanceOverride,
        GrowthPhase growthPhaseOverride,
        string? customNotes,
        DateTimeOffset nowUtc,
        bool adaptiveIntervalEnabled = true)
    {
        var utcNow = nowUtc.ToUniversalTime();
        if (ProfileOverride is null)
        {
            ProfileOverride = PlantProfileOverride.Create(
                Id,
                moisturePreferenceOverride,
                checkIntervalDaysOverride,
                checkMethodOverride,
                fertilizingGuidanceOverride,
                growthPhaseOverride,
                customNotes,
                utcNow,
                adaptiveIntervalEnabled);
        }
        else
        {
            ProfileOverride.Update(
                moisturePreferenceOverride,
                checkIntervalDaysOverride,
                checkMethodOverride,
                fertilizingGuidanceOverride,
                growthPhaseOverride,
                customNotes,
                utcNow,
                adaptiveIntervalEnabled);
        }

        UpdatedAtUtc = utcNow;
        return ProfileOverride;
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

    public CareEvent RecordCareEvent(
        CareEventType eventType,
        DateTimeOffset? occurredAtUtc,
        DateTimeOffset nowUtc,
        int? waterAmountMl = null,
        Guid? fertilizerId = null,
        string? dosageText = null,
        bool? repottingPreFertilized = null,
        int? preFertilizedDurationWeeks = null,
        SubstrateType? newSubstrateType = null,
        string? customEventLabel = null,
        string? notes = null,
        CareTarget target = CareTarget.Pot)
    {
        if (IsArchived)
        {
            throw new DomainValidationException(
                "Für archivierte Pflanzen können keine neuen Pflegeereignisse erfasst werden.");
        }

        if (target == CareTarget.MossPole && !HasMossPole)
        {
            throw new DomainValidationException(
                "Für diese Pflanze ist kein Moosstab aktiviert. Bitte Moosstab zuerst in den Pflanzenstammdaten aktivieren.");
        }

        var careEvent = CareEvent.Create(
            plantId: Id,
            eventType: eventType,
            occurredAtUtc: occurredAtUtc ?? nowUtc,
            recordedAtUtc: nowUtc,
            waterAmountMl: waterAmountMl,
            fertilizerId: fertilizerId,
            dosageText: dosageText,
            repottingPreFertilized: repottingPreFertilized,
            preFertilizedDurationWeeks: preFertilizedDurationWeeks,
            newSubstrateType: newSubstrateType,
            customEventLabel: customEventLabel,
            notes: notes,
            containerId: target == CareTarget.Pot ? ContainerId : null,
            target: target);

        _careEvents.Add(careEvent);

        if (eventType == CareEventType.Repotting && newSubstrateType.HasValue && ContainerId is null)
        {
            SyncSubstrateFromLatestRepotting(fallbackSubstrate: SubstrateType);
        }

        UpdatedAtUtc = nowUtc.ToUniversalTime();
        return careEvent;
    }

    public CareEvent UpdateCareEvent(
        Guid careEventId,
        DateTimeOffset occurredAtUtc,
        int? waterAmountMl,
        Guid? fertilizerId,
        string? dosageText,
        bool? repottingPreFertilized,
        int? preFertilizedDurationWeeks,
        SubstrateType? newSubstrateType,
        string? customEventLabel,
        string? notes,
        DateTimeOffset nowUtc)
    {
        var careEvent = _careEvents.FirstOrDefault(e => e.Id == careEventId)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        var hadSubstrateBefore = careEvent.NewSubstrateType.HasValue;

        careEvent.Update(
            occurredAtUtc,
            waterAmountMl,
            fertilizerId,
            dosageText,
            repottingPreFertilized,
            preFertilizedDurationWeeks,
            newSubstrateType,
            customEventLabel,
            notes,
            nowUtc);

        if (careEvent.EventType == CareEventType.Repotting &&
            ContainerId is null &&
            (hadSubstrateBefore || careEvent.NewSubstrateType.HasValue))
        {
            SyncSubstrateFromLatestRepotting(fallbackSubstrate: SubstrateType.Unknown);
        }

        UpdatedAtUtc = nowUtc.ToUniversalTime();
        return careEvent;
    }

    public CareEvent CancelCareEvent(Guid careEventId, string? reason, DateTimeOffset nowUtc)
    {
        var careEvent = _careEvents.FirstOrDefault(e => e.Id == careEventId)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        if (careEvent.IsCancelled)
        {
            return careEvent;
        }

        var hadSubstrate = careEvent.NewSubstrateType.HasValue;
        careEvent.Cancel(reason, nowUtc);

        if (careEvent.EventType == CareEventType.Repotting && ContainerId is null && hadSubstrate)
        {
            SyncSubstrateFromLatestRepotting(fallbackSubstrate: SubstrateType.Unknown);
        }

        UpdatedAtUtc = nowUtc.ToUniversalTime();
        return careEvent;
    }

    private void SyncSubstrateFromLatestRepotting(SubstrateType fallbackSubstrate)
    {
        var latestWithSubstrate = _careEvents
            .Where(e => !e.IsCancelled && e.EventType == CareEventType.Repotting && e.NewSubstrateType.HasValue)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.RecordedAtUtc)
            .FirstOrDefault();

        SubstrateType = latestWithSubstrate?.NewSubstrateType ?? fallbackSubstrate;
    }

    public CareEvent RecordWatering(
        DateTimeOffset? occurredAtUtc,
        int? waterAmountMl,
        string? notes,
        DateTimeOffset nowUtc,
        CareTarget target = CareTarget.Pot) =>
        RecordCareEvent(
            eventType: CareEventType.Watering,
            occurredAtUtc: occurredAtUtc,
            nowUtc: nowUtc,
            waterAmountMl: waterAmountMl,
            notes: notes,
            target: target);

    public SubstrateType GetEffectiveSubstrateType() =>
        Container is not null ? Container.SubstrateType : SubstrateType;

    public string? GetEffectiveSubstrateNotes() =>
        Container is not null ? Container.SubstrateNotes : SubstrateNotes;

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

    private static (SubstrateType Substrate, int? IntervalDays) ValidateMossPoleConfig(
        bool hasMossPole,
        SubstrateType? substrate,
        int? intervalDays)
    {
        var resolvedSubstrate = substrate ?? SubstrateType.SphagnumMoss;
        if (!Enum.IsDefined(resolvedSubstrate))
        {
            throw new DomainValidationException("Ungültiger Moosstab-Substrattyp.");
        }

        if (intervalDays.HasValue && (intervalDays.Value < 1 || intervalDays.Value > MaxMossPoleCheckIntervalDays))
        {
            throw new DomainValidationException(
                $"Das Moosstab-Kontrollintervall muss zwischen 1 und {MaxMossPoleCheckIntervalDays} Tagen liegen.");
        }

        return (resolvedSubstrate == SubstrateType.Unknown && hasMossPole ? SubstrateType.SphagnumMoss : resolvedSubstrate, intervalDays);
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
