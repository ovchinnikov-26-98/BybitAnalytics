using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

public interface IPumpEventRepository
{
    Task<IReadOnlyList<PumpEvent>> GetAsync(
        string? symbol,
        PumpEventType? eventType,
        DateTimeOffset? start,
        DateTimeOffset? end,
        CancellationToken cancellationToken);

    Task<PumpEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task CreateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken);

    Task UpdateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

