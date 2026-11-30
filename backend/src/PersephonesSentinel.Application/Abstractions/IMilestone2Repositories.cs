using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public interface ISpeciesProfileRepository
{
    Task<IReadOnlyList<SpeciesProfile>> SearchAsync(string? query, CancellationToken cancellationToken);
    Task<SpeciesProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<SpeciesProfile?> GetByBotanicalNameAsync(string botanicalName, CancellationToken cancellationToken);
    Task AddAsync(SpeciesProfile profile, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IContainerRepository
{
    Task<IReadOnlyList<PlantContainer>> ListAsync(CancellationToken cancellationToken);
    Task<PlantContainer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(PlantContainer container, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
