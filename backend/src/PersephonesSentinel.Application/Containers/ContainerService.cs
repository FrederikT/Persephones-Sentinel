using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;
using PersephonesSentinel.Domain.Services;

namespace PersephonesSentinel.Application.Containers;

public sealed class ContainerService
{
    private readonly IContainerRepository _repository;
    private readonly IClock _clock;

    public ContainerService(IContainerRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task<IReadOnlyList<ContainerDto>> ListAsync(CancellationToken cancellationToken)
    {
        var containers = await _repository.ListAsync(cancellationToken);
        return containers.Select(Map).ToList();
    }

    public async Task<ContainerDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var container = await _repository.GetByIdAsync(id, cancellationToken);
        if (container is null)
        {
            throw new EntityNotFoundException("Pflanzgefäß", id);
        }

        return Map(container);
    }

    public async Task<ContainerDto> CreateAsync(
        CreateContainerRequest request,
        CancellationToken cancellationToken)
    {
        var container = PlantContainer.Create(
            request.Name,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            _clock.UtcNow);

        await _repository.AddAsync(container, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Map(container);
    }

    public async Task<ContainerDto> UpdateAsync(
        Guid id,
        UpdateContainerRequest request,
        CancellationToken cancellationToken)
    {
        var container = await _repository.GetByIdAsync(id, cancellationToken);
        if (container is null)
        {
            throw new EntityNotFoundException("Pflanzgefäß", id);
        }

        container.Update(
            request.Name,
            request.LocationName,
            request.SubstrateType,
            request.SubstrateNotes,
            request.Notes,
            _clock.UtcNow);

        await _repository.SaveChangesAsync(cancellationToken);
        return Map(container);
    }

    public static ContainerDto Map(PlantContainer container)
    {
        var conflict = PlantCareEvaluator.EvaluateContainerConflicts(container);
        var members = container.Plants
            .OrderBy(p => p.IsArchived)
            .ThenBy(p => p.GetPrimaryLabel(), StringComparer.OrdinalIgnoreCase)
            .Select(p => new ContainerPlantMemberDto(
                p.Id,
                p.GetPrimaryLabel(),
                p.GetSecondaryLabel(),
                p.IsArchived,
                PlantCareEvaluator.ResolveEffectiveProfile(p).MoisturePreference))
            .ToList();

        return new ContainerDto(
            container.Id,
            container.Name,
            container.LocationName,
            container.SubstrateType,
            container.SubstrateNotes,
            container.Notes,
            container.CreatedAtUtc,
            container.UpdatedAtUtc,
            new ContainerConflictDto(conflict.HasConflict, conflict.ConflictSummary, conflict.ConflictingPreferences),
            members);
    }
}
