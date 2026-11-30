using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class Fertilizer
{
    public const int MaxNameLength = 120;
    public const int MaxNpkLength = 32;
    public const int MaxDosageLength = 500;
    public const int MaxNotesLength = 2000;
    public const int MaxEffectDurationDays = 365;

    private Fertilizer()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public FertilizerType Type { get; private set; }
    public string? NpkRatio { get; private set; }
    public int? EffectDurationDays { get; private set; }
    public string? DosageGuidance { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Fertilizer Create(
        string name,
        FertilizerType type,
        string? npkRatio,
        int? effectDurationDays,
        string? dosageGuidance,
        string? notes,
        DateTimeOffset nowUtc)
    {
        var normalizedName = RequireName(name);
        ValidateFields(type, effectDurationDays);
        var utcNow = nowUtc.ToUniversalTime();

        return new Fertilizer
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Type = type,
            NpkRatio = NormalizeOptional(npkRatio, MaxNpkLength, "NPK-Verhältnis"),
            EffectDurationDays = effectDurationDays,
            DosageGuidance = NormalizeOptional(dosageGuidance, MaxDosageLength, "Dosierungshinweis"),
            Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen"),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Update(
        string name,
        FertilizerType type,
        string? npkRatio,
        int? effectDurationDays,
        string? dosageGuidance,
        string? notes,
        DateTimeOffset nowUtc)
    {
        Name = RequireName(name);
        ValidateFields(type, effectDurationDays);
        Type = type;
        NpkRatio = NormalizeOptional(npkRatio, MaxNpkLength, "NPK-Verhältnis");
        EffectDurationDays = effectDurationDays;
        DosageGuidance = NormalizeOptional(dosageGuidance, MaxDosageLength, "Dosierungshinweis");
        Notes = NormalizeOptional(notes, MaxNotesLength, "Notizen");
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    private static string RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Ein Dünger benötigt einen Namen.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainValidationException($"Der Düngername darf maximal {MaxNameLength} Zeichen lang sein.");
        }

        return trimmed;
    }

    private static void ValidateFields(FertilizerType type, int? effectDurationDays)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainValidationException("Ungültiger Düngertyp.");
        }

        if (effectDurationDays.HasValue && (effectDurationDays.Value < 1 || effectDurationDays.Value > MaxEffectDurationDays))
        {
            throw new DomainValidationException(
                $"Die Wirkungsdauer muss zwischen 1 und {MaxEffectDurationDays} Tagen liegen oder leer bleiben.");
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
