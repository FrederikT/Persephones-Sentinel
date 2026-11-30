using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class SpeciesProfileRepository : ISpeciesProfileRepository
{
    private readonly SentinelDbContext _dbContext;

    public SpeciesProfileRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SpeciesProfile>> SearchAsync(
        string? query,
        CancellationToken cancellationToken)
    {
        var profiles = await _dbContext.SpeciesProfiles
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            profiles = profiles
                .Where(p =>
                    p.BotanicalName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(p.CommonNameDe) &&
                     p.CommonNameDe.Contains(term, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        return profiles
            .OrderBy(p => p.CommonNameDe ?? p.BotanicalName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<SpeciesProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.SpeciesProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<SpeciesProfile?> GetByBotanicalNameAsync(
        string botanicalName,
        CancellationToken cancellationToken)
    {
        var normalized = botanicalName.Trim().ToLowerInvariant();
        return await _dbContext.SpeciesProfiles
            .FirstOrDefaultAsync(p => p.BotanicalName.ToLower() == normalized, cancellationToken);
    }

    public Task AddAsync(SpeciesProfile profile, CancellationToken cancellationToken) =>
        _dbContext.SpeciesProfiles.AddAsync(profile, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}

public sealed class ContainerRepository : IContainerRepository
{
    private readonly SentinelDbContext _dbContext;

    public ContainerRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<PlantContainer>> ListAsync(CancellationToken cancellationToken)
    {
        var containers = await _dbContext.Containers
            .AsNoTrackingWithIdentityResolution()
            .AsSplitQuery()
            .Include(c => c.Plants)
                .ThenInclude(p => p.SpeciesProfile)
            .Include(c => c.Plants)
                .ThenInclude(p => p.ProfileOverride)
            .ToListAsync(cancellationToken);

        return containers
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<PlantContainer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.Containers
            .Include(c => c.Plants)
                .ThenInclude(p => p.SpeciesProfile)
            .Include(c => c.Plants)
                .ThenInclude(p => p.ProfileOverride)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task AddAsync(PlantContainer container, CancellationToken cancellationToken) =>
        _dbContext.Containers.AddAsync(container, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
