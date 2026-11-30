using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class PlantRepository : IPlantRepository
{
    private readonly SentinelDbContext _dbContext;

    public PlantRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Plant>> ListAsync(
        string? search,
        string? location,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        IQueryable<Plant> query = _dbContext.Plants
            .AsNoTracking()
            .Include(p => p.CareEvents);

        if (!includeArchived)
        {
            query = query.Where(p => !p.IsArchived);
        }

        if (!string.IsNullOrWhiteSpace(location))
        {
            var normalizedLocation = location.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.LocationName != null && p.LocationName.ToLower() == normalizedLocation);
        }

        var plants = await query.ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            plants = plants
                .Where(p =>
                    ContainsIgnoreCase(p.Nickname, term) ||
                    ContainsIgnoreCase(p.CommonName, term) ||
                    ContainsIgnoreCase(p.SpeciesName, term) ||
                    ContainsIgnoreCase(p.LocationName, term))
                .ToList();
        }

        return plants;
    }

    public Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.Plants
            .Include(p => p.CareEvents)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<string>> ListLocationsAsync(CancellationToken cancellationToken)
    {
        var locations = await _dbContext.Plants
            .AsNoTracking()
            .Where(p => p.LocationName != null && p.LocationName != "")
            .Select(p => p.LocationName!)
            .Distinct()
            .ToListAsync(cancellationToken);

        return locations
            .OrderBy(l => l, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task AddAsync(Plant plant, CancellationToken cancellationToken) =>
        _dbContext.Plants.AddAsync(plant, cancellationToken).AsTask();

    public Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken) =>
        _dbContext.CareEvents.AddAsync(careEvent, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) &&
        source.Contains(term, StringComparison.OrdinalIgnoreCase);
}
