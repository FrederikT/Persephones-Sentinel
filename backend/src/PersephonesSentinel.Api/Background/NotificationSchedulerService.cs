using PersephonesSentinel.Application.Notifications;

namespace PersephonesSentinel.Api.Background;

/// <summary>
/// Server-side background scheduler for daily summaries and opt-in critical alerts
/// without requiring an open browser tab (PS-NT-009, ADR 0005).
/// </summary>
public sealed class NotificationSchedulerService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationSchedulerService> _logger;

    public NotificationSchedulerService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<NotificationSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var rawEnabled = _configuration["Sentinel:Notifications:SchedulerEnabled"];
        var enabled = string.IsNullOrWhiteSpace(rawEnabled)
            || !bool.TryParse(rawEnabled, out var parsed)
            || parsed;

        if (!enabled)
        {
            return;
        }

        // Brief initial delay after startup before the first scheduled evaluation.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
                var result = await service.EvaluateAndDispatchAsync(forceDailySummary: false, stoppingToken);
                if (result.CreatedCount > 0)
                {
                    _logger.LogInformation(
                        "Benachrichtigungs-Scheduler hat {CreatedCount} Meldung(en) erzeugt ({SuppressedCount} Duplikate unterdrückt).",
                        result.CreatedCount,
                        result.SuppressedDuplicateCount);
                }

                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fehler beim Ausführen des Benachrichtigungs-Schedulers.");
                try
                {
                    if (!await timer.WaitForNextTickAsync(stoppingToken))
                    {
                        break;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
