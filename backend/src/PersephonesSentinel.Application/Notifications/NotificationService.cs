using System.Text;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Tasks;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Notifications;

public sealed class NotificationService
{
    private static readonly SemaphoreSlim DispatchGate = new(1, 1);

    private readonly INotificationRepository _repository;
    private readonly CareTaskService _taskService;
    private readonly IReadOnlyList<INotificationChannel> _channels;
    private readonly IClock _clock;

    public NotificationService(
        INotificationRepository repository,
        CareTaskService taskService,
        IEnumerable<INotificationChannel> channels,
        IClock clock)
    {
        _repository = repository;
        _taskService = taskService;
        _channels = channels.ToList();
        _clock = clock;
    }

    public async Task<NotificationPreferenceDto> GetPreferencesAsync(CancellationToken cancellationToken)
    {
        var pref = await GetOrCreatePreferenceAsync(cancellationToken);
        return MapPreference(pref);
    }

    public async Task<NotificationPreferenceDto> UpdatePreferencesAsync(
        UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken)
    {
        var pref = await GetOrCreatePreferenceAsync(cancellationToken);
        pref.Update(
            request.DailySummaryEnabled,
            request.DailySummaryHourLocal,
            request.TimeZoneId,
            request.CriticalAlertsEnabled,
            request.WebhookEnabled,
            request.WebhookUrl,
            request.MinRepeatIntervalHours,
            _clock.UtcNow);

        await _repository.SaveChangesAsync(cancellationToken);
        return MapPreference(pref);
    }

    public async Task<IReadOnlyList<NotificationRecordDto>> ListNotificationsAsync(
        bool unreadOnly,
        int limit,
        CancellationToken cancellationToken)
    {
        var clamped = Math.Clamp(limit, 1, 100);
        var records = await _repository.ListRecentAsync(unreadOnly, clamped, cancellationToken);
        return records.Select(MapRecord).ToList();
    }

    public async Task<NotificationRecordDto> MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        var record = await _repository.GetByIdAsync(id, cancellationToken);
        if (record is null)
        {
            throw new EntityNotFoundException("Benachrichtigung", id);
        }

        record.MarkRead(_clock.UtcNow);
        await _repository.SaveChangesAsync(cancellationToken);
        return MapRecord(record);
    }

    public Task<int> MarkAllReadAsync(CancellationToken cancellationToken) =>
        _repository.MarkAllReadAsync(_clock.UtcNow, cancellationToken);

    /// <summary>
    /// Evaluates due tasks and dispatches daily summary and/or opt-in critical alerts with deduplication (PS-NT-002..009).
    /// Serialized via DispatchGate and persists records before external delivery so cancellation/failures never lose dedup state.
    /// </summary>
    public async Task<NotificationDispatchResultDto> EvaluateAndDispatchAsync(
        bool forceDailySummary,
        CancellationToken cancellationToken)
    {
        await DispatchGate.WaitAsync(cancellationToken);
        try
        {
            var pref = await GetOrCreatePreferenceAsync(cancellationToken);
            var nowUtc = _clock.UtcNow;
            var dueTasks = await _taskService.ListTasksAsync(includeSnoozed: false, cancellationToken);

            var created = new List<NotificationRecord>();
            var suppressed = 0;

            // 1) Opt-in critical immediate alerts (PS-NT-003, PS-NT-008) with batched dedup lookup
            if (pref.CriticalAlertsEnabled)
            {
                var criticalTasks = dueTasks.Where(t => t.Priority == TaskPriority.Critical).ToList();
                if (criticalTasks.Count > 0)
                {
                    var dedupCutoff = nowUtc.AddHours(-pref.MinRepeatIntervalHours);
                    var candidateKeys = criticalTasks
                        .Select(t => $"critical:{t.PlantId}:{t.Category}")
                        .Distinct(StringComparer.Ordinal)
                        .ToList();

                    var recentKeys = await _repository.GetRecentDeduplicationKeysAsync(
                        candidateKeys,
                        dedupCutoff,
                        cancellationToken);

                    foreach (var task in criticalTasks)
                    {
                        var dedupKey = $"critical:{task.PlantId}:{task.Category}";
                        if (recentKeys.Contains(dedupKey))
                        {
                            suppressed++;
                            continue;
                        }

                        var record = NotificationRecord.Create(
                            NotificationType.CriticalAlert,
                            TaskPriority.Critical,
                            dedupKey,
                            $"Kritisch: {task.PlantLabel} – {task.Title}",
                            $"{task.Reason} ({task.DataBasisLabel})",
                            nowUtc,
                            task.PlantId,
                            task.Category);

                        await _repository.AddNotificationAsync(record, cancellationToken);
                        created.Add(record);
                    }
                }
            }

            // 2) Daily summary (PS-NT-002, PS-NT-008)
            if (pref.DailySummaryEnabled || forceDailySummary)
            {
                var localNow = ConvertToPreferenceTime(nowUtc, pref.TimeZoneId);
                var isPastScheduledHour = localNow.Hour >= pref.DailySummaryHourLocal;

                if (forceDailySummary || isPastScheduledHour)
                {
                    var dedupKey = $"daily:{localNow:yyyy-MM-dd}";
                    var sinceUtc = nowUtc.AddHours(-36);
                    var alreadySentToday = await _repository.ExistsRecentWithKeyAsync(dedupKey, sinceUtc, cancellationToken);

                    if (alreadySentToday)
                    {
                        suppressed++;
                    }
                    else if (dueTasks.Count > 0 || forceDailySummary)
                    {
                        var highestPriority = dueTasks.Count > 0
                            ? dueTasks.Max(t => t.Priority)
                            : TaskPriority.Info;

                        var summaryMessage = BuildDailySummaryMessage(dueTasks);
                        var record = NotificationRecord.Create(
                            NotificationType.DailySummary,
                            highestPriority,
                            dedupKey,
                            $"Tägliche Pflegezusammenfassung ({localNow:dd.MM.yyyy}) – {dueTasks.Count} Aufgabe(n)",
                            summaryMessage,
                            nowUtc);

                        await _repository.AddNotificationAsync(record, cancellationToken);
                        created.Add(record);
                    }
                }
            }

            if (created.Count > 0)
            {
                // Persist deduplication records BEFORE external channel I/O.
                await _repository.SaveChangesAsync(cancellationToken);

                var anyDeliveryRecorded = false;
                foreach (var record in created)
                {
                    if (await DeliverToChannelsAsync(pref, record, cancellationToken))
                    {
                        anyDeliveryRecorded = true;
                    }
                }

                if (anyDeliveryRecorded)
                {
                    await _repository.SaveChangesAsync(cancellationToken);
                }
            }

            return new NotificationDispatchResultDto(
                created.Count,
                suppressed,
                created.Select(MapRecord).ToList());
        }
        finally
        {
            DispatchGate.Release();
        }
    }

    private async Task<bool> DeliverToChannelsAsync(
        NotificationPreference pref,
        NotificationRecord record,
        CancellationToken cancellationToken)
    {
        var anyAttempted = false;
        var anySucceeded = false;
        var errors = new List<string>();

        foreach (var channel in _channels)
        {
            var outcome = await channel.DeliverAsync(pref, record, cancellationToken);
            if (!outcome.Attempted)
            {
                continue;
            }

            anyAttempted = true;
            if (outcome.Delivered)
            {
                anySucceeded = true;
            }
            else if (!string.IsNullOrWhiteSpace(outcome.Error))
            {
                errors.Add(outcome.Error);
            }
        }

        if (anyAttempted)
        {
            record.RecordWebhookOutcome(anySucceeded, errors.Count > 0 ? string.Join(" | ", errors) : null);
        }

        return anyAttempted;
    }

    private async Task<NotificationPreference> GetOrCreatePreferenceAsync(CancellationToken cancellationToken)
    {
        var pref = await _repository.GetPreferenceAsync(cancellationToken);
        if (pref is not null)
        {
            return pref;
        }

        pref = NotificationPreference.CreateDefault(_clock.UtcNow);
        await _repository.AddPreferenceAsync(pref, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return pref;
    }

    private static DateTimeOffset ConvertToPreferenceTime(DateTimeOffset utcNow, string timeZoneId)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var tz))
        {
            return TimeZoneInfo.ConvertTime(utcNow, tz);
        }

        return utcNow;
    }

    private static string BuildDailySummaryMessage(IReadOnlyList<CareTaskDto> dueTasks)
    {
        if (dueTasks.Count == 0)
        {
            return "Aktuell stehen keine fälligen Pflege- oder Kontrollaufgaben an.";
        }

        var sb = new StringBuilder();
        var criticalCount = dueTasks.Count(t => t.Priority == TaskPriority.Critical);
        var waterCount = dueTasks.Count(t => t.Priority == TaskPriority.CareRecommended);
        var checkCount = dueTasks.Count(t => t.Priority == TaskPriority.Check);
        var infoCount = dueTasks.Count(t => t.Priority == TaskPriority.Info);

        sb.Append($"Übersicht: {criticalCount} kritisch, {waterCount} Pflege empfohlen, {checkCount} Kontrolle, {infoCount} Information.");

        foreach (var task in dueTasks.Take(12))
        {
            sb.AppendLine();
            sb.Append($"• [{FormatPriorityDe(task.Priority)}] {task.PlantLabel}: {task.Title}");
        }

        if (dueTasks.Count > 12)
        {
            sb.AppendLine();
            sb.Append($"… und {dueTasks.Count - 12} weitere Aufgabe(n).");
        }

        return sb.ToString();
    }

    private static string FormatPriorityDe(TaskPriority priority) =>
        priority switch
        {
            TaskPriority.Critical => "Kritisch",
            TaskPriority.CareRecommended => "Pflege empfohlen",
            TaskPriority.Check => "Kontrolle",
            _ => "Information"
        };

    private static NotificationPreferenceDto MapPreference(NotificationPreference p) =>
        new(
            p.DailySummaryEnabled,
            p.DailySummaryHourLocal,
            p.TimeZoneId,
            p.CriticalAlertsEnabled,
            p.WebhookEnabled,
            p.WebhookUrl,
            p.MinRepeatIntervalHours,
            p.UpdatedAtUtc);

    private static NotificationRecordDto MapRecord(NotificationRecord r) =>
        new(
            r.Id,
            r.Type,
            r.Priority,
            r.PlantId,
            r.Category,
            r.Title,
            r.Message,
            r.CreatedAtUtc,
            r.IsRead,
            r.ReadAtUtc,
            r.DeliveredViaWebhook,
            r.DeliveryError);
}
