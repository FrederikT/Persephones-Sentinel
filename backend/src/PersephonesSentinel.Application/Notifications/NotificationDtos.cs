using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Notifications;

public sealed record NotificationPreferenceDto(
    bool DailySummaryEnabled,
    int DailySummaryHourLocal,
    string TimeZoneId,
    bool CriticalAlertsEnabled,
    bool WebhookEnabled,
    string? WebhookUrl,
    int MinRepeatIntervalHours,
    DateTimeOffset UpdatedAtUtc);

public sealed record UpdateNotificationPreferenceRequest(
    bool DailySummaryEnabled,
    int DailySummaryHourLocal,
    string TimeZoneId,
    bool CriticalAlertsEnabled,
    bool WebhookEnabled,
    string? WebhookUrl,
    int MinRepeatIntervalHours);

public sealed record NotificationRecordDto(
    Guid Id,
    NotificationType Type,
    TaskPriority Priority,
    Guid? PlantId,
    CareTaskCategory? Category,
    string Title,
    string Message,
    DateTimeOffset CreatedAtUtc,
    bool IsRead,
    DateTimeOffset? ReadAtUtc,
    bool DeliveredViaWebhook,
    string? DeliveryError);

public sealed record NotificationDispatchResultDto(
    int CreatedCount,
    int SuppressedDuplicateCount,
    IReadOnlyList<NotificationRecordDto> CreatedNotifications);
