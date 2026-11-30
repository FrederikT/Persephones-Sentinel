using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Domain.Entities;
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
            notes: request.Notes);

        await _plantRepository.SaveChangesAsync(cancellationToken);
        return PlantService.MapCareEvent(careEvent, fertilizer?.Name);
    }

    public async Task<CareEventDto> UpdateAsync(
        Guid careEventId,
        UpdateCareEventRequest request,
        CancellationToken cancellationToken)
    {
        var careEvent = await _careEventRepository.GetByIdAsync(careEventId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        Fertilizer? fertilizer = null;
        if (request.FertilizerId.HasValue)
        {
            fertilizer = await _fertilizerRepository.GetByIdAsync(request.FertilizerId.Value, cancellationToken)
                ?? throw new EntityNotFoundException("Dünger", request.FertilizerId.Value);
        }

        careEvent.Update(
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

        await _careEventRepository.SaveChangesAsync(cancellationToken);
        return PlantService.MapCareEvent(careEvent, fertilizer?.Name);
    }

    public async Task<CareEventDto> CancelAsync(
        Guid careEventId,
        CancelCareEventRequest? request,
        CancellationToken cancellationToken)
    {
        var careEvent = await _careEventRepository.GetByIdAsync(careEventId, cancellationToken)
            ?? throw new EntityNotFoundException("Pflegeereignis", careEventId);

        careEvent.Cancel(request?.Reason, _clock.UtcNow);
        await _careEventRepository.SaveChangesAsync(cancellationToken);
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
            if (!plantsById.ContainsKey(plantId))
            {
                throw new EntityNotFoundException("Pflanze", plantId);
            }
        }

        // Validate referenced fertilizers up front
        var fertilizerIds = request.Items
            .Select(i => i.FertilizerId ?? request.DefaultFertilizerId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var fertilizersById = new Dictionary<Guid, Fertilizer>();
        foreach (var fertId in fertilizerIds)
        {
            var fert = await _fertilizerRepository.GetByIdAsync(fertId, cancellationToken)
                ?? throw new EntityNotFoundException("Dünger", fertId);
            fertilizersById[fertId] = fert;
        }

        var nowUtc = _clock.UtcNow;
        var createdDtos = new List<CareEventDto>(request.Items.Count);

        foreach (var item in request.Items)
        {
            var plant = plantsById[item.PlantId];
            var effectiveFertilizerId = item.FertilizerId ?? request.DefaultFertilizerId;
            var effectiveDosage = string.IsNullOrWhiteSpace(item.DosageText)
                ? request.DefaultDosageText
                : item.DosageText;
            var effectiveNotes = string.IsNullOrWhiteSpace(item.Notes)
                ? request.DefaultNotes
                : item.Notes;

            var careEvent = plant.RecordCareEvent(
                eventType: request.EventType,
                occurredAtUtc: request.OccurredAtUtc,
                nowUtc: nowUtc,
                waterAmountMl: item.WaterAmountMl,
                fertilizerId: effectiveFertilizerId,
                dosageText: effectiveDosage,
                notes: effectiveNotes);

            var fertName = effectiveFertilizerId.HasValue
                ? fertilizersById[effectiveFertilizerId.Value].Name
                : null;
            createdDtos.Add(PlantService.MapCareEvent(careEvent, fertName));
        }

        await _plantRepository.SaveChangesAsync(cancellationToken);
        return new BulkCareEventsResult(createdDtos.Count, createdDtos);
    }
}
