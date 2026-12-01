using PersephonesSentinel.Application.Abstractions;

namespace PersephonesSentinel.Api.Background;

/// <summary>
/// Periodic server-side automatic backup scheduler (PS-DA-001, PS-DA-006).
/// </summary>
public sealed class BackupSchedulerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BackupOptions _options;
    private readonly ILogger<BackupSchedulerService> _logger;

    public BackupSchedulerService(
        IServiceScopeFactory scopeFactory,
        BackupOptions options,
        ILogger<BackupSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.AutoBackupEnabled)
        {
            _logger.LogInformation("Automatic backup scheduler is disabled via configuration.");
            return;
        }

        var interval = TimeSpan.FromHours(_options.GetEffectiveIntervalHours());
        _logger.LogInformation(
            "Automatic backup scheduler active (interval: {IntervalHours}h, retention: {RetentionCount}).",
            _options.GetEffectiveIntervalHours(),
            _options.GetEffectiveRetentionCount());

        using var timer = new PeriodicTimer(interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var backupManager = scope.ServiceProvider.GetRequiredService<IBackupManager>();
                var created = await backupManager.CreateBackupAsync(stoppingToken);
                _logger.LogInformation("Scheduled backup created: {FileName} ({SizeBytes} bytes)", created.FileName, created.SizeBytes);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Scheduled automatic backup failed.");
            }
        }
    }
}
