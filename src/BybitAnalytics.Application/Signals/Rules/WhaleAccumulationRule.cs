using System.Text.Json;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Signals.Rules;

/// <summary>
/// Правило для детекции накопления китов (Whale Accumulation).
/// Срабатывает при появлении и росте крупных ордеров в стакане.
/// </summary>
public sealed class WhaleAccumulationRule : ISignalRule
{
    private sealed record OrderBookLevel(decimal Price, decimal Quantity);

    private readonly ILogger<WhaleAccumulationRule> _logger;

    /// <summary>
    /// Минимальный размер ордера для уровня Observation (в % от общего объема стакана).
    /// </summary>
    private const decimal ObservationWhaleThresholdPercent = 1.0m;

    /// <summary>
    /// Минимальный размер ордера для уровня Warning (в % от общего объема стакана).
    /// </summary>
    private const decimal WarningWhaleThresholdPercent = 2.0m;

    /// <summary>
    /// Минимальный размер ордера для уровня Entry (в % от общего объема стакана).
    /// </summary>
    private const decimal EntryWhaleThresholdPercent = 3.0m;

    /// <summary>
    /// Минимальная асимметрия Bid/Ask для уровня Entry (отношение крупных ордеров на одной стороне).
    /// </summary>
    private const decimal EntryBidAskAsymmetryThreshold = 2.5m;

    /// <summary>
    /// Временное окно для анализа (минуты).
    /// </summary>
    private const int AnalysisWindowMinutes = 30;

    public string RuleName => "WhaleAccumulation";

    public WhaleAccumulationRule(ILogger<WhaleAccumulationRule> logger)
    {
        _logger = logger;
    }

    public Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken = default)
    {
        var recentSnapshots = context.OrderBookSnapshots
            .Where(s => s.CapturedAtUtc >= context.AnalysisTimeUtc.AddMinutes(-AnalysisWindowMinutes))
            .OrderBy(s => s.CapturedAtUtc)
            .ToList();

        if (recentSnapshots.Count < 2)
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        try
        {
            var latestSnapshot = recentSnapshots.Last();

            // Анализируем крупные ордера в последнем снимке
            var analysisResult = AnalyzeLargeOrders(latestSnapshot);
            if (analysisResult == null)
            {
                return Task.FromResult(SignalRuleResult.NotTriggered());
            }

            // Анализируем тренд накопления
            var accumulationTrend = AnalyzeAccumulationTrend(recentSnapshots);

            var (level, confidence, reason) = CalculateSignalLevel(analysisResult, accumulationTrend);

            if (level.HasValue)
            {
                var metrics = CreateMetrics(analysisResult, accumulationTrend, latestSnapshot);

                _logger.LogDebug(
                    "WhaleAccumulation сработало для {Symbol}: {Level}, {Confidence}%, {LargeOrdersPercent:F1}%",
                    context.Symbol,
                    level.Value,
                    confidence,
                    analysisResult.LargeOrdersPercent);

                return Task.FromResult(SignalRuleResult.Triggered(
                    level.Value,
                    reason,
                    confidence,
                    latestSnapshot.CapturedAtUtc,
                    null,
                    metrics));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка анализа крупных ордеров для {Symbol}", context.Symbol);
        }

        return Task.FromResult(SignalRuleResult.NotTriggered());
    }

    /// <summary>
    /// Анализирует крупные ордера в снимке стакана.
    /// </summary>
    private WhaleAnalysisResult? AnalyzeLargeOrders(OrderBookDepthSnapshot snapshot)
    {
        var largeBids = FindLargeOrders(snapshot.BidsJson, snapshot.TotalBidVolume, ObservationWhaleThresholdPercent);
        var largeAsks = FindLargeOrders(snapshot.AsksJson, snapshot.TotalAskVolume, ObservationWhaleThresholdPercent);

        if (largeBids.Count == 0 && largeAsks.Count == 0)
        {
            return null;
        }

        // Корректный расчет объемов (в базовой валюте)
        var totalLargeBidVolume = largeBids.Sum(o => o.Quantity);
        var totalLargeAskVolume = largeAsks.Sum(o => o.Quantity);
        var totalVolume = snapshot.TotalBidVolume + snapshot.TotalAskVolume;

        if (totalVolume == 0)
        {
            return null;
        }

        var largeOrdersPercent = (totalLargeBidVolume + totalLargeAskVolume) / totalVolume * 100m;
        var bidAskAsymmetry = totalLargeAskVolume == 0 ?
            (totalLargeBidVolume > 0 ? decimal.MaxValue : 1m) :
            totalLargeBidVolume / totalLargeAskVolume;

        return new WhaleAnalysisResult(
            LargeOrdersPercent: largeOrdersPercent,
            LargeBids: largeBids,
            LargeAsks: largeAsks,
            TotalLargeBidVolume: totalLargeBidVolume,
            TotalLargeAskVolume: totalLargeAskVolume,
            BidAskAsymmetry: bidAskAsymmetry
        );
    }

    /// <summary>
    /// Находит крупные ордера в стакане.
    /// </summary>
    private List<OrderBookLevel> FindLargeOrders(string json, decimal totalSideVolume, decimal thresholdPercent)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<OrderBookLevel>();
        }

        try
        {
            var levels = JsonSerializer.Deserialize<List<OrderBookLevel>>(json);
            if (levels?.Count == 0)
            {
                return new List<OrderBookLevel>();
            }

            // Порог для крупных ордеров
            var thresholdVolume = totalSideVolume * thresholdPercent / 100m;

            return levels
                .Where(level => level.Quantity >= thresholdVolume)
                .ToList();
        }
        catch (JsonException)
        {
            // Логируем проблему с форматом, но не падаем
            return new List<OrderBookLevel>();
        }
    }

    /// <summary>
    /// Анализирует тренд накопления крупных ордеров во времени.
    /// </summary>
    private decimal AnalyzeAccumulationTrend(List<OrderBookDepthSnapshot> snapshots)
    {
        if (snapshots.Count < 3)
        {
            return 0m;
        }

        var largeOrderVolumes = new List<decimal>();

        // Анализируем тренд именно крупных ордеров
        foreach (var snapshot in snapshots)
        {
            var analysis = AnalyzeLargeOrders(snapshot);
            if (analysis != null)
            {
                largeOrderVolumes.Add(analysis.TotalLargeBidVolume + analysis.TotalLargeAskVolume);
            }
        }

        if (largeOrderVolumes.Count < 2)
        {
            return 0m;
        }

        // Линейная регрессия для определения тренда
        var x = Enumerable.Range(0, largeOrderVolumes.Count).Select(i => (decimal)i).ToArray();
        var y = largeOrderVolumes.ToArray();

        var trend = CalculateLinearTrend(x, y);
        return trend; // % изменения в минуту
    }

    /// <summary>
    /// Рассчитывает линейный тренд методом наименьших квадратов.
    /// </summary>
    private static decimal CalculateLinearTrend(decimal[] x, decimal[] y)
    {
        if (x.Length != y.Length || x.Length < 2)
        {
            return 0m;
        }

        var n = x.Length;
        var sumX = x.Sum();
        var sumY = y.Sum();
        var sumXY = x.Zip(y, (a, b) => a * b).Sum();
        var sumX2 = x.Sum(a => a * a);

        var denominator = n * sumX2 - sumX * sumX;
        if (denominator == 0)
        {
            return 0m;
        }

        var slope = (n * sumXY - sumX * sumY) / denominator;

        // Конвертируем в % изменения в минуту
        var avgY = sumY / n;
        return avgY > 0 ? slope / avgY * 100m : 0m;
    }

    /// <summary>
    /// Рассчитывает уровень сигнала, уверенность и причину на основе анализа крупных ордеров.
    /// </summary>
    private (SignalLevel? Level, decimal Confidence, string Reason) CalculateSignalLevel(
        WhaleAnalysisResult analysis,
        decimal accumulationTrend)
    {
        var largeOrdersPercent = analysis.LargeOrdersPercent;
        var bidAskAsymmetry = analysis.BidAskAsymmetry;
        var isBidHeavy = bidAskAsymmetry >= EntryBidAskAsymmetryThreshold;
        var isAskHeavy = bidAskAsymmetry <= 1m / EntryBidAskAsymmetryThreshold;

        SignalLevel? level = null;
        decimal confidence = 0m;
        string reason = string.Empty;

        if (largeOrdersPercent >= EntryWhaleThresholdPercent)
        {
            if (isBidHeavy || isAskHeavy)
            {
                level = SignalLevel.Entry;
                var side = isBidHeavy ? "bid" : "ask";
                confidence = Math.Min(90m, 60m + largeOrdersPercent * 5m + (accumulationTrend > 0 ? 10m : 0m));
                reason = $"Критическое накопление: {largeOrdersPercent:F1}% в крупных ордерах, асимметрия {side} {Math.Max(bidAskAsymmetry, 1m / bidAskAsymmetry):F1}x";
            }
            else if (accumulationTrend > 0.1m)
            {
                level = SignalLevel.Warning;
                confidence = Math.Min(75m, 50m + largeOrdersPercent * 5m + accumulationTrend * 20m);
                reason = $"Активное накопление: {largeOrdersPercent:F1}% в крупных ордерах, тренд +{accumulationTrend:F1}%/мин";
            }
        }
        else if (largeOrdersPercent >= WarningWhaleThresholdPercent || accumulationTrend > 0.05m)
        {
            level = SignalLevel.Warning;
            confidence = Math.Min(70m, 40m + largeOrdersPercent * 8m + Math.Max(0m, accumulationTrend) * 30m);
            reason = $"Крупные ордера: {largeOrdersPercent:F1}% объема";
            if (accumulationTrend > 0)
            {
                reason += $", тренд +{accumulationTrend:F1}%/мин";
            }
        }
        else if (largeOrdersPercent >= ObservationWhaleThresholdPercent)
        {
            level = SignalLevel.Observation;
            confidence = Math.Min(55m, 20m + largeOrdersPercent * 10m);
            reason = $"Появление крупных ордеров: {largeOrdersPercent:F1}% объема";
        }

        // Добавляем информацию о количестве ордеров
        if (level.HasValue)
        {
            reason += $", {analysis.LargeBids.Count} bid и {analysis.LargeAsks.Count} ask";
        }

        return (level, confidence, reason);
    }

    /// <summary>
    /// Создает словарь метрик для анализа крупных ордеров.
    /// </summary>
    private Dictionary<string, object> CreateMetrics(
        WhaleAnalysisResult analysis,
        decimal accumulationTrend,
        OrderBookDepthSnapshot snapshot)
    {
        return new Dictionary<string, object>
        {
            ["LargeOrdersPercent"] = analysis.LargeOrdersPercent,
            ["LargeBidOrdersCount"] = analysis.LargeBids.Count,
            ["LargeAskOrdersCount"] = analysis.LargeAsks.Count,
            ["TotalLargeBidVolume"] = analysis.TotalLargeBidVolume,
            ["TotalLargeAskVolume"] = analysis.TotalLargeAskVolume,
            ["BidAskAsymmetry"] = analysis.BidAskAsymmetry,
            ["AccumulationTrendPercentPerMinute"] = accumulationTrend,
            ["BestBidPrice"] = snapshot.BestBidPrice,
            ["BestAskPrice"] = snapshot.BestAskPrice,
            ["SpreadPercent"] = (snapshot.BestAskPrice - snapshot.BestBidPrice) / snapshot.BestBidPrice * 100m
        };
    }

    /// <summary>
    /// Результат анализа крупных ордеров в стакане.
    /// </summary>
    private record WhaleAnalysisResult(
        decimal LargeOrdersPercent,
        List<OrderBookLevel> LargeBids,
        List<OrderBookLevel> LargeAsks,
        decimal TotalLargeBidVolume,
        decimal TotalLargeAskVolume,
        decimal BidAskAsymmetry
    );
}
