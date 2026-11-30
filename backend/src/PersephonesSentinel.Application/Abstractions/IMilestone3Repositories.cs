using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Application.Abstractions;

public interface IFertilizerRepository
{
    Task<IReadOnlyList<Fertilizer>> ListAsync(CancellationToken cancellationToken);
    Task<Fertilizer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Fertilizer fertilizer, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ICareEventRepository
{
    Task<CareEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
