using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Notifications;

public sealed class WebhookNotificationChannel : INotificationChannel
{
    private const long MaxResponseBytes = 64 * 1024;

    private static readonly HttpClient SharedClient = CreateHardenedHttpClient();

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
            || !string.IsNullOrEmpty(uri.UserInfo)
            || NotificationPreference.IsBlockedWebhookHost(uri.Host))
        {
            return new NotificationDeliveryResult(true, false, "Ungültige oder blockierte Webhook-URL.");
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

            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = JsonContent.Create(payload)
            };

            using var response = await SharedClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            _logger.LogWarning("Webhook-Zustellung an Host {Host} fehlgeschlagen ({ErrorType}).", uri.Host, ex.GetType().Name);
            return new NotificationDeliveryResult(true, false, "Webhook-Endpunkt nicht erreichbar, blockiert oder Timeout.");
        }
    }

    private static HttpClient CreateHardenedHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromSeconds(5),
            ConnectCallback = async (context, ct) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
                IPAddress? allowedAddress = null;

                foreach (var address in addresses)
                {
                    if (NotificationPreference.IsBlockedWebhookIp(address))
                    {
                        throw new InvalidOperationException(
                            "Webhook-Ziel löst auf eine blockierte Loopback-, Link-Local- oder Metadata-Adresse auf.");
                    }

                    allowedAddress ??= address;
                }

                if (allowedAddress is null)
                {
                    throw new HttpRequestException("Webhook-Host konnte nicht aufgelöst werden.");
                }

                var socket = new Socket(allowedAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true
                };

                try
                {
                    await socket.ConnectAsync(allowedAddress, context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };

        return new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = MaxResponseBytes
        };
    }
}
