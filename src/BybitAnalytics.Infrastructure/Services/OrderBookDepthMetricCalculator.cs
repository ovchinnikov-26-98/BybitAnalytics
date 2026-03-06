using System.Diagnostics;
using System.Text.Json;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Infrastructure.Services;

public static class OrderBookDepthMetricCalculator
{
    private sealed record Level(decimal Price, decimal Quantity);

    public static OrderBookDepthSnapshot Calculate(
        string symbol,
        DateTimeOffset timestamp,
        IReadOnlyList<(decimal Price, decimal Quantity)> bidLevels,
        IReadOnlyList<(decimal Price, decimal Quantity)> askLevels,
        ILogger? logger = null)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Валидация входных данных
            if (string.IsNullOrWhiteSpace(symbol))
            {
                throw new ArgumentException("Symbol cannot be null or empty", nameof(symbol));
            }

            if (bidLevels == null || askLevels == null)
            {
                throw new ArgumentNullException("Bid and ask levels cannot be null");
            }

            // Логирование начала расчета
            logger?.LogDebug("🔍 Начинаем расчет метрик стакана для {Symbol}. Bids: {BidCount}, Asks: {AskCount}",
                symbol, bidLevels.Count, askLevels.Count);

            var bids = bidLevels.OrderByDescending(l => l.Price).ToList();
            var asks = askLevels.OrderBy(l => l.Price).ToList();

            if (bids.Count == 0 || asks.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Order book must contain at least one bid and one ask level. Bids: {bids.Count}, Asks: {asks.Count}");
            }

            var bestBid = bids[0];
            var bestAsk = asks[0];
            var midPrice = (bestBid.Price + bestAsk.Price) / 2m;

            // Базовые метрики спреда
            var spread = bestAsk.Price - bestBid.Price;
            var spreadPct = midPrice > 0 ? spread / midPrice * 100m : 0m;

            // Объемы и соотношения
            var totalBidVolume = bids.Sum(l => l.Quantity);
            var totalAskVolume = asks.Sum(l => l.Quantity);
            var bidAskRatio = totalAskVolume == 0 ? 0 : totalBidVolume / totalAskVolume;

            // Дополнительные метрики объема
            var avgBidVolume = bids.Average(l => l.Quantity);
            var avgAskVolume = asks.Average(l => l.Quantity);
            var maxBidVolume = bids.Max(l => l.Quantity);
            var maxAskVolume = asks.Max(l => l.Quantity);

            // Глубина стакана на разных уровнях
            var bidDepth01 = SumWithinPercent(bids, bestBid.Price, 0.1m, true);
            var askDepth01 = SumWithinPercent(asks, bestAsk.Price, 0.1m, false);
            var bidDepth05 = SumWithinPercent(bids, bestBid.Price, 0.5m, true);
            var askDepth05 = SumWithinPercent(asks, bestAsk.Price, 0.5m, false);
            var bidDepth1 = SumWithinPercent(bids, bestBid.Price, 1m, true);
            var askDepth1 = SumWithinPercent(asks, bestAsk.Price, 1m, false);

            // Стоимость движения цены
            var costBid1 = CostToMove(bids, bestBid.Price, 1m, true);
            var costAsk1 = CostToMove(asks, bestAsk.Price, 1m, false);
            var costBid05 = CostToMove(bids, bestBid.Price, 0.5m, true);
            var costAsk05 = CostToMove(asks, bestAsk.Price, 0.5m, false);

            // Имбаланс стакана
            var imbalance01 = CalculateImbalance(bidDepth01, askDepth01);
            var imbalance05 = CalculateImbalance(bidDepth05, askDepth05);
            var imbalance1 = CalculateImbalance(bidDepth1, askDepth1);

            // Концентрация ликвидности
            var bidConcentration = CalculateConcentration(bids, totalBidVolume);
            var askConcentration = CalculateConcentration(asks, totalAskVolume);

            var snapshot = new OrderBookDepthSnapshot
            {
                Id = Guid.NewGuid(),
                Symbol = symbol,
                CapturedAtUtc = timestamp.ToUniversalTime(),

                // Базовые цены и спред
                BestBidPrice = bestBid.Price,
                BestAskPrice = bestAsk.Price,
                SpreadAbsolute = spread,
                SpreadPercent = spreadPct,

                // Объемы
                TotalBidVolume = totalBidVolume,
                TotalAskVolume = totalAskVolume,
                BidAskRatio = bidAskRatio,

                // Глубина стакана
                BidDepth01Percent = bidDepth01,
                AskDepth01Percent = askDepth01,
                BidDepth05Percent = bidDepth05,
                AskDepth05Percent = askDepth05,
                BidDepth1Percent = bidDepth1,
                AskDepth1Percent = askDepth1,

                // Стоимость движения
                CostToMoveBid1Percent = costBid1,
                CostToMoveAsk1Percent = costAsk1,

                // Сырые данные
                BidsJson = JsonSerializer.Serialize(bids.Select(l => new Level(l.Price, l.Quantity))),
                AsksJson = JsonSerializer.Serialize(asks.Select(l => new Level(l.Price, l.Quantity))),
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            stopwatch.Stop();

            // Логирование результатов
            logger?.LogDebug(
                "✅ Расчет метрик стакана для {Symbol} завершен за {ElapsedMs}ms. " +
                "Спред: {SpreadPct:F4}%, Объем: B{TotalBidVolume:F2}/A{TotalAskVolume:F2}, " +
                "Имбаланс: {Imbalance05:F2}, Стоимость движения: ${CostBid1:F2}/${CostAsk1:F2}",
                symbol, stopwatch.ElapsedMilliseconds, spreadPct, totalBidVolume, totalAskVolume,
                imbalance05, costBid1, costAsk1);

            return snapshot;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger?.LogWarning(ex, "❌ Ошибка при расчете метрик стакана для {Symbol}", symbol);
            throw;
        }
    }

    private static decimal SumWithinPercent(
        IEnumerable<(decimal Price, decimal Quantity)> levels,
        decimal basePrice,
        decimal percent,
        bool isBid)
    {
        var threshold = basePrice * percent / 100m;

        if (isBid)
        {
            return levels.Where(l => basePrice - l.Price <= threshold && l.Price <= basePrice)
                        .Sum(l => l.Quantity);
        }
        else
        {
            return levels.Where(l => l.Price - basePrice <= threshold && l.Price >= basePrice)
                        .Sum(l => l.Quantity);
        }
    }

    private static decimal CostToMove(
        IEnumerable<(decimal Price, decimal Quantity)> levels,
        decimal basePrice,
        decimal percent,
        bool isBid)
    {
        var threshold = isBid ? basePrice * (1m - percent / 100m) : basePrice * (1m + percent / 100m);
        decimal cost = 0m;

        foreach (var level in levels)
        {
            if (isBid)
            {
                if (level.Price < threshold)
                    break;
            }
            else
            {
                if (level.Price > threshold)
                    break;
            }

            cost += level.Price * level.Quantity;
        }

        return cost;
    }

    private static decimal CalculateImbalance(decimal bidDepth, decimal askDepth)
    {
        if (bidDepth + askDepth == 0)
            return 0m;

        return (bidDepth - askDepth) / (bidDepth + askDepth);
    }

    private static decimal CalculateConcentration(
        List<(decimal Price, decimal Quantity)> levels,
        decimal totalVolume)
    {
        if (levels.Count == 0 || totalVolume == 0)
            return 0m;

        // Рассчитываем концентрацию ликвидности в топ-5 уровнях
        var top5Volume = levels.Take(5).Sum(l => l.Quantity);
        return top5Volume / totalVolume;
    }

    /// <summary>
    /// Дополнительный метод для быстрой проверки качества стакана.
    /// </summary>
    public static bool IsQualityOrderBook(
        OrderBookDepthSnapshot snapshot,
        decimal minVolume = 1000m,
        decimal maxSpreadPercent = 1m)
    {
        if (snapshot == null)
            return false;

        var volumeOk = snapshot.TotalBidVolume >= minVolume && snapshot.TotalAskVolume >= minVolume;
        var spreadOk = snapshot.SpreadPercent <= maxSpreadPercent;
        var levelsOk = !string.IsNullOrEmpty(snapshot.BidsJson) && !string.IsNullOrEmpty(snapshot.AsksJson);

        return volumeOk && spreadOk && levelsOk;
    }
}

