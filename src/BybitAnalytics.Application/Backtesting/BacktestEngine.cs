using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Backtesting;

/// <summary>
/// Движок для backtesting правил детекции pump/dump сигналов на исторических данных.
/// </summary>
public sealed class BacktestEngine
{
    private readonly IMarketDataRepository _repository;
    private readonly IOrderBookDepthRepository _orderBookDepthRepository;
    private readonly IPumpEventRepository _pumpEventRepository;
    private readonly IPumpSignalRepository _signalRepository;
    private readonly SignalRuleEngine _signalRuleEngine;
    private readonly VelocityMetricsCalculator _velocityCalculator;
    private readonly LiquidityDrainAnalyzer _liquidityDrainAnalyzer;
    private readonly ILogger<BacktestEngine> _logger;

    private const decimal TransactionCommission = 0.001m; // 0.1%
    private const int DefaultMinLeadTimeMinutes = 0;
    private const int DefaultMaxLeadTimeMinutes = 180;
    private const int DefaultHoldingPeriodMinutes = 120;

    /// <summary>
    /// Максимальное время опережения сигнала для его учета (в минутах).
    /// Если сигнал был подан более чем за 60 минут до события, он не считается связанным.
    /// </summary>
    private const int MaxLeadTimeMinutes = 60;

    /// <summary>
    /// Минимальное время опережения сигнала для его учета (в минутах).
    /// Сигналы, поданные менее чем за 1 минуту до события, считаются слишком поздними.
    /// </summary>
    private const int MinLeadTimeMinutes = 1;

    public BacktestEngine(
        IMarketDataRepository repository,
        IOrderBookDepthRepository orderBookDepthRepository,
        IPumpEventRepository pumpEventRepository,
        IPumpSignalRepository signalRepository,
        SignalRuleEngine signalRuleEngine,
        VelocityMetricsCalculator velocityCalculator,
        LiquidityDrainAnalyzer liquidityDrainAnalyzer,
        ILogger<BacktestEngine> logger)
    {
        _repository = repository;
        _orderBookDepthRepository = orderBookDepthRepository;
        _pumpEventRepository = pumpEventRepository;
        _signalRepository = signalRepository;
        _signalRuleEngine = signalRuleEngine;
        _velocityCalculator = velocityCalculator;
        _liquidityDrainAnalyzer = liquidityDrainAnalyzer;
        _logger = logger;
    }

    /// <summary>
    /// Запускает backtesting для указанного периода и правил.
    /// </summary>
    public async Task<IReadOnlyList<BacktestResult>> RunBacktestAsync(
        BacktestRequest request,
        CancellationToken cancellationToken = default)
    {
        var symbol = request.Symbol.ToUpperInvariant();
        _logger.LogInformation(
            "Запуск backtesting для {Symbol} {Interval} с {Start} по {End}",
            symbol,
            request.Interval,
            request.StartTimeUtc,
            request.EndTimeUtc);

        // Загружаем исторические данные
        var candles = await _repository.GetCandlesAsync(
            symbol,
            request.Interval,
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        if (candles.Count == 0)
        {
            _logger.LogWarning("Не найдено исторических данных для {Symbol} в указанном периоде", symbol);
            return Array.Empty<BacktestResult>();
        }

        // Загружаем размеченные pump события
        var pumpEvents = await _pumpEventRepository.GetAsync(
            symbol,
            PumpEventType.Pump,  // Пока тестируем только pump события
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        // Загружаем аномалии объёма
        var anomalies = await _repository.GetVolumeAnomaliesAsync(
            symbol,
            request.Interval,
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        // Рассчитываем velocity метрики
        var velocityMetrics = await _velocityCalculator.CalculateAsync(
            symbol,
            request.Interval,
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        // Анализируем истощение ликвидности
        var liquidityDrainEvents = await _liquidityDrainAnalyzer.AnalyzeAsync(
            symbol,
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        // Загружаем OrderBookDepthSnapshots
        var orderBookSnapshots = await _orderBookDepthRepository.GetSnapshotsAsync(
            symbol,
            request.StartTimeUtc,
            request.EndTimeUtc,
            cancellationToken);

        // Генерируем сигналы для каждого момента времени (каждые N минут или каждую свечу)
        var generatedSignals = await GenerateSignalsForPeriodAsync(
            symbol,
            request.Interval,
            candles,
            velocityMetrics,
            liquidityDrainEvents,
            anomalies,
            orderBookSnapshots,
            request.StartTimeUtc,
            request.EndTimeUtc,
            request.MinSignalLevel,
            cancellationToken);

        // Сопоставляем сигналы с реальными событиями и рассчитываем метрики (улучшенная версия)
        var results = CalculateMetricsImproved(
            symbol,
            request.Interval,
            generatedSignals,
            pumpEvents,
            candles,
            request.StartTimeUtc,
            request.EndTimeUtc,
            request.RuleNames);

        _logger.LogInformation(
            "Backtesting завершен для {Symbol}: сгенерировано {SignalCount} сигналов, найдено {EventCount} событий",
            symbol,
            generatedSignals.Count,
            pumpEvents.Count);

        return results;
    }

    /// <summary>
    /// Генерирует сигналы для периода backtesting, оценивая правила на каждом временном срезе.
    /// </summary>
    private async Task<IReadOnlyList<PumpSignal>> GenerateSignalsForPeriodAsync(
        string symbol,
        string interval,
        IReadOnlyList<Candle> candles,
        IReadOnlyList<VelocityMetrics> velocityMetrics,
        IReadOnlyList<LiquidityDrainEvent> liquidityDrainEvents,
        IReadOnlyList<VolumeAnomaly> anomalies,
        IReadOnlyList<OrderBookDepthSnapshot> orderBookSnapshots,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        SignalLevel minSignalLevel,
        CancellationToken cancellationToken)
    {
        var allSignals = new List<PumpSignal>();

        // Оцениваем правила для каждой свечи (или каждого N-го временного среза)
        foreach (var candle in candles)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            // Создаём контекст для текущего момента времени
            var context = new SignalRuleContext
            {
                Symbol = symbol,
                Interval = interval,
                AnalysisTimeUtc = candle.CloseTime,
                VelocityMetrics = velocityMetrics
                    .Where(v => v.OpenTime <= candle.CloseTime && v.OpenTime >= startTime)
                    .ToList(),
                LiquidityDrainEvents = liquidityDrainEvents
                    .Where(e => e.StartTimeUtc <= candle.CloseTime && e.StartTimeUtc >= startTime)
                    .ToList(),
                VolumeAnomalies = anomalies
                    .Where(a => a.OpenTime <= candle.CloseTime && a.OpenTime >= startTime)
                    .ToList(),
                OrderBookSnapshots = orderBookSnapshots
                    .Where(s => s.CapturedAtUtc <= candle.CloseTime && s.CapturedAtUtc >= startTime)
                    .ToList()
            };

            // Оцениваем правила
            var signals = await _signalRuleEngine.EvaluateAllRulesAsync(context, excludedRuleNames: null, cancellationToken);

            // Фильтруем по минимальному уровню
            var filteredSignals = signals
                .Where(s => s.Level >= minSignalLevel)
                .ToList();

            allSignals.AddRange(filteredSignals);
        }

        return allSignals;
    }

    /// <summary>
    /// Рассчитывает метрики эффективности правил, сопоставляя сигналы с реальными событиями.
    /// </summary>
    private IReadOnlyList<BacktestResult> CalculateMetricsImproved(
        string symbol,
        string interval,
        IReadOnlyList<PumpSignal> signals,
        IReadOnlyList<PumpEvent> pumpEvents,
        IReadOnlyList<Candle> candles,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IReadOnlyList<string>? ruleNames)
    {
        var results = new List<BacktestResult>();

        // Группируем сигналы по правилам
        var signalsByRule = signals
            .GroupBy(s => s.RuleName)
            .ToList();

        // Фильтруем по указанным правилам
        var rulesToTest = ruleNames != null && ruleNames.Count > 0
            ? signalsByRule.Where(g => ruleNames.Contains(g.Key))
            : signalsByRule;

        foreach (var ruleGroup in rulesToTest)
        {
            var ruleSignals = ruleGroup.ToList();

            // Используем улучшенный метод расчета метрик
            var metrics = CalculateAdvancedMetricsForRule(
                symbol,
                ruleGroup.Key,
                ruleSignals,
                pumpEvents,
                candles,
                startTime,
                endTime);

            var signalDetails = ruleSignals.Select(signal =>
            {
                var (isCorrect, eventId, leadTime, priceChange) = MatchSignalToEvent(
                    symbol, signal, pumpEvents, DefaultMinLeadTimeMinutes, DefaultMaxLeadTimeMinutes, candles);

                return new BacktestSignalDetail(
                    signal.Id,
                    signal.DetectedAtUtc,
                    signal.Level,
                    signal.Confidence,
                    isCorrect,
                    eventId,
                    leadTime,
                    priceChange);
            }).ToList();

            results.Add(new BacktestResult(
                ruleGroup.Key,
                symbol,
                interval,
                startTime,
                endTime,
                metrics,
                signalDetails));
        }

        // Если нужно, добавляем общий результат для всех правил
        if (ruleNames == null || ruleNames.Count == 0 || ruleNames.Count > 1)
        {
            var allMetrics = CalculateAdvancedMetricsForRule(
                symbol, "AllRules", signals.ToList(), pumpEvents, candles, startTime, endTime);
            results.Add(new BacktestResult(
                "AllRules",
                symbol,
                interval,
                startTime,
                endTime,
                allMetrics,
                null));
        }

        return results;
    }

    private BacktestMetrics CalculateAdvancedMetricsForRule(
        string symbol,
        string ruleName,
        IReadOnlyList<PumpSignal> signals,
        IReadOnlyList<PumpEvent> pumpEvents,
        IReadOnlyList<Candle> candles,
        DateTimeOffset startTime,
        DateTimeOffset endTime)
    {
        // Используем публичный расчёт метрик на основе расширенной логики
        return CalculateMetricsForRule(
            symbol,
            ruleName,
            signals,
            pumpEvents,
            candles,
            startTime,
            endTime,
            DefaultMinLeadTimeMinutes,
            DefaultMaxLeadTimeMinutes);
    }

    /// <summary>
    /// Расчёт метрик для конкретного правила с учётом временных окон и комиссий.
    /// </summary>
    private BacktestMetrics CalculateMetricsForRule(
        string symbol,
        string ruleName,
        IReadOnlyList<PumpSignal> signals,
        IReadOnlyList<PumpEvent> pumpEvents,
        IReadOnlyList<Candle> candles,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        int minLeadTimeMinutes,
        int maxLeadTimeMinutes)
    {
        var orderedSignals = signals
            .Where(s => s.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase))
            .Where(s => s.RuleName == ruleName)
            .OrderBy(s => s.DetectedAtUtc)
            .ToList();

        var orderedCandles = candles
            .Where(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.OpenTime)
            .ToList();

        var totalTimeWindows = CalculateTotalTimeWindows(orderedCandles, startTime, endTime);

        var tp = 0;
        var fp = 0;
        var fn = 0;
        var tradeReturns = new List<decimal>();
        var leadTimes = new List<decimal>();

        foreach (var signal in orderedSignals)
        {
            var (isCorrect, _, leadTime, priceChangePercent) = MatchSignalToEvent(
                symbol,
                signal,
                pumpEvents,
                minLeadTimeMinutes,
                maxLeadTimeMinutes,
                orderedCandles);

            if (isCorrect)
            {
                tp++;
                tradeReturns.Add(CalculateNetReturn(priceChangePercent));
                if (leadTime.HasValue) leadTimes.Add(leadTime.Value);
            }
            else
            {
                fp++;
                var fallbackReturn = CalculatePriceChangeForSignal(signal, orderedCandles, DefaultHoldingPeriodMinutes);
                if (fallbackReturn != 0) tradeReturns.Add(fallbackReturn);
            }
        }

        // Считаем FN: события без соответствующих сигналов
        foreach (var e in pumpEvents.Where(e => e.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)))
        {
            var hasSignal = orderedSignals.Any(s =>
            {
                var timeDiff = (e.StartTimeUtc - s.DetectedAtUtc).TotalMinutes;
                return timeDiff >= minLeadTimeMinutes && timeDiff <= maxLeadTimeMinutes;
            });
            if (!hasSignal) fn++;
        }

        var tn = Math.Max(0, totalTimeWindows - (tp + fp + fn));

        var wins = tradeReturns.Count(r => r > 0);
        var losses = tradeReturns.Count(r => r <= 0);

        var totalProfit = tradeReturns.Where(r => r > 0).DefaultIfEmpty(0m).Sum();
        var totalLoss = tradeReturns.Where(r => r <= 0).DefaultIfEmpty(0m).Sum();

        var advanced = CalculateAdvancedMetrics(tradeReturns, orderedSignals, orderedCandles);

        var precision = tp + fp > 0 ? (decimal)tp / (tp + fp) : 0m;
        var recall = (tp + fn) > 0 ? (decimal)tp / (tp + fn) : 0m;
        var f1 = (precision + recall) > 0 ? 2 * (precision * recall) / (precision + recall) : 0m;
        var averageLead = leadTimes.Count > 0 ? leadTimes.Average() : (decimal?)null;

        return new BacktestMetrics
        {
            Symbol = symbol,
            RuleName = ruleName,
            TotalSignals = orderedSignals.Count,
            TruePositives = tp,
            FalsePositives = fp,
            FalseNegatives = fn,
            TrueNegatives = tn,
            TotalProfitPercent = totalProfit,
            TotalLossPercent = totalLoss,
            Trades = tradeReturns.Count,
            Wins = wins,
            Losses = losses,
            PrecisionPercent = precision * 100m,
            RecallPercent = recall * 100m,
            F1ScorePercent = f1 * 100m,
            AverageLeadTimeMinutes = averageLead,
            ProfitFactor = advanced.ProfitLossRatio,
            TotalReturnPercent = advanced.Expectancy,
            Advanced = advanced
        };
    }

    /// <summary>
    /// Сопоставляет сигнал с реальным pump событием и возвращает информацию о совпадении.
    /// </summary>
    private static (bool IsCorrect, Guid? EventId, decimal? LeadTimeMinutes, decimal PriceChangePercent) MatchSignalToEvent(
        string symbol,
        PumpSignal signal,
        IReadOnlyList<PumpEvent> pumpEvents,
        int minLeadTimeMinutes,
        int maxLeadTimeMinutes,
        IReadOnlyList<Candle> candles)
    {
        var matchingEvents = pumpEvents
            .Where(e => e.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase))
            .Where(e =>
            {
                var timeDiff = (e.StartTimeUtc - signal.DetectedAtUtc).TotalMinutes;
                return timeDiff >= minLeadTimeMinutes && timeDiff <= maxLeadTimeMinutes;
            })
            .OrderBy(e => (e.StartTimeUtc - signal.DetectedAtUtc).TotalMinutes)
            .ToList();

        if (matchingEvents.Count == 0)
        {
            const int holdingPeriodMinutes = 120; // DefaultHoldingPeriodMinutes
            var priceChange = CalculatePriceChangeForSignal(signal, candles, holdingPeriodMinutes);
            return (false, null, null, priceChange);
        }

        var bestMatch = matchingEvents.First();
        var leadTime = (decimal)(bestMatch.StartTimeUtc - signal.DetectedAtUtc).TotalMinutes;
        var priceChangePercent = CalculatePriceChangeForEvent(signal, bestMatch, candles);
        return (true, bestMatch.Id, leadTime, priceChangePercent);
    }

    /// <summary>
    /// Рассчитывает изменение цены для события pump.
    /// </summary>
    private static decimal CalculatePriceChangeForEvent(
        PumpSignal signal,
        PumpEvent pumpEvent,
        IReadOnlyList<Candle> candles)
    {
        var signalCandle = candles
            .Where(c => c.Symbol == signal.Symbol)
            .OrderBy(c => Math.Abs((c.OpenTime - signal.DetectedAtUtc).TotalMinutes))
            .FirstOrDefault();

        var eventCandle = candles
            .Where(c => c.Symbol == pumpEvent.Symbol)
            .Where(c => c.OpenTime <= pumpEvent.StartTimeUtc && c.CloseTime >= pumpEvent.StartTimeUtc)
            .OrderBy(c => Math.Abs((c.OpenTime - pumpEvent.StartTimeUtc).TotalMinutes))
            .FirstOrDefault();

        if (signalCandle == null || eventCandle == null || signalCandle.Close == 0)
        {
            return 0m;
        }

        // Используем High цены события для расчета максимального роста
        var eventHigh = eventCandle.High;
        var maxPrice = candles
            .Where(c => c.Symbol == pumpEvent.Symbol)
            .Where(c => c.OpenTime >= pumpEvent.StartTimeUtc && c.OpenTime <= pumpEvent.EndTimeUtc)
            .Select(c => c.High)
            .DefaultIfEmpty(eventHigh)
            .Max();

        return (maxPrice - signalCandle.Close) / signalCandle.Close * 100m;
    }

    private static decimal CalculatePriceChangeForSignal(
        PumpSignal signal,
        IReadOnlyList<Candle> candles,
        int holdingPeriodMinutes)
    {
        var signalCandle = candles
            .Where(c => c.Symbol == signal.Symbol)
            .OrderBy(c => Math.Abs((c.OpenTime - signal.DetectedAtUtc).TotalMinutes))
            .FirstOrDefault();

        if (signalCandle == null || signalCandle.Close == 0) return 0m;

        var exitTime = signal.DetectedAtUtc.AddMinutes(holdingPeriodMinutes);
        var exitCandle = candles
            .Where(c => c.Symbol == signal.Symbol)
            .Where(c => c.OpenTime <= exitTime && c.CloseTime >= exitTime)
            .OrderBy(c => Math.Abs((c.OpenTime - exitTime).TotalMinutes))
            .FirstOrDefault() ?? candles.LastOrDefault();

        if (exitCandle is null) return 0m;

        var rawReturn = (exitCandle.Close - signalCandle.Close) / signalCandle.Close * 100m;
        return CalculateNetReturn(rawReturn);
    }

    private static decimal CalculateNetReturn(decimal rawReturn, int transactions = 2)
    {
        // Комиссия задаётся в долях, конвертируем в проценты
        const decimal commission = TransactionCommission * 100m;
        return rawReturn - (commission * transactions);
    }

    private static AdvancedMetrics CalculateAdvancedMetrics(
        IReadOnlyList<decimal> tradeReturns,
        IReadOnlyList<PumpSignal> signals,
        IReadOnlyList<Candle> candles)
    {
        var wins = tradeReturns.Where(r => r > 0).ToList();
        var losses = tradeReturns.Where(r => r <= 0).Select(r => Math.Abs(r)).ToList();

        var winRate = tradeReturns.Count > 0 ? (decimal)wins.Count / tradeReturns.Count : 0m;
        var avgWin = wins.Count > 0 ? wins.Average() : 0m;
        var avgLoss = losses.Count > 0 ? losses.Average() : 0m;
        var plRatio = avgLoss > 0 ? avgWin / avgLoss : 0m;

        var expectancy = winRate * avgWin - (1 - winRate) * avgLoss;
        var maxDrawdown = CalculateMaxDrawdown(signals, candles);
        var sharpe = CalculateSharpeRatio(tradeReturns);

        return new AdvancedMetrics(
            WinRate: winRate,
            AverageProfitPerTrade: avgWin,
            AverageLossPerTrade: avgLoss,
            ProfitLossRatio: plRatio,
            MaxDrawdown: maxDrawdown,
            SharpeRatio: sharpe,
            Expectancy: expectancy);
    }

    private static int CalculateTotalTimeWindows(IReadOnlyList<Candle> candles, DateTimeOffset start, DateTimeOffset end)
    {
        if (candles.Count < 2) return 0;
        var first = candles.FirstOrDefault(c => c.OpenTime >= start) ?? candles.First();
        var second = candles.SkipWhile(c => c.OpenTime < first.OpenTime).Skip(1).FirstOrDefault();
        if (second == null) return 0;
        var intervalMinutes = (int)(second.OpenTime - first.OpenTime).TotalMinutes;
        if (intervalMinutes <= 0) return 0;
        var totalMinutes = (end - start).TotalMinutes;
        return (int)Math.Max(0, Math.Floor(totalMinutes / intervalMinutes));
    }

    private static decimal CalculateMaxDrawdown(
        IReadOnlyList<PumpSignal> signals,
        IReadOnlyList<Candle> candles)
    {
        if (signals.Count == 0 || candles.Count == 0) return 0m;

        decimal equity = 10000m;
        decimal maxPeak = equity;
        decimal maxDrawdown = 0m;

        var orderedSignals = signals.OrderBy(s => s.DetectedAtUtc).ToList();
        foreach (var signal in orderedSignals)
        {
            var signalCandle = candles
                .Where(c => c.OpenTime <= signal.DetectedAtUtc && c.CloseTime >= signal.DetectedAtUtc)
                .OrderBy(c => c.OpenTime)
                .FirstOrDefault();

            if (signalCandle == null) continue;

            var windowEnd = signal.DetectedAtUtc.AddHours(2);
            var after = candles.Where(c => c.OpenTime >= signalCandle.CloseTime && c.OpenTime <= windowEnd).ToList();
            if (after.Count == 0) continue;

            var maxPrice = after.Max(c => c.High);
            var rawReturn = (maxPrice - signalCandle.Close) / signalCandle.Close * 100m;
            var net = CalculateNetReturn(rawReturn);

            equity *= (1 + net / 100m);
            if (equity > maxPeak) maxPeak = equity;

            if (maxPeak > 0)
            {
                var dd = (maxPeak - equity) / maxPeak * 100m;
                if (dd > maxDrawdown) maxDrawdown = dd;
            }
        }

        return maxDrawdown;
    }

    private static decimal? CalculateSharpeRatio(IReadOnlyList<decimal> returnsPercent)
    {
        if (returnsPercent.Count < 2) return null;

        var returns = returnsPercent.Select(r => r / 100m).ToList();

        var avg = returns.Average();
        var variance = returns.Average(r => (r - avg) * (r - avg));
        var std = (decimal)Math.Sqrt((double)variance);
        if (std <= 0) return null;

        const decimal riskFreeRate = 0.02m; // 2% годовых
        const decimal periodsPerYear = 365m * 24m * 60m / 5m;

        var excess = avg - (riskFreeRate / periodsPerYear);
        var sharpe = excess / std * (decimal)Math.Sqrt((double)periodsPerYear);
        return sharpe;
    }
}
