using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

public interface IOrderBookDepthRepository
{
    Task StoreSnapshotsAsync(IEnumerable<OrderBookDepthSnapshot> snapshots, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderBookDepthSnapshot>> GetSnapshotsAsync(
        string symbol,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default);
}

