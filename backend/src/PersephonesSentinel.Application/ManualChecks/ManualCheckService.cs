using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.ManualChecks;

public sealed class ManualCheckService
{
    private readonly IManualCheckRepository _manualCheckRepository;
    private readonly IPlantRepository _plantRepository;
    private readonly IContainerRepository _containerRepository;
    private readonly IClock _clock;

    public ManualCheckService(
        IManualCheckRepository manualCheckRepository,
        IPlantRepository plantRepository,
        IContainerRepository containerRepository,
        IClock clock)
    {
        _manualCheckRepository = manualCheckRepository;
        _plantRepository = plantRepository;
        _containerRepository = containerRepository;
        _clock = clock;
    }

    public async Task<ManualCheckDto> RecordAsync(
        RecordManualCheckRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PlantId.HasValue && request.ContainerId.HasValue)
        {
            throw new DomainValidationException(
                "Bitte entweder eine Pflanze oder ein gemeinsames Pflanzgefäß angeben, nicht beides gleichzeitig.");
        }

        if (request.PlantId.HasValue)
        {
            var plant = await _plantRepository.GetByIdAsync(request.PlantId.Value, cancellationToken);
            if (plant is null)
            {
                throw new EntityNotFoundException("Pflanze", request.PlantId.Value);
            }

            if (plant.IsArchived)
            {
                throw new DomainValidationException(
                    "Für eine archivierte Pflanze kann keine neue manuelle Feuchtigkeitskontrolle erfasst werden.");
            }

            if (request.Target == Domain.Enums.CareTarget.MossPole && !plant.HasMossPole)
            {
                throw new DomainValidationException(
                    "Für diese Pflanze ist kein Moosstab aktiviert. Eine Moosstab-Kontrolle ist erst nach Aktivierung möglich.");
            }
        }
        else if (request.ContainerId.HasValue)
        {
            var container = await _containerRepository.GetByIdAsync(request.ContainerId.Value, cancellationToken);
            if (container is null)
            {
                throw new EntityNotFoundException("Pflanzgefäß", request.ContainerId.Value);
            }
        }

        var check = ManualCheck.Create(
            request.PlantId,
            request.ContainerId,
            request.MoistureStatus,
            request.ObservedAtUtc,
            request.CheckMethod,
            request.Notes,
            _clock.UtcNow,
            request.Target);

        await _manualCheckRepository.AddAsync(check, cancellationToken);
        await _manualCheckRepository.SaveChangesAsync(cancellationToken);

        return Map(check);
    }

    public async Task<IReadOnlyList<ManualCheckDto>> ListForPlantAsync(
        Guid plantId,
        int limit,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null)
        {
            throw new EntityNotFoundException("Pflanze", plantId);
        }

        var clampedLimit = Math.Clamp(limit, 1, 100);
        var checks = await _manualCheckRepository.ListForPlantAsync(
            plant.Id,
            plant.ContainerId,
            clampedLimit,
            cancellationToken);

        return checks.Select(Map).ToList();
    }

    public static ManualCheckDto Map(ManualCheck c) =>
        new(
            c.Id,
            c.PlantId,
            c.ContainerId,
            c.ObservedAtUtc,
            c.RecordedAtUtc,
            c.CheckMethod,
            c.MoistureStatus,
            c.Notes,
            c.Target);
}
