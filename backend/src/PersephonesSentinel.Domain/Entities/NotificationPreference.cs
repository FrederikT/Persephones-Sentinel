using System.Net;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class NotificationPreference
{
    public static readonly Guid DefaultSingletonId = new("00000000-0000-0000-0000-000000000001");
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
            Id = DefaultSingletonId,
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
                || !string.IsNullOrEmpty(uri.UserInfo)
                || IsBlockedWebhookHost(uri.Host))
            {
                throw new DomainValidationException(
                    "Webhook-URL muss eine gültige HTTP(S)-Adresse ohne Zugangsdaten und ohne Loopback-/Link-Local-/Metadata-Ziel sein.");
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

    public static bool IsBlockedWebhookHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return true;
        }

        var trimmed = host.Trim().Trim('[', ']');
        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(trimmed, out var ip) && IsBlockedWebhookIp(ip);
    }

    public static bool IsBlockedWebhookIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (IPAddress.IsLoopback(ip)
            || ip.Equals(IPAddress.Any)
            || ip.Equals(IPAddress.IPv6Any)
            || ip.IsIPv6LinkLocal
            || ip.IsIPv6Multicast)
        {
            return true;
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4)
        {
            // 0.0.0.0/8, 127.0.0.0/8, 169.254.0.0/16 (link-local / cloud metadata), 224.0.0.0/4 (multicast)
            if (bytes[0] == 0
                || bytes[0] == 127
                || (bytes[0] == 169 && bytes[1] == 254)
                || bytes[0] >= 224)
            {
                return true;
            }
        }

        return false;
    }
}
