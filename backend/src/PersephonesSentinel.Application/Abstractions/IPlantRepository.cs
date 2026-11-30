using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public interface IPlantRepository
{
    Task<IReadOnlyList<Plant>> ListAsync(
        string? search,
        string? location,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Loads tracked plant root rows without hydrating CareEvents history (intended for atomic bulk inserts).
    /// </summary>
    Task<IReadOnlyList<Plant>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListLocationsAsync(CancellationToken cancellationToken);

    Task AddAsync(Plant plant, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
