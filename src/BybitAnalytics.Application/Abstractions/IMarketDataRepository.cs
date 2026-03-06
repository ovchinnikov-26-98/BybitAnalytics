using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

public interface IMarketDataRepository
{
    Task UpsertCandlesAsync(IEnumerable<Candle> candles, CancellationToken cancellationToken);

    Task UpsertOrderBookSnapshotsAsync(IEnumerable<OrderBookSnapshot> snapshots, CancellationToken cancellationToken);

    Task UpsertVolumeAnomaliesAsync(IEnumerable<VolumeAnomaly> anomalies, CancellationToken cancellationToken);

    Task UpsertVelocityMetricsAsync(IEnumerable<VelocityMetrics> metrics, CancellationToken cancellationToken);

    Task UpsertLiquidityDrainEventsAsync(IEnumerable<LiquidityDrainEvent> events, CancellationToken cancellationToken);

    Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, string interval, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderBookSnapshot>> GetOrderBookSnapshotsAsync(string symbol, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken);

    Task<IReadOnlyList<VolumeAnomaly>> GetVolumeAnomaliesAsync(string symbol, string interval, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken);

    /// <summary>
    /// Получает список всех уникальных символов, по которым есть свечи за указанный период.
    /// </summary>
    Task<IReadOnlyList<string>> GetSymbolsWithDataAsync(string interval, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);
}

