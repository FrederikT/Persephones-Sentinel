using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class PlantPhotoRepository : IPlantPhotoRepository
{
    private readonly SentinelDbContext _dbContext;

    public PlantPhotoRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<PlantPhoto>> ListByPlantAsync(Guid plantId, CancellationToken cancellationToken)
    {
        var items = await _dbContext.PlantPhotos
            .AsNoTracking()
            .Where(p => p.PlantId == plantId)
            .ToListAsync(cancellationToken);

        return items
            .OrderByDescending(p => p.CapturedAtUtc)
            .ThenByDescending(p => p.UploadedAtUtc)
            .ToList();
    }

    public async Task<IReadOnlyList<PlantPhoto>> ListAllAsync(CancellationToken cancellationToken)
    {
        var items = await _dbContext.PlantPhotos
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return items
            .OrderByDescending(p => p.CapturedAtUtc)
            .ThenByDescending(p => p.UploadedAtUtc)
            .ToList();
    }

    public Task<PlantPhoto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.PlantPhotos.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetPrimaryPhotoIdsForPlantsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken)
    {
        if (plantIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var rows = await _dbContext.PlantPhotos
            .AsNoTracking()
            .Where(p => plantIds.Contains(p.PlantId))
            .Select(p => new { p.Id, p.PlantId, p.CapturedAtUtc, p.UploadedAtUtc })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.PlantId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.CapturedAtUtc)
                    .ThenByDescending(r => r.UploadedAtUtc)
                    .First().Id);
    }

    public async Task AddAsync(PlantPhoto photo, CancellationToken cancellationToken) =>
        await _dbContext.PlantPhotos.AddAsync(photo, cancellationToken);

    public Task RemoveAsync(PlantPhoto photo, CancellationToken cancellationToken)
    {
        _dbContext.PlantPhotos.Remove(photo);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
