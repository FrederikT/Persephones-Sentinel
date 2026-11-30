using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class CareTaskSnoozeRepository : ICareTaskSnoozeRepository
{
    private readonly SentinelDbContext _dbContext;

    public CareTaskSnoozeRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CareTaskSnooze>> ListActiveAsync(
        DateTimeOffset asOfUtc,
        CancellationToken cancellationToken)
    {
        var utcNow = asOfUtc.ToUniversalTime();
        return await _dbContext.CareTaskSnoozes
            .AsNoTracking()
            .Where(s => s.SnoozedUntilUtc > utcNow)
            .ToListAsync(cancellationToken);
    }

    public Task<CareTaskSnooze?> GetAsync(
        Guid plantId,
        CareTaskCategory category,
        CancellationToken cancellationToken) =>
        _dbContext.CareTaskSnoozes
            .FirstOrDefaultAsync(s => s.PlantId == plantId && s.Category == category, cancellationToken);

    public async Task AddAsync(CareTaskSnooze snooze, CancellationToken cancellationToken)
    {
        await _dbContext.CareTaskSnoozes.AddAsync(snooze, cancellationToken);
    }

    public async Task DeleteAsync(
        Guid plantId,
        CareTaskCategory category,
        CancellationToken cancellationToken)
    {
        await _dbContext.CareTaskSnoozes
            .Where(s => s.PlantId == plantId && s.Category == category)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}

public sealed class NotificationRepository : INotificationRepository
{
    private readonly SentinelDbContext _dbContext;

    public NotificationRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<NotificationPreference?> GetPreferenceAsync(CancellationToken cancellationToken) =>
        _dbContext.NotificationPreferences
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddPreferenceAsync(
        NotificationPreference preference,
        CancellationToken cancellationToken)
    {
        await _dbContext.NotificationPreferences.AddAsync(preference, cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationRecord>> ListRecentAsync(
        bool unreadOnly,
        int limit,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.NotificationRecords.AsNoTracking();
        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        return await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<NotificationRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.NotificationRecords.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public Task<bool> ExistsRecentWithKeyAsync(
        string deduplicationKey,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken)
    {
        var cutoff = sinceUtc.ToUniversalTime();
        return _dbContext.NotificationRecords
            .AsNoTracking()
            .AnyAsync(
                n => n.DeduplicationKey == deduplicationKey && n.CreatedAtUtc >= cutoff,
                cancellationToken);
    }

    public async Task<IReadOnlySet<string>> GetRecentDeduplicationKeysAsync(
        IReadOnlyCollection<string> keys,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var cutoff = sinceUtc.ToUniversalTime();
        var matched = await _dbContext.NotificationRecords
            .AsNoTracking()
            .Where(n => keys.Contains(n.DeduplicationKey) && n.CreatedAtUtc >= cutoff)
            .Select(n => n.DeduplicationKey)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new HashSet<string>(matched, StringComparer.Ordinal);
    }

    public async Task AddNotificationAsync(
        NotificationRecord record,
        CancellationToken cancellationToken)
    {
        await _dbContext.NotificationRecords.AddAsync(record, cancellationToken);
    }

    public Task<int> MarkAllReadAsync(DateTimeOffset readAtUtc, CancellationToken cancellationToken)
    {
        var utcRead = readAtUtc.ToUniversalTime();
        return _dbContext.NotificationRecords
            .Where(n => !n.IsRead)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.IsRead, true)
                    .SetProperty(n => n.ReadAtUtc, utcRead),
                cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
