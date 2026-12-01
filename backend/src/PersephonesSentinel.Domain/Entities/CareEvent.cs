using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class CareEvent
{
    public const int MaxWaterAmountMl = 50_000;
    public const int MaxNotesLength = 2000;
    public const int MaxDosageTextLength = 120;
    public const int MaxCustomLabelLength = 80;
    public const int MaxCancellationReasonLength = 300;
    public const int MaxPreFertilizedWeeks = 52;
    public static readonly DateTimeOffset MinOccurredAtUtc = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly TimeSpan AllowedFutureClockSkew = TimeSpan.FromMinutes(5);

    private CareEvent()
    {
    }

    public Guid Id { get; private set; }
    public Guid PlantId { get; private set; }
    public Guid? ContainerId { get; private set; }
    public CareTarget Target { get; private set; } = CareTarget.Pot;
    public CareEventType EventType { get; private set; }
    public string? CustomEventLabel { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public int? WaterAmountMl { get; private set; }
    public Guid? FertilizerId { get; private set; }
    public string? DosageText { get; private set; }
    public bool? RepottingPreFertilized { get; private set; }
    public int? PreFertilizedDurationWeeks { get; private set; }
    public SubstrateType? NewSubstrateType { get; private set; }
    public string? Notes { get; private set; }
    public bool IsCancelled { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }

    public Plant? Plant { get; private set; }
    public Fertilizer? Fertilizer { get; private set; }

    public static CareEvent CreateWatering(
        Guid plantId,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset recordedAtUtc,
        int? waterAmountMl,
        string? notes,
        Guid? containerId = null,
        CareTarget target = CareTarget.Pot) =>
        Create(
            plantId: plantId,
            eventType: CareEventType.Watering,
            occurredAtUtc: occurredAtUtc,
            recordedAtUtc: recordedAtUtc,
            waterAmountMl: waterAmountMl,
            fertilizerId: null,
            dosageText: null,
            repottingPreFertilized: null,
            preFertilizedDurationWeeks: null,
            newSubstrateType: null,
            customEventLabel: null,
            notes: notes,
            containerId: containerId,
            target: target);

    public static CareEvent Create(
        Guid plantId,
        CareEventType eventType,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset recordedAtUtc,
        int? waterAmountMl = null,
        Guid? fertilizerId = null,
        string? dosageText = null,
        bool? repottingPreFertilized = null,
        int? preFertilizedDurationWeeks = null,
        SubstrateType? newSubstrateType = null,
        string? customEventLabel = null,
        string? notes = null,
        Guid? containerId = null,
        CareTarget target = CareTarget.Pot)
    {
        if (plantId == Guid.Empty)
        {
            throw new DomainValidationException("Eine gültige Pflanzen-ID ist erforderlich.");
        }

        if (!Enum.IsDefined(target))
        {
            throw new DomainValidationException("Ungültiges Pflegeziel (CareTarget).");
        }

        if (target == CareTarget.MossPole && eventType is not (CareEventType.Watering or CareEventType.Note))
        {
            throw new DomainValidationException(
                "Für das Pflegeziel 'Moosstab' sind nur Gießereignisse oder Notizen zulässig.");
        }

        ValidateFields(
            eventType,
            occurredAtUtc,
            recordedAtUtc,
            waterAmountMl,
            fertilizerId,
            dosageText,
            repottingPreFertilized,
            preFertilizedDurationWeeks,
            newSubstrateType,
            customEventLabel);

        return new CareEvent
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            Target = target,
            ContainerId = containerId,
            EventType = eventType,
            CustomEventLabel = eventType == CareEventType.Note
                ? NormalizeOptional(customEventLabel, MaxCustomLabelLength, "Ereignisbezeichnung")
                : null,
            OccurredAtUtc = occurredAtUtc.ToUniversalTime(),
            RecordedAtUtc = recordedAtUtc.ToUniversalTime(),
            UpdatedAtUtc = null,
            WaterAmountMl = eventType == CareEventType.Watering ? waterAmountMl : null,
            FertilizerId = eventType == CareEventType.Fertilizing ? fertilizerId : null,
            DosageText = eventType == CareEventType.Fertilizing
                ? NormalizeOptional(dosageText, MaxDosageTextLength, "Dosierung")
                : null,
            RepottingPreFertilized = eventType == CareEventType.Repotting ? repottingPreFertilized : null,
            PreFertilizedDurationWeeks = eventType == CareEventType.Repotting && repottingPreFertilized == true
                ? preFertilizedDurationWeeks
                : null,
            NewSubstrateType = eventType == CareEventType.Repotting ? newSubstrateType : null,
            Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen"),
            IsCancelled = false,
            CancelledAtUtc = null,
            CancellationReason = null
        };
    }

    public void Update(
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
        if (IsCancelled)
        {
            throw new DomainValidationException("Ein storniertes Pflegeereignis kann nicht mehr bearbeitet werden.");
        }

        ValidateFields(
            EventType,
            occurredAtUtc,
            nowUtc,
            waterAmountMl,
            fertilizerId,
            dosageText,
            repottingPreFertilized,
            preFertilizedDurationWeeks,
            newSubstrateType,
            customEventLabel);

        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        WaterAmountMl = EventType == CareEventType.Watering ? waterAmountMl : null;

        var effectiveFertilizerId = EventType == CareEventType.Fertilizing ? fertilizerId : null;
        if (Fertilizer is not null && Fertilizer.Id != effectiveFertilizerId)
        {
            Fertilizer = null;
        }
        FertilizerId = effectiveFertilizerId;

        DosageText = EventType == CareEventType.Fertilizing
            ? NormalizeOptional(dosageText, MaxDosageTextLength, "Dosierung")
            : null;
        RepottingPreFertilized = EventType == CareEventType.Repotting ? repottingPreFertilized : null;
        PreFertilizedDurationWeeks = EventType == CareEventType.Repotting && repottingPreFertilized == true
            ? preFertilizedDurationWeeks
            : null;
        NewSubstrateType = EventType == CareEventType.Repotting ? newSubstrateType : null;
        CustomEventLabel = EventType == CareEventType.Note
            ? NormalizeOptional(customEventLabel, MaxCustomLabelLength, "Ereignisbezeichnung")
            : null;
        Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void Cancel(string? reason, DateTimeOffset nowUtc)
    {
        if (IsCancelled)
        {
            return;
        }

        var utcNow = nowUtc.ToUniversalTime();
        IsCancelled = true;
        CancelledAtUtc = utcNow;
        CancellationReason = NormalizeOptional(reason, MaxCancellationReasonLength, "Stornogrund");
        UpdatedAtUtc = utcNow;
    }

    private static void ValidateFields(
        CareEventType eventType,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset referenceNowUtc,
        int? waterAmountMl,
        Guid? fertilizerId,
        string? dosageText,
        bool? repottingPreFertilized,
        int? preFertilizedDurationWeeks,
        SubstrateType? newSubstrateType,
        string? customEventLabel)
    {
        if (!Enum.IsDefined(eventType))
        {
            throw new DomainValidationException("Ungültiger Pflegeereignistyp.");
        }

        if (occurredAtUtc == default || occurredAtUtc.ToUniversalTime() < MinOccurredAtUtc)
        {
            throw new DomainValidationException("Ein gültiger Zeitpunkt für das Pflegeereignis ist erforderlich.");
        }

        var occurredUtc = occurredAtUtc.ToUniversalTime();
        var referenceUtc = referenceNowUtc.ToUniversalTime();

        if (occurredUtc > referenceUtc.Add(AllowedFutureClockSkew))
        {
            throw new DomainValidationException(
                "Der Zeitpunkt eines Pflegeereignisses darf nicht in der Zukunft liegen.");
        }

        if (waterAmountMl.HasValue)
        {
            if (eventType != CareEventType.Watering)
            {
                throw new DomainValidationException("Eine Gießmenge ist nur bei Gießereignissen zulässig.");
            }

            if (waterAmountMl.Value <= 0 || waterAmountMl.Value > MaxWaterAmountMl)
            {
                throw new DomainValidationException(
                    $"Die Gießmenge muss zwischen 1 und {MaxWaterAmountMl} ml liegen oder leer bleiben.");
            }
        }

        if ((fertilizerId.HasValue || !string.IsNullOrWhiteSpace(dosageText)) && eventType != CareEventType.Fertilizing)
        {
            throw new DomainValidationException("Dünger und Dosierung sind nur bei Düngeereignissen zulässig.");
        }

        if ((repottingPreFertilized.HasValue || preFertilizedDurationWeeks.HasValue || newSubstrateType.HasValue) &&
            eventType != CareEventType.Repotting)
        {
            throw new DomainValidationException("Umtopf- und Substratangaben sind nur bei Umtopfereignissen zulässig.");
        }

        if (preFertilizedDurationWeeks.HasValue)
        {
            if (repottingPreFertilized != true)
            {
                throw new DomainValidationException("Eine Vordüngungsdauer darf nur bei vorgedüngtem Substrat angegeben werden.");
            }

            if (preFertilizedDurationWeeks.Value < 1 || preFertilizedDurationWeeks.Value > MaxPreFertilizedWeeks)
            {
                throw new DomainValidationException(
                    $"Die Vordüngungsdauer muss zwischen 1 und {MaxPreFertilizedWeeks} Wochen liegen oder leer bleiben.");
            }
        }

        if (newSubstrateType.HasValue && !Enum.IsDefined(newSubstrateType.Value))
        {
            throw new DomainValidationException("Ungültiger Substrattyp.");
        }

        if (!string.IsNullOrWhiteSpace(customEventLabel) && eventType != CareEventType.Note)
        {
            throw new DomainValidationException("Eine freie Ereignisbezeichnung ist nur bei freien Pflegenotizen zulässig.");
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
            throw new DomainValidationException($"{fieldName} darf maximal {maxLength} Zeichen lang sein.");
        }

        return trimmed;
    }
}
