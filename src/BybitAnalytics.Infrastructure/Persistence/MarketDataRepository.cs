using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BybitAnalytics.Infrastructure.Persistence;

public sealed class MarketDataRepository : IMarketDataRepository
{
    private readonly IServiceScopeFactory _scopeFactory;

    public MarketDataRepository(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task UpsertCandlesAsync(IEnumerable<Candle> candles, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var items = candles.ToList();
        if (items.Count == 0)
        {
            return;
        }

        foreach (var group in items.GroupBy(c => new { c.Symbol, c.Interval }))
        {
            var openTimes = group.Select(c => c.OpenTime).ToList();

            var existing = await context.Candles
                .Where(c => c.Symbol == group.Key.Symbol && c.Interval == group.Key.Interval && openTimes.Contains(c.OpenTime))
                .ToDictionaryAsync(c => c.OpenTime, cancellationToken);

            foreach (var candle in group)
            {
                if (existing.TryGetValue(candle.OpenTime, out var entity))
                {
                    entity.Open = candle.Open;
                    entity.High = candle.High;
                    entity.Low = candle.Low;
                    entity.Close = candle.Close;
                    entity.Volume = candle.Volume;
                    entity.Turnover = candle.Turnover;
                    entity.CloseTime = candle.CloseTime;
                }
                else
                {
                    candle.Id = Guid.NewGuid();
                    candle.CreatedAtUtc = DateTimeOffset.UtcNow;
                    context.Candles.Add(candle);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertOrderBookSnapshotsAsync(IEnumerable<OrderBookSnapshot> snapshots, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var items = snapshots.ToList();
        if (items.Count == 0)
        {
            return;
        }

        foreach (var group in items.GroupBy(s => s.Symbol))
        {
            var timestamps = group.Select(s => s.CapturedAt).ToList();
            var existing = await context.OrderBookSnapshots
                .Where(s => s.Symbol == group.Key && timestamps.Contains(s.CapturedAt))
                .ToDictionaryAsync(s => s.CapturedAt, cancellationToken);

            foreach (var snapshot in group)
            {
                if (existing.TryGetValue(snapshot.CapturedAt, out var entity))
                {
                    entity.BestBidPrice = snapshot.BestBidPrice;
                    entity.BestBidQuantity = snapshot.BestBidQuantity;
                    entity.BestAskPrice = snapshot.BestAskPrice;
                    entity.BestAskQuantity = snapshot.BestAskQuantity;
                    entity.BidAskSpread = snapshot.BidAskSpread;
                    entity.BidVolumeUsd = snapshot.BidVolumeUsd;
                    entity.AskVolumeUsd = snapshot.AskVolumeUsd;
                    entity.Imbalance = snapshot.Imbalance;
                }
                else
                {
                    snapshot.Id = Guid.NewGuid();
                    snapshot.CreatedAtUtc = DateTimeOffset.UtcNow;
                    context.OrderBookSnapshots.Add(snapshot);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertVolumeAnomaliesAsync(IEnumerable<VolumeAnomaly> anomalies, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var items = anomalies.ToList();
        if (items.Count == 0)
        {
            return;
        }

        foreach (var group in items.GroupBy(a => new { a.Symbol, a.Interval }))
        {
            var openTimes = group.Select(a => a.OpenTime).ToList();
            var existing = await context.VolumeAnomalies
                .Where(a => a.Symbol == group.Key.Symbol && a.Interval == group.Key.Interval && openTimes.Contains(a.OpenTime))
                .ToDictionaryAsync(a => a.OpenTime, cancellationToken);

            foreach (var anomaly in group)
            {
                if (existing.TryGetValue(anomaly.OpenTime, out var entity))
                {
                    entity.Volume = anomaly.Volume;
                    entity.ZScore = anomaly.ZScore;
                    entity.RollingAverage = anomaly.RollingAverage;
                    entity.RollingStandardDeviation = anomaly.RollingStandardDeviation;
                    entity.TriggerReason = anomaly.TriggerReason;
                    entity.DetectedAtUtc = anomaly.DetectedAtUtc;
                    entity.CandleId = anomaly.CandleId;
                }
                else
                {
                    anomaly.Id = Guid.NewGuid();
                    anomaly.DetectedAtUtc = DateTimeOffset.UtcNow;
                    context.VolumeAnomalies.Add(anomaly);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertVelocityMetricsAsync(IEnumerable<VelocityMetrics> metrics, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var items = metrics.ToList();
        if (items.Count == 0)
        {
            return;
        }

        foreach (var group in items.GroupBy(m => new { m.Symbol, m.Interval }))
        {
            var openTimes = group.Select(m => m.OpenTime).ToList();
            var existing = await context.VelocityMetrics
                .Where(m => m.Symbol == group.Key.Symbol && m.Interval == group.Key.Interval && openTimes.Contains(m.OpenTime))
                .ToDictionaryAsync(m => m.OpenTime, cancellationToken);

            foreach (var metric in group)
            {
                if (existing.TryGetValue(metric.OpenTime, out var entity))
                {
                    entity.PriceVelocity = metric.PriceVelocity;
                    entity.PriceAcceleration = metric.PriceAcceleration;
                    entity.VolumeVelocity = metric.VolumeVelocity;
                    entity.VolumeAcceleration = metric.VolumeAcceleration;
                    entity.CandleId = metric.CandleId;
                }
                else
                {
                    if (metric.Id == Guid.Empty)
                    {
                        metric.Id = Guid.NewGuid();
                    }
                    if (metric.CreatedAtUtc == default)
                    {
                        metric.CreatedAtUtc = DateTimeOffset.UtcNow;
                    }
                    context.VelocityMetrics.Add(metric);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertLiquidityDrainEventsAsync(IEnumerable<LiquidityDrainEvent> events, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var items = events.ToList();
        if (items.Count == 0)
        {
            return;
        }

        foreach (var group in items.GroupBy(e => e.Symbol))
        {
            // Для LiquidityDrainEvents используем уникальный индекс на StartTimeUtc и EndTimeUtc
            var existingIds = await context.LiquidityDrainEvents
                .Where(e => e.Symbol == group.Key)
                .Select(e => new { e.Id, e.StartTimeUtc, e.EndTimeUtc })
                .ToListAsync(cancellationToken);

            var existingDict = existingIds
                .GroupBy(e => new { e.StartTimeUtc, e.EndTimeUtc })
                .ToDictionary(g => g.Key, g => g.First().Id);

            foreach (var drainEvent in group)
            {
                var key = new { drainEvent.StartTimeUtc, drainEvent.EndTimeUtc };
                if (existingDict.TryGetValue(key, out var existingId))
                {
                    var entity = await context.LiquidityDrainEvents.FindAsync([existingId], cancellationToken);
                    if (entity != null)
                    {
                        entity.BidDrainSpeedPercentPerMinute = drainEvent.BidDrainSpeedPercentPerMinute;
                        entity.AskDrainSpeedPercentPerMinute = drainEvent.AskDrainSpeedPercentPerMinute;
                        entity.CostToMoveBidVelocityPercentPerMinute = drainEvent.CostToMoveBidVelocityPercentPerMinute;
                        entity.CostToMoveAskVelocityPercentPerMinute = drainEvent.CostToMoveAskVelocityPercentPerMinute;
                        entity.IsSignificant = drainEvent.IsSignificant;
                        entity.TriggerReason = drainEvent.TriggerReason;
                        entity.InitialBidDepth1Percent = drainEvent.InitialBidDepth1Percent;
                        entity.FinalBidDepth1Percent = drainEvent.FinalBidDepth1Percent;
                        entity.InitialAskDepth1Percent = drainEvent.InitialAskDepth1Percent;
                        entity.FinalAskDepth1Percent = drainEvent.FinalAskDepth1Percent;
                        entity.InitialCostToMoveBid1Percent = drainEvent.InitialCostToMoveBid1Percent;
                        entity.FinalCostToMoveBid1Percent = drainEvent.FinalCostToMoveBid1Percent;
                        entity.InitialCostToMoveAsk1Percent = drainEvent.InitialCostToMoveAsk1Percent;
                        entity.FinalCostToMoveAsk1Percent = drainEvent.FinalCostToMoveAsk1Percent;
                    }
                }
                else
                {
                    if (drainEvent.Id == Guid.Empty)
                    {
                        drainEvent.Id = Guid.NewGuid();
                    }
                    if (drainEvent.CreatedAtUtc == default)
                    {
                        drainEvent.CreatedAtUtc = DateTimeOffset.UtcNow;
                    }
                    context.LiquidityDrainEvents.Add(drainEvent);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, string interval, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = context.Candles
            .AsNoTracking()
            .Where(c => c.Symbol == symbol && c.Interval == interval);

        var startUtc = start?.ToUniversalTime();
        if (startUtc.HasValue)
        {
            query = query.Where(c => c.OpenTime >= startUtc.Value);
        }

        var endUtc = end?.ToUniversalTime();
        if (endUtc.HasValue)
        {
            query = query.Where(c => c.OpenTime <= endUtc.Value);
        }

        return await query
            .OrderBy(c => c.OpenTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrderBookSnapshot>> GetOrderBookSnapshotsAsync(string symbol, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = context.OrderBookSnapshots
            .AsNoTracking()
            .Where(s => s.Symbol == symbol);

        var startUtc = start?.ToUniversalTime();
        if (startUtc.HasValue)
        {
            query = query.Where(s => s.CapturedAt >= startUtc.Value);
        }

        var endUtc = end?.ToUniversalTime();
        if (endUtc.HasValue)
        {
            query = query.Where(s => s.CapturedAt <= endUtc.Value);
        }

        return await query
            .OrderBy(s => s.CapturedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<VolumeAnomaly>> GetVolumeAnomaliesAsync(string symbol, string interval, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = context.VolumeAnomalies
            .AsNoTracking()
            .Where(a => a.Symbol == symbol && a.Interval == interval);

        var startUtc = start?.ToUniversalTime();
        if (startUtc.HasValue)
        {
            query = query.Where(a => a.OpenTime >= startUtc.Value);
        }

        var endUtc = end?.ToUniversalTime();
        if (endUtc.HasValue)
        {
            query = query.Where(a => a.OpenTime <= endUtc.Value);
        }

        return await query
            .OrderBy(a => a.OpenTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetSymbolsWithDataAsync(string interval, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var symbols = await context.Candles
            .Where(c => c.Interval == interval && c.OpenTime >= start && c.OpenTime <= end)
            .Select(c => c.Symbol)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync(cancellationToken);

        return symbols;
    }
}

