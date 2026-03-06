using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Services;

public sealed class PumpEventService
{
    private readonly IPumpEventRepository _repository;

    public PumpEventService(IPumpEventRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<PumpEvent>> GetAsync(
        string? symbol,
        PumpEventType? eventType,
        DateTimeOffset? start,
        DateTimeOffset? end,
        CancellationToken cancellationToken) =>
        _repository.GetAsync(symbol, eventType, start?.ToUniversalTime(), end?.ToUniversalTime(), cancellationToken);

    public Task<PumpEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _repository.GetByIdAsync(id, cancellationToken);

    public async Task<PumpEvent> CreateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken)
    {
        pumpEvent.Id = pumpEvent.Id == Guid.Empty ? Guid.NewGuid() : pumpEvent.Id;
        pumpEvent.StartTimeUtc = pumpEvent.StartTimeUtc.ToUniversalTime();
        pumpEvent.EndTimeUtc = pumpEvent.EndTimeUtc.ToUniversalTime();
        pumpEvent.CreatedAtUtc = DateTimeOffset.UtcNow;
        pumpEvent.UpdatedAtUtc = pumpEvent.CreatedAtUtc;

        await _repository.CreateAsync(pumpEvent, cancellationToken);
        return pumpEvent;
    }

    public async Task<PumpEvent?> UpdateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken)
    {
        var existing = await _repository.GetByIdAsync(pumpEvent.Id, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        existing.Symbol = pumpEvent.Symbol.ToUpperInvariant();
        existing.InstrumentType = pumpEvent.InstrumentType;
        existing.EventType = pumpEvent.EventType;
        existing.StartTimeUtc = pumpEvent.StartTimeUtc.ToUniversalTime();
        existing.EndTimeUtc = pumpEvent.EndTimeUtc.ToUniversalTime();
        existing.PriceChangePercent = pumpEvent.PriceChangePercent;
        existing.VolumeChangePercent = pumpEvent.VolumeChangePercent;
        existing.Source = pumpEvent.Source;
        existing.Notes = pumpEvent.Notes;
        existing.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _repository.UpdateAsync(existing, cancellationToken);
        return existing;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        _repository.DeleteAsync(id, cancellationToken);
}

