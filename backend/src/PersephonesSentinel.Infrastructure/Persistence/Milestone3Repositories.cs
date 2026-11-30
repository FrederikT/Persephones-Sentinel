using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class FertilizerRepository : IFertilizerRepository
{
    private readonly SentinelDbContext _dbContext;

    public FertilizerRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Fertilizer>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await _dbContext.Fertilizers
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return items
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<Fertilizer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.Fertilizers.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Fertilizer>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await _dbContext.Fertilizers
            .AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .ToListAsync(cancellationToken);
    }

    public Task AddAsync(Fertilizer fertilizer, CancellationToken cancellationToken) =>
        _dbContext.Fertilizers.AddAsync(fertilizer, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}

public sealed class CareEventRepository : ICareEventRepository
{
    private readonly SentinelDbContext _dbContext;

    public CareEventRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Guid?> GetPlantIdByEventIdAsync(Guid careEventId, CancellationToken cancellationToken)
    {
        return await _dbContext.CareEvents
            .AsNoTracking()
            .Where(e => e.Id == careEventId)
            .Select(e => (Guid?)e.PlantId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
