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

    Task<IReadOnlyList<string>> ListLocationsAsync(CancellationToken cancellationToken);

    Task AddAsync(Plant plant, CancellationToken cancellationToken);

    Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken);

    Task AddLocationHistoryAsync(LocationHistoryEntry entry, CancellationToken cancellationToken);

    Task AddProfileOverrideAsync(PlantProfileOverride profileOverride, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
