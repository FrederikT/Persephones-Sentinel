using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class NotificationPreference
{
    public const int MaxTimeZoneIdLength = 64;
    public const int MaxWebhookUrlLength = 500;
    public const int DefaultDailySummaryHourLocal = 8;
    public const int DefaultMinRepeatIntervalHours = 24;
    public const string DefaultTimeZoneId = "UTC";

    private NotificationPreference()
    {
    }

    public Guid Id { get; private set; }
    public bool DailySummaryEnabled { get; private set; }
    public int DailySummaryHourLocal { get; private set; }
    public string TimeZoneId { get; private set; } = DefaultTimeZoneId;
    public bool CriticalAlertsEnabled { get; private set; }
    public bool WebhookEnabled { get; private set; }
    public string? WebhookUrl { get; private set; }
    public int MinRepeatIntervalHours { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static NotificationPreference CreateDefault(DateTimeOffset nowUtc)
    {
        return new NotificationPreference
        {
            Id = Guid.NewGuid(),
            DailySummaryEnabled = true,
            DailySummaryHourLocal = DefaultDailySummaryHourLocal,
            TimeZoneId = DefaultTimeZoneId,
            CriticalAlertsEnabled = false, // Opt-in per PS-NT-003
            WebhookEnabled = false,
            WebhookUrl = null,
            MinRepeatIntervalHours = DefaultMinRepeatIntervalHours,
            UpdatedAtUtc = nowUtc.ToUniversalTime()
        };
    }

    public void Update(
        bool dailySummaryEnabled,
        int dailySummaryHourLocal,
        string timeZoneId,
        bool criticalAlertsEnabled,
        bool webhookEnabled,
        string? webhookUrl,
        int minRepeatIntervalHours,
        DateTimeOffset nowUtc)
    {
        if (dailySummaryHourLocal < 0 || dailySummaryHourLocal > 23)
        {
            throw new DomainValidationException("Die Stunde der täglichen Zusammenfassung muss zwischen 0 und 23 liegen.");
        }

        if (minRepeatIntervalHours < 1 || minRepeatIntervalHours > 168)
        {
            throw new DomainValidationException("Der Mindestabstand für wiederholte Meldungen muss zwischen 1 und 168 Stunden liegen.");
        }

        var normalizedTz = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId.Trim();
        if (normalizedTz.Length > MaxTimeZoneIdLength)
        {
            throw new DomainValidationException($"Zeitzonen-ID darf maximal {MaxTimeZoneIdLength} Zeichen lang sein.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(normalizedTz, out _))
        {
            throw new DomainValidationException($"Unbekannte Zeitzonen-ID '{normalizedTz}'.");
        }

        string? normalizedWebhookUrl = null;
        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            normalizedWebhookUrl = webhookUrl.Trim();
            if (normalizedWebhookUrl.Length > MaxWebhookUrlLength)
            {
                throw new DomainValidationException($"Webhook-URL darf maximal {MaxWebhookUrlLength} Zeichen lang sein.");
            }

            if (!Uri.TryCreate(normalizedWebhookUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || !string.IsNullOrEmpty(uri.UserInfo))
            {
                throw new DomainValidationException(
                    "Webhook-URL muss eine gültige HTTP(S)-Adresse ohne eingebettete Zugangsdaten sein.");
            }
        }

        if (webhookEnabled && normalizedWebhookUrl is null)
        {
            throw new DomainValidationException("Für aktivierte Webhook-Benachrichtigungen ist eine gültige Webhook-URL erforderlich.");
        }

        DailySummaryEnabled = dailySummaryEnabled;
        DailySummaryHourLocal = dailySummaryHourLocal;
        TimeZoneId = normalizedTz;
        CriticalAlertsEnabled = criticalAlertsEnabled;
        WebhookEnabled = webhookEnabled;
        WebhookUrl = normalizedWebhookUrl;
        MinRepeatIntervalHours = minRepeatIntervalHours;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }
}
