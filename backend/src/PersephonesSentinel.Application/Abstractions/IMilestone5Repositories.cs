using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Abstractions;

public interface ICareTaskSnoozeRepository
{
    Task<IReadOnlyList<CareTaskSnooze>> ListActiveAsync(DateTimeOffset asOfUtc, CancellationToken cancellationToken);
    Task<CareTaskSnooze?> GetAsync(Guid plantId, CareTaskCategory category, CancellationToken cancellationToken);
    Task AddAsync(CareTaskSnooze snooze, CancellationToken cancellationToken);
    Task DeleteAsync(Guid plantId, CareTaskCategory category, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface INotificationRepository
{
    Task<NotificationPreference?> GetPreferenceAsync(CancellationToken cancellationToken);
    Task AddPreferenceAsync(NotificationPreference preference, CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificationRecord>> ListRecentAsync(
        bool unreadOnly,
        int limit,
        CancellationToken cancellationToken);
    Task<NotificationRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsRecentWithKeyAsync(
        string deduplicationKey,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken);
    Task<IReadOnlySet<string>> GetRecentDeduplicationKeysAsync(
        IReadOnlyCollection<string> keys,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken);
    Task AddNotificationAsync(NotificationRecord record, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(DateTimeOffset readAtUtc, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed record NotificationDeliveryResult(bool Attempted, bool Delivered, string? Error);

public interface INotificationChannel
{
    Task<NotificationDeliveryResult> DeliverAsync(
        NotificationPreference preference,
        NotificationRecord notification,
        CancellationToken cancellationToken);
}
