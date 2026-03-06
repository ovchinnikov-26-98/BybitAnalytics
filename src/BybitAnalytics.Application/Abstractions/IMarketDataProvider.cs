using BybitAnalytics.Application.Contracts;

namespace BybitAnalytics.Application.Abstractions;

public interface IMarketDataProvider
{
    Task<IReadOnlyList<RawCandleSlice>> GetKlinesAsync(
        string symbol,
        string interval,
        DateTimeOffset startTime,
        DateTimeOffset? endTime,
        CancellationToken cancellationToken);

    Task<OrderBookDepth?> GetOrderBookAsync(
        string symbol,
        CancellationToken cancellationToken);
}

