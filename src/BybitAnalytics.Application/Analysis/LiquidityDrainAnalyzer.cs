using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Анализирует скорость истощения ликвидности в стакане на основе snapshots.
/// </summary>
public sealed class LiquidityDrainAnalyzer
{
    private readonly IOrderBookDepthRepository _repository;
    private readonly ILogger<LiquidityDrainAnalyzer> _logger;

    /// <summary>
    /// Порог для истощения глубины (в процентах за минуту).
    /// Для глубины отрицательные значения означают ухудшение ликвидности.
    /// </summary>
    private const decimal DepthDrainThresholdPercentPerMinute = -3m;

    /// <summary>
    /// Порог для увеличения cost-to-move (в процентах за минуту).
    /// Положительные значения означают ухудшение ликвидности.
    /// </summary>
    private const decimal CostIncreaseThresholdPercentPerMinute = 5m;

    /// <summary>
    /// Размер анализируемого окна в минутах (непересекающиеся окна).
    /// </summary>
    private const int AnalysisWindowMinutes = 10;

    /// <summary>
    /// Минимально допустимое качество тренда (R²) для надёжности вывода.
    /// </summary>
    private const double MinimumRSquared = 0.3;

    /// <summary>
    /// Максимально допустимая относительная волатильность (std / |mean|).
    /// Слишком высокая волатильность делает тренд недостоверным.
    /// </summary>
    private const double MaxRelativeVolatility = 2.0;

    public LiquidityDrainAnalyzer(
        IOrderBookDepthRepository repository,
        ILogger<LiquidityDrainAnalyzer> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Анализирует истощение ликвидности для указанного инструмента.
    /// </summary>
    /// <param name="symbol">Символ инструмента (например, BTCUSDT).</param>
    /// <param name="startTime">Начальное время для анализа (опционально).</param>
    /// <param name="endTime">Конечное время для анализа (опционально).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список событий истощения ликвидности.</returns>
    public async Task<List<LiquidityDrainEvent>> AnalyzeAsync(
        string symbol,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default)
    {
        var snapshots = await _repository.GetSnapshotsAsync(symbol, startTime, endTime, cancellationToken);

        if (snapshots.Count < 2)
        {
            _logger.LogDebug(
                "Недостаточно snapshots ({Count}) для анализа истощения ликвидности. Требуется минимум 2 snapshot.",
                snapshots.Count);
            return [];
        }

        var ordered = snapshots
            .OrderBy(s => s.CapturedAtUtc)
            .ToList();

        if (ordered.Count < 10)
        {
            // Требуется разумный минимум точек для регрессионного анализа
            _logger.LogDebug("Недостаточно данных для регрессионного анализа ликвидности ({Count} < 10).", ordered.Count);
            return [];
        }

        var events = new List<LiquidityDrainEvent>();

        // Непересекающиеся временные окна фиксированной длительности
        var analysisStart = ordered.First().CapturedAtUtc;
        var analysisEnd = ordered.Last().CapturedAtUtc;
        var totalMinutes = (analysisEnd - analysisStart).TotalMinutes;
        if (totalMinutes < AnalysisWindowMinutes)
        {
            _logger.LogDebug("Интервал анализа меньше окна ({TotalMinutes} < {Window}).", totalMinutes, AnalysisWindowMinutes);
            return [];
        }

        var numberOfWindows = (int)Math.Floor(totalMinutes / AnalysisWindowMinutes);

        // Предварительный расчёт минут от начала анализа для каждого snapshot
        var snapshotsWithTime = ordered
            .Select(s => new
            {
                Snapshot = s,
                MinutesFromStart = (s.CapturedAtUtc - analysisStart).TotalMinutes
            })
            .ToList();

        var bidDepthR2Values = new List<double>(capacity: numberOfWindows);

        for (var windowIndex = 0; windowIndex < numberOfWindows; windowIndex++)
        {
            var windowStart = analysisStart.AddMinutes(windowIndex * AnalysisWindowMinutes);
            var windowEnd = windowStart.AddMinutes(AnalysisWindowMinutes);

            var windowSnapshots = snapshotsWithTime
                .Where(x => x.Snapshot.CapturedAtUtc >= windowStart && x.Snapshot.CapturedAtUtc < windowEnd)
                .ToList();

            if (windowSnapshots.Count < 3)
            {
                bidDepthR2Values.Add(0);
                continue;
            }

            // Сформируем массивы для тренд-анализа
            var x = windowSnapshots.Select(x => x.MinutesFromStart).ToArray();
            var bidDepthSeries = windowSnapshots.Select(x => (double)x.Snapshot.BidDepth1Percent).ToArray();

            // Для логирования качества тренда по bid depth
            var bidTrend = CalculateTrend(x, bidDepthSeries);
            bidDepthR2Values.Add(bidTrend.RSquared);

            var @event = AnalyzeWindowTrend(
                symbol,
                windowSnapshots.Select(x => x.Snapshot).ToList(),
                x,
                windowStart,
                windowEnd);
            if (@event is not null)
            {
                events.Add(@event);
            }
        }

        _logger.LogInformation(
            "Анализ ликвидности {Symbol}: {Windows} окон, {Events} событий, средний R² bidDepth: {AvgR2:F2}",
            symbol,
            numberOfWindows,
            events.Count,
            bidDepthR2Values.Count > 0 ? bidDepthR2Values.Average() : 0d);

        return events;
    }

    private LiquidityDrainEvent? AnalyzeWindowTrend(
        string symbol,
        List<OrderBookDepthSnapshot> snapshots,
        double[] xMinutesFromStart,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd)
    {
        // y — значения метрик
        var bidDepthSeries = snapshots.Select(s => (double)s.BidDepth1Percent).ToArray();
        var askDepthSeries = snapshots.Select(s => (double)s.AskDepth1Percent).ToArray();
        var bidCostSeries = snapshots.Select(s => (double)s.CostToMoveBid1Percent).ToArray();
        var askCostSeries = snapshots.Select(s => (double)s.CostToMoveAsk1Percent).ToArray();

        // Тренды по непересекающемуся окну (наклон в «единицах метрики» на минуту).
        // Поскольку далее мы анализируем «проценты в минуту», предполагается, что ряды уже в процентах.
        var bidDepthTrend = CalculateTrend(xMinutesFromStart, bidDepthSeries);
        var askDepthTrend = CalculateTrend(xMinutesFromStart, askDepthSeries);
        var bidCostTrend = CalculateTrend(xMinutesFromStart, bidCostSeries);
        var askCostTrend = CalculateTrend(xMinutesFromStart, askCostSeries);

        // Граничные проверки на корректность вычислений
        if (double.IsNaN(bidDepthTrend.Slope) || double.IsInfinity(bidDepthTrend.Slope) ||
            double.IsNaN(askDepthTrend.Slope) || double.IsInfinity(askDepthTrend.Slope) ||
            double.IsNaN(bidCostTrend.Slope) || double.IsInfinity(bidCostTrend.Slope) ||
            double.IsNaN(askCostTrend.Slope) || double.IsInfinity(askCostTrend.Slope))
        {
            return null;
        }

        // Фильтр качества тренда: если все ряды имеют низкий R² — окно слишком шумное
        var maxR2 = new[] { bidDepthTrend.RSquared, askDepthTrend.RSquared, bidCostTrend.RSquared, askCostTrend.RSquared }.Max();
        if (maxR2 < MinimumRSquared)
        {
            return null;
        }

        // Фильтр волатильности: слишком высокая относительная волатильность делает вывод недостоверным
        if (IsTooVolatile(bidDepthSeries) &&
            IsTooVolatile(askDepthSeries) &&
            IsTooVolatile(bidCostSeries) &&
            IsTooVolatile(askCostSeries))
        {
            return null;
        }

        var reasons = new List<string>();
        var isSignificant = false;

        if ((decimal)bidDepthTrend.Slope <= DepthDrainThresholdPercentPerMinute)
        {
            reasons.Add($"Bid depth draining: {bidDepthTrend.Slope:F2}%/min");
            isSignificant = true;
        }

        if ((decimal)askDepthTrend.Slope <= DepthDrainThresholdPercentPerMinute)
        {
            reasons.Add($"Ask depth draining: {askDepthTrend.Slope:F2}%/min");
            isSignificant = true;
        }

        if ((decimal)bidCostTrend.Slope >= CostIncreaseThresholdPercentPerMinute)
        {
            reasons.Add($"Bid cost increasing: {bidCostTrend.Slope:F2}%/min");
            isSignificant = true;
        }

        if ((decimal)askCostTrend.Slope >= CostIncreaseThresholdPercentPerMinute)
        {
            reasons.Add($"Ask cost increasing: {askCostTrend.Slope:F2}%/min");
            isSignificant = true;
        }

        if (!isSignificant)
        {
            return null;
        }

        var first = snapshots.First();
        var last = snapshots.Last();

        var drainEvent = new LiquidityDrainEvent
        {
            Id = Guid.NewGuid(),
            Symbol = symbol,
            StartTimeUtc = windowStart.ToUniversalTime(),
            EndTimeUtc = windowEnd.ToUniversalTime(),
            InitialBidDepth1Percent = first.BidDepth1Percent,
            FinalBidDepth1Percent = last.BidDepth1Percent,
            InitialAskDepth1Percent = first.AskDepth1Percent,
            FinalAskDepth1Percent = last.AskDepth1Percent,
            BidDrainSpeedPercentPerMinute = (decimal)bidDepthTrend.Slope,
            AskDrainSpeedPercentPerMinute = (decimal)askDepthTrend.Slope,
            InitialCostToMoveBid1Percent = first.CostToMoveBid1Percent,
            FinalCostToMoveBid1Percent = last.CostToMoveBid1Percent,
            InitialCostToMoveAsk1Percent = first.CostToMoveAsk1Percent,
            FinalCostToMoveAsk1Percent = last.CostToMoveAsk1Percent,
            CostToMoveBidVelocityPercentPerMinute = (decimal)bidCostTrend.Slope,
            CostToMoveAskVelocityPercentPerMinute = (decimal)askCostTrend.Slope,
            IsSignificant = true,
            TriggerReason = string.Join("; ", reasons),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        return drainEvent;
    }

    private static (double Slope, double Intercept, double RSquared) CalculateTrend(double[] x, double[] y)
    {
        var n = x.Length;
        if (n < 2) return (0d, 0d, 0d);

        // Вырожденный случай: все значения одинаковые — идеальная горизонтальная линия
        if (y.All(v => Math.Abs(v - y[0]) < 1e-9))
        {
            return (0d, y[0], 1.0);
        }

        var sumX = x.Sum();
        var sumY = y.Sum();
        var sumXY = x.Zip(y, (a, b) => a * b).Sum();
        var sumX2 = x.Sum(a => a * a);
        var sumY2 = y.Sum(a => a * a);

        var denominator = (n * sumX2 - sumX * sumX);
        if (Math.Abs(denominator) < double.Epsilon)
        {
            // Невозможно вычислить наклон — вернём горизонтальную линию среднего уровня с нулевым качеством
            var mean = y.Average();
            return (0d, mean, 0d);
        }

        var slope = (n * sumXY - sumX * sumY) / denominator;
        var intercept = (sumY - slope * sumX) / n;

        var corrDenominator = Math.Sqrt((n * sumX2 - sumX * sumX) * (n * sumY2 - sumY * sumY));
        var correlation = corrDenominator > 0
            ? (n * sumXY - sumX * sumY) / corrDenominator
            : 0d;
        var rSquared = correlation * correlation;

        return (slope, intercept, rSquared);
    }

    private static bool IsTooVolatile(double[] values)
    {
        if (values.Length < 2) return false;

        var mean = values.Average();
        var std = Math.Sqrt(values.Average(v => Math.Pow(v - mean, 2)));

        // Для метрик, близких к нулю, относительная волатильность бессмысленна
        if (Math.Abs(mean) < 1e-9) return false;

        // Коэффициент вариации
        var coefficientOfVariation = std / Math.Abs(mean);
        return coefficientOfVariation > MaxRelativeVolatility;
    }
}

