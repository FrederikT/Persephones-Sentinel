using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Notifications;

public sealed class WebhookNotificationChannel : INotificationChannel
{
    private static readonly HttpClient SharedClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly ILogger<WebhookNotificationChannel> _logger;

    public WebhookNotificationChannel(ILogger<WebhookNotificationChannel> logger)
    {
        _logger = logger;
    }

    public async Task<NotificationDeliveryResult> DeliverAsync(
        NotificationPreference preference,
        NotificationRecord notification,
        CancellationToken cancellationToken)
    {
        if (!preference.WebhookEnabled || string.IsNullOrWhiteSpace(preference.WebhookUrl))
        {
            return new NotificationDeliveryResult(false, false, null);
        }

        if (!Uri.TryCreate(preference.WebhookUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return new NotificationDeliveryResult(true, false, "Ungültige Webhook-URL.");
        }

        try
        {
            var payload = new
            {
                service = "persephones-sentinel",
                type = notification.Type.ToString(),
                priority = notification.Priority.ToString(),
                title = notification.Title,
                message = notification.Message,
                plantId = notification.PlantId,
                category = notification.Category?.ToString(),
                createdAtUtc = notification.CreatedAtUtc
            };

            using var response = await SharedClient.PostAsJsonAsync(uri, payload, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return new NotificationDeliveryResult(true, true, null);
            }

            var statusError = $"Webhook-Endpunkt antwortete mit HTTP {(int)response.StatusCode}.";
            _logger.LogWarning(
                "Webhook-Zustellung an Host {Host} fehlgeschlagen: HTTP {StatusCode}.",
                uri.Host,
                (int)response.StatusCode);
            return new NotificationDeliveryResult(true, false, statusError);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Webhook-Zustellung an Host {Host} fehlgeschlagen.", uri.Host);
            return new NotificationDeliveryResult(true, false, "Webhook-Endpunkt nicht erreichbar oder Timeout.");
        }
    }
}
