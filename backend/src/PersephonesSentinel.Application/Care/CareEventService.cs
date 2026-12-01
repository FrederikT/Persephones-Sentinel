using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Care;

public sealed class CareEventService
{
    public const int MaxBulkItems = 200;

    private readonly IPlantRepository _plantRepository;
    private readonly ICareEventRepository _careEventRepository;
    private readonly IFertilizerRepository _fertilizerRepository;
    private readonly IClock _clock;

    public CareEventService(
        IPlantRepository plantRepository,
        ICareEventRepository careEventRepository,
        IFertilizerRepository fertilizerRepository,
        IClock clock)
    {
        _plantRepository = plantRepository;
        _careEventRepository = careEventRepository;
        _fertilizerRepository = fertilizerRepository;
        _clock = clock;
    }

    public async Task<CareEventDto> RecordAsync(
        Guid plantId,
        CreateCareEventRequest request,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflanze", plantId);

        Fertilizer? fertilizer = null;
        if (request.FertilizerId.HasValue)
        {
            fertilizer = await _fertilizerRepository.GetByIdAsync(request.FertilizerId.Value, cancellationToken)
                ?? throw new EntityNotFoundException("Dünger", request.FertilizerId.Value);
        }

        var careEvent = plant.RecordCareEvent(
            eventType: request.EventType,
            occurredAtUtc: request.OccurredAtUtc,
            nowUtc: _clock.UtcNow,
            waterAmountMl: request.WaterAmountMl,
            fertilizerId: request.FertilizerId,
            dosageText: request.DosageText,
            repottingPreFertilized: request.RepottingPreFertilized,
            preFertilizedDurationWeeks: request.PreFertilizedDurationWeeks,
            newSubstrateType: request.NewSubstrateType,
            customEventLabel: request.CustomEventLabel,
            notes: request.Notes,
            target: request.Target);

        await _plantRepository.SaveChangesAsync(cancellationToken);
        return PlantService.MapCareEvent(careEvent, fertilizer?.Name);
    }

    public async Task<CareEventDto> UpdateAsync(
        Guid careEventId,
        UpdateCareEventRequest request,
        CancellationToken cancellationToken)
    {
        var plantId = await _careEventRepository.GetPlantIdByEventIdAsync(careEventId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflanze", plantId);

        Fertilizer? fertilizer = null;
        if (request.FertilizerId.HasValue)
        {
            fertilizer = await _fertilizerRepository.GetByIdAsync(request.FertilizerId.Value, cancellationToken)
                ?? throw new EntityNotFoundException("Dünger", request.FertilizerId.Value);
        }

        var careEvent = plant.UpdateCareEvent(
            careEventId: careEventId,
            occurredAtUtc: request.OccurredAtUtc,
            waterAmountMl: request.WaterAmountMl,
            fertilizerId: request.FertilizerId,
            dosageText: request.DosageText,
            repottingPreFertilized: request.RepottingPreFertilized,
            preFertilizedDurationWeeks: request.PreFertilizedDurationWeeks,
            newSubstrateType: request.NewSubstrateType,
            customEventLabel: request.CustomEventLabel,
            notes: request.Notes,
            nowUtc: _clock.UtcNow);

        await _plantRepository.SaveChangesAsync(cancellationToken);
        return PlantService.MapCareEvent(careEvent, fertilizer?.Name);
    }

    public async Task<CareEventDto> CancelAsync(
        Guid careEventId,
        CancelCareEventRequest? request,
        CancellationToken cancellationToken)
    {
        var plantId = await _careEventRepository.GetPlantIdByEventIdAsync(careEventId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflanze", plantId);

        var careEvent = plant.CancelCareEvent(careEventId, request?.Reason, _clock.UtcNow);
        await _plantRepository.SaveChangesAsync(cancellationToken);
        return PlantService.MapCareEvent(careEvent, careEvent.Fertilizer?.Name);
    }

    public async Task<BulkCareEventsResult> RecordBulkAsync(
        BulkCareEventsRequest? request,
        CancellationToken cancellationToken)
    {
        if (request?.Items is null || request.Items.Count == 0)
        {
            throw new DomainValidationException("Eine Sammelaktion muss mindestens eine Pflanze enthalten.");
        }

        if (request.EventType is not (CareEventType.Watering or CareEventType.Fertilizing))
        {
            throw new DomainValidationException(
                "Sammelaktionen unterstützen aktuell Gießen (Watering) und Düngen (Fertilizing).");
        }

        if (request.Items.Count > MaxBulkItems)
        {
            throw new DomainValidationException(
                $"Eine Sammelaktion kann maximal {MaxBulkItems} Pflanzen gleichzeitig verarbeiten.");
        }

        if (request.Items.Any(i => i is null || i.PlantId == Guid.Empty))
        {
            throw new DomainValidationException("Jeder Eintrag der Sammelaktion benötigt eine gültige Pflanzen-ID.");
        }

        var distinctPlantIds = request.Items.Select(i => i.PlantId).Distinct().ToList();
        if (distinctPlantIds.Count != request.Items.Count)
        {
            throw new DomainValidationException("Dieselbe Pflanze darf in einer Sammelaktion nicht doppelt vorkommen.");
        }

        var plants = await _plantRepository.GetByIdsAsync(distinctPlantIds, cancellationToken);
        var plantsById = plants.ToDictionary(p => p.Id);

        foreach (var plantId in distinctPlantIds)
        {
            if (!plantsById.TryGetValue(plantId, out var targetPlant))
            {
                throw new EntityNotFoundException("Pflanze", plantId);
            }

            if (request.Target == CareTarget.MossPole && !targetPlant.HasMossPole)
            {
                throw new DomainValidationException(
                    $"Pflanze „{targetPlant.GetPrimaryLabel()}“ hat keinen aktivierten Moosstab – Sammelaktion abgebrochen.");
            }
        }

        // Batch-load referenced fertilizers (only for Fertilizing)
        var fertilizersById = new Dictionary<Guid, Fertilizer>();
        if (request.EventType == CareEventType.Fertilizing)
        {
            var fertilizerIds = request.Items
                .Select(i => i.FertilizerId ?? request.DefaultFertilizerId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            if (fertilizerIds.Count > 0)
            {
                var fertilizers = await _fertilizerRepository.GetByIdsAsync(fertilizerIds, cancellationToken);
                fertilizersById = fertilizers.ToDictionary(f => f.Id);

                foreach (var fertId in fertilizerIds)
                {
                    if (!fertilizersById.ContainsKey(fertId))
                    {
                        throw new EntityNotFoundException("Dünger", fertId);
                    }
                }
            }
        }

        var nowUtc = _clock.UtcNow;
        var createdDtos = new List<CareEventDto>(request.Items.Count);

        foreach (var item in request.Items)
        {
            var plant = plantsById[item.PlantId];
            var isFertilizing = request.EventType == CareEventType.Fertilizing;
            var effectiveFertilizerId = isFertilizing ? (item.FertilizerId ?? request.DefaultFertilizerId) : null;
            var effectiveDosage = isFertilizing
                ? (string.IsNullOrWhiteSpace(item.DosageText) ? request.DefaultDosageText : item.DosageText)
                : null;
            var effectiveWaterAmount = request.EventType == CareEventType.Watering ? item.WaterAmountMl : null;
            var effectiveNotes = string.IsNullOrWhiteSpace(item.Notes)
                ? request.DefaultNotes
                : item.Notes;

            var careEvent = plant.RecordCareEvent(
                eventType: request.EventType,
                occurredAtUtc: request.OccurredAtUtc,
                nowUtc: nowUtc,
                waterAmountMl: effectiveWaterAmount,
                fertilizerId: effectiveFertilizerId,
                dosageText: effectiveDosage,
                notes: effectiveNotes,
                target: request.Target);

            var fertName = effectiveFertilizerId.HasValue
                ? fertilizersById[effectiveFertilizerId.Value].Name
                : null;
            createdDtos.Add(PlantService.MapCareEvent(careEvent, fertName));
        }

        await _plantRepository.SaveChangesAsync(cancellationToken);
        return new BulkCareEventsResult(createdDtos.Count, createdDtos);
    }
}
