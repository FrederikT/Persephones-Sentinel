using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Application.Fertilizers;

public sealed class FertilizerService
{
    private readonly IFertilizerRepository _repository;
    private readonly IClock _clock;

    public FertilizerService(IFertilizerRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task<IReadOnlyList<FertilizerDto>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await _repository.ListAsync(cancellationToken);
        return items.Select(Map).ToList();
    }

    public async Task<FertilizerDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await _repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            throw new EntityNotFoundException("Dünger", id);
        }

        return Map(item);
    }

    public async Task<FertilizerDto> CreateAsync(
        CreateFertilizerRequest request,
        CancellationToken cancellationToken)
    {
        var fertilizer = Fertilizer.Create(
            request.Name,
            request.Type,
            request.NpkRatio,
            request.EffectDurationDays,
            request.DosageGuidance,
            request.Notes,
            _clock.UtcNow);

        await _repository.AddAsync(fertilizer, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Map(fertilizer);
    }

    public async Task<FertilizerDto> UpdateAsync(
        Guid id,
        UpdateFertilizerRequest request,
        CancellationToken cancellationToken)
    {
        var fertilizer = await _repository.GetByIdAsync(id, cancellationToken);
        if (fertilizer is null)
        {
            throw new EntityNotFoundException("Dünger", id);
        }

        fertilizer.Update(
            request.Name,
            request.Type,
            request.NpkRatio,
            request.EffectDurationDays,
            request.DosageGuidance,
            request.Notes,
            _clock.UtcNow);

        await _repository.SaveChangesAsync(cancellationToken);
        return Map(fertilizer);
    }

    public static FertilizerDto Map(Fertilizer f) =>
        new(
            f.Id,
            f.Name,
            f.Type,
            f.NpkRatio,
            f.EffectDurationDays,
            f.DosageGuidance,
            f.Notes,
            f.CreatedAtUtc,
            f.UpdatedAtUtc);
}
