using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public interface IFertilizerRepository
{
    Task<IReadOnlyList<Fertilizer>> ListAsync(CancellationToken cancellationToken);
    Task<Fertilizer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Fertilizer>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task AddAsync(Fertilizer fertilizer, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ICareEventRepository
{
    Task<Guid?> GetPlantIdByEventIdAsync(Guid careEventId, CancellationToken cancellationToken);
}
