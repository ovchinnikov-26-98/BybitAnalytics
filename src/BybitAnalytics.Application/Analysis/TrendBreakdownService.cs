using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Сервис для определения разворота тренда и генерации сигналов выхода.
/// </summary>
public sealed class TrendBreakdownService : ITrendBreakdownService
{
    private readonly IMarketDataRepository _repository;
    private readonly ITrendAnalysisService _trendAnalysis;
    private readonly ILogger<TrendBreakdownService> _logger;

    public TrendBreakdownService(
        IMarketDataRepository repository,
        ITrendAnalysisService trendAnalysis,
        ILogger<TrendBreakdownService> logger)
    {
        _repository = repository;
        _trendAnalysis = trendAnalysis;
        _logger = logger;
    }

    public async Task<TrendBreakdownSignal> AnalyzeTrendBreakdownAsync(string symbol, string interval, CancellationToken cancellationToken)
    {
        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddHours(-24); // Анализируем последние 24 часа

        var candles = await _repository.GetCandlesAsync(symbol, interval, startTime, endTime, cancellationToken);
        if (candles.Count < 10) return TrendBreakdownSignal.None;

        var breakdownIndicators = new List<TrendBreakdownIndicator>();

        // 1. Проверка пробития ключевых уровней
        var supportBreak = CheckSupportBreakdown(candles);
        if (supportBreak.IsBroken) breakdownIndicators.Add(supportBreak);

        // 2. Проверка смены структуры максимумов/минимумов
        var structureBreak = CheckMarketStructureBreakdown(candles);
        if (structureBreak.IsBroken) breakdownIndicators.Add(structureBreak);

        // 3. Анализ скользящих средних
        var maBreak = CheckMovingAverageBreakdown(candles);
        if (maBreak.IsBroken) breakdownIndicators.Add(maBreak);

        // 4. Анализ объема при пробоях
        var volumeBreak = CheckVolumeBreakdown(candles);
        if (volumeBreak.IsBroken) breakdownIndicators.Add(volumeBreak);

        // 5. Анализ RSI дивергенции
        var rsiBreak = CheckRSIDivergence(candles);
        if (rsiBreak.IsBroken) breakdownIndicators.Add(rsiBreak);

        // Оцениваем общую силу сигнала
        return await CalculateOverallBreakdownSignalAsync(breakdownIndicators, candles, symbol, interval, cancellationToken);
    }

    public async Task<ExitSignal> GenerateExitSignalAsync(string symbol, string positionType, CancellationToken cancellationToken)
    {
        var breakdownSignal = await AnalyzeTrendBreakdownAsync(symbol, "15m", cancellationToken);
        var currentPrice = await GetCurrentPriceAsync(symbol, cancellationToken);

        // Если тренд сломан и это противоречит нашей позиции - выходим
        var shouldExitDueToBreakdown = ShouldExitBasedOnBreakdown(breakdownSignal, positionType);

        if (shouldExitDueToBreakdown)
        {
            return new ExitSignal
            {
                Symbol = symbol,
                PositionType = positionType,
                Reason = ExitReason.TrendBreakdown,
                ExitPrice = currentPrice,
                SuggestedStop = CalculateEmergencyStop(currentPrice, positionType),
                SuggestedTarget = currentPrice, // Выход по рынку
                SignalTime = DateTimeOffset.UtcNow,
                Description = $"Тренд сломан: {breakdownSignal.BreakdownLevel}",
                BreakdownSignal = breakdownSignal,
                Confidence = breakdownSignal.Confidence
            };
        }

        // Проверяем другие причины для выхода
        var otherExitReasons = await CheckOtherExitReasons(symbol, positionType, currentPrice, cancellationToken);
        if (otherExitReasons.ShouldExit)
        {
            return otherExitReasons with { Symbol = symbol, PositionType = positionType };
        }

        return new ExitSignal
        {
            Symbol = symbol,
            PositionType = positionType,
            Confidence = 0
            // ShouldExit автоматически будет false, так как Confidence = 0 < 60
        };
    }

    public async Task<bool> IsTrendStillValidAsync(string symbol, string interval, TrendDirection originalDirection, CancellationToken cancellationToken)
    {
        var currentDirection = await _trendAnalysis.AnalyzeTrendDirectionAsync(
            symbol, interval, DateTimeOffset.UtcNow.AddHours(-24), DateTimeOffset.UtcNow, cancellationToken);

        // Тренд все еще валиден, если направление не изменилось на противоположное
        return originalDirection switch
        {
            TrendDirection.Up or TrendDirection.StrongUp => currentDirection >= TrendDirection.Sideways,
            TrendDirection.Down or TrendDirection.StrongDown => currentDirection <= TrendDirection.Sideways,
            _ => true
        };
    }

    private TrendBreakdownIndicator CheckSupportBreakdown(IReadOnlyList<Candle> candles)
    {
        var recentCandles = candles.TakeLast(20).ToList();

        // Находим ключевые уровни поддержки
        var supportLevels = FindSupportLevels(recentCandles);
        var currentPrice = candles.Last().Close;

        // Проверяем пробитие ближайшего уровня поддержки
        var nearestSupport = supportLevels
            .Where(s => s.Strength >= 0.5m)
            .OrderByDescending(s => s.Price)
            .FirstOrDefault(s => s.Price < currentPrice);

        if (nearestSupport.Price == 0)
            return new TrendBreakdownIndicator { IsBroken = false };

        // Проверяем, пробили ли мы уровень с увеличением объема
        var breakdownCandles = candles
            .Where(c => c.Close < nearestSupport.Price * 0.995m) // Пробитие на 0.5%
            .TakeLast(3)
            .ToList();

        if (breakdownCandles.Count == 0)
            return new TrendBreakdownIndicator { IsBroken = false };

        // Анализируем объем при пробое
        var volumeAnalysis = AnalyzeBreakdownVolume(breakdownCandles, candles);
        var strength = CalculateSupportBreakdownStrength(nearestSupport, volumeAnalysis, breakdownCandles);

        return new TrendBreakdownIndicator
        {
            Name = "SupportBreakdown",
            IsBroken = true,
            Strength = strength,
            Description = $"Пробитие поддержки {nearestSupport.Price:F6}",
            TriggerPrice = nearestSupport.Price
        };
    }

    private TrendBreakdownIndicator CheckMarketStructureBreakdown(IReadOnlyList<Candle> candles)
    {
        if (candles.Count < 10)
            return new TrendBreakdownIndicator { IsBroken = false };

        var recent = candles.TakeLast(5).ToList();
        var previous = candles.Skip(candles.Count - 10).Take(5).ToList();

        // Для восходящего тренда: проверяем Lower Low
        var recentLow = recent.Min(c => c.Low);
        var previousLow = previous.Min(c => c.Low);

        // Для нисходящего тренда: проверяем Higher High  
        var recentHigh = recent.Max(c => c.High);
        var previousHigh = previous.Max(c => c.High);

        var isUptrendBroken = recentLow < previousLow; // Сломан восходящий тренд
        var isDowntrendBroken = recentHigh > previousHigh; // Сломан нисходящий тренд

        if (!isUptrendBroken && !isDowntrendBroken)
            return new TrendBreakdownIndicator { IsBroken = false };

        var strength = isUptrendBroken && isDowntrendBroken ? 80 : 60;

        return new TrendBreakdownIndicator
        {
            Name = "MarketStructureBreak",
            IsBroken = true,
            Strength = strength,
            Description = isUptrendBroken ?
                "Сломан структура Higher Lows" : "Сломан структура Lower Highs",
            TriggerPrice = isUptrendBroken ? recentLow : recentHigh
        };
    }

    private TrendBreakdownIndicator CheckMovingAverageBreakdown(IReadOnlyList<Candle> candles)
    {
        var sma20 = CalculateSMA(candles, 20);
        var sma50 = CalculateSMA(candles, 50);
        var sma200 = CalculateSMA(candles, 200);

        var currentPrice = candles.Last().Close;
        var previousPrice = candles.Count > 1 ? candles[^2].Close : currentPrice;

        var breakdownSignals = new List<string>();
        var strength = 0;

        // Проверяем пробитие скользящих средних
        if (currentPrice < sma20 && previousPrice >= sma20)
        {
            breakdownSignals.Add("SMA20");
            strength += 25;
        }

        if (currentPrice < sma50 && previousPrice >= sma50)
        {
            breakdownSignals.Add("SMA50");
            strength += 35;
        }

        if (currentPrice < sma200 && previousPrice >= sma200)
        {
            breakdownSignals.Add("SMA200");
            strength += 40;
        }

        // Проверяем пересечение средних (медвежье)
        if (candles.Count >= 50)
        {
            var prevSma20 = CalculateSMA(candles.Take(candles.Count - 1).ToList(), 20);
            if (sma20 < sma50 && prevSma20 >= sma50)
            {
                breakdownSignals.Add("DeathCross");
                strength += 50;
            }
        }

        if (breakdownSignals.Count == 0)
            return new TrendBreakdownIndicator { IsBroken = false };

        return new TrendBreakdownIndicator
        {
            Name = "MovingAverageBreak",
            IsBroken = true,
            Strength = Math.Min(strength, 100),
            Description = $"Пробитие: {string.Join(", ", breakdownSignals)}",
            TriggerPrice = currentPrice
        };
    }

    private TrendBreakdownIndicator CheckVolumeBreakdown(IReadOnlyList<Candle> candles)
    {
        var recentCandles = candles.TakeLast(10).ToList();
        var breakdownCandle = recentCandles.Last();

        // Получаем исторические данные объема для сравнения
        var avgVolume = candles.Take(candles.Count - 10).Average(c => c.Volume);
        var currentVolume = breakdownCandle.Volume;

        if (avgVolume == 0)
            return new TrendBreakdownIndicator { IsBroken = false };

        var volumeRatio = currentVolume / avgVolume;
        var priceChange = breakdownCandle.Open != 0 ? (breakdownCandle.Close - breakdownCandle.Open) / breakdownCandle.Open : 0;

        // Высокий объем при падении - признак разворота
        var isBreakdown = volumeRatio > 2.0m && priceChange < -0.02m;

        if (!isBreakdown)
            return new TrendBreakdownIndicator { IsBroken = false };

        var strength = volumeRatio switch
        {
            > 5.0m => 90,
            > 3.0m => 75,
            > 2.0m => 60,
            _ => 50
        };

        return new TrendBreakdownIndicator
        {
            Name = "VolumeBreakdown",
            IsBroken = true,
            Strength = strength,
            Description = $"Аномальный объем при падении: x{volumeRatio:F1}",
            TriggerPrice = breakdownCandle.Close
        };
    }

    private TrendBreakdownIndicator CheckRSIDivergence(IReadOnlyList<Candle> candles)
    {
        var rsiValues = CalculateRSI(candles, 14).ToList();
        if (rsiValues.Count < 15)
            return new TrendBreakdownIndicator { IsBroken = false };

        var priceHighs = new List<decimal>();
        var rsiHighs = new List<double>();

        // Находим расхождения между ценой и RSI
        for (int i = 5; i < rsiValues.Count - 1; i++)
        {
            if (candles[i].High > candles[i - 1].High && candles[i].High > candles[i + 1].High)
            {
                priceHighs.Add(candles[i].High);
                rsiHighs.Add(rsiValues[i]);
            }
        }

        // Проверяем медвежью дивергенцию (цена делает новые highs, RSI - нет)
        var hasBearishDivergence = false;
        if (priceHighs.Count >= 2 && rsiHighs.Count >= 2)
        {
            var lastPriceHigh = priceHighs[^1];
            var prevPriceHigh = priceHighs[^2];
            var lastRsiHigh = rsiHighs[^1];
            var prevRsiHigh = rsiHighs[^2];
            hasBearishDivergence = lastPriceHigh > prevPriceHigh && lastRsiHigh < prevRsiHigh;
        }

        return new TrendBreakdownIndicator
        {
            Name = "RSIDivergence",
            IsBroken = hasBearishDivergence,
            Strength = hasBearishDivergence ? 70 : 0,
            Description = hasBearishDivergence ? "Медвежья дивергенция RSI" : "",
            TriggerPrice = hasBearishDivergence ? candles.Last().Close : 0
        };
    }

    private async Task<TrendBreakdownSignal> CalculateOverallBreakdownSignalAsync(List<TrendBreakdownIndicator> indicators, IReadOnlyList<Candle> candles, string symbol, string interval, CancellationToken cancellationToken)
    {
        if (indicators.Count == 0)
            return TrendBreakdownSignal.None;

        var totalStrength = indicators.Sum(i => (int)i.Strength);
        var avgStrength = totalStrength / indicators.Count;

        var breakdownStrength = avgStrength switch
        {
            >= 80 => TrendBreakdownStrength.VeryStrong,
            >= 60 => TrendBreakdownStrength.Strong,
            >= 40 => TrendBreakdownStrength.Moderate,
            >= 20 => TrendBreakdownStrength.Weak,
            _ => TrendBreakdownStrength.None
        };

        if (breakdownStrength == TrendBreakdownStrength.None)
            return TrendBreakdownSignal.None;

        // Определяем предыдущий и новый тренд
        var midPoint = candles.Count / 2;
        var previousTrend = await _trendAnalysis.AnalyzeTrendDirectionAsync(
            symbol, interval, candles.First().OpenTime, candles[midPoint].OpenTime, cancellationToken);

        var newTrend = await _trendAnalysis.AnalyzeTrendDirectionAsync(
            symbol, interval, candles[midPoint].OpenTime, candles.Last().OpenTime, cancellationToken);

        return new TrendBreakdownSignal
        {
            Strength = breakdownStrength,
            PreviousTrend = previousTrend,
            NewTrend = newTrend,
            BreakdownTime = candles.Last().OpenTime,
            BreakdownPrice = candles.Last().Close,
            BreakdownLevel = indicators.First().Description,
            ConfirmingIndicators = indicators.Select(i => i.Name).ToList(),
            Confidence = avgStrength
        };
    }

    private bool ShouldExitBasedOnBreakdown(TrendBreakdownSignal breakdown, string positionType)
    {
        if (!breakdown.IsBreakdown) return false;

        return positionType.ToUpper() switch
        {
            "LONG" => breakdown.NewTrend == TrendDirection.Down ||
                      breakdown.NewTrend == TrendDirection.StrongDown,
            "SHORT" => breakdown.NewTrend == TrendDirection.Up ||
                       breakdown.NewTrend == TrendDirection.StrongUp,
            _ => false
        };
    }

    private async Task<ExitSignal> CheckOtherExitReasons(string symbol, string positionType,
        decimal currentPrice, CancellationToken cancellationToken)
    {
        var reasons = new List<(ExitReason Reason, decimal Confidence, string Description)>();

        // 1. Проверка достижения тейк-профита
        var (targetHit, targetConfidence) = await CheckTargetReached(symbol, positionType, currentPrice, cancellationToken);
        if (targetHit) reasons.Add((ExitReason.TargetReached, targetConfidence, "Достигнут ценовой target"));

        // 2. Проверка стоп-лосса
        var (stopHit, stopConfidence) = await CheckStopLoss(symbol, positionType, currentPrice, cancellationToken);
        if (stopHit) reasons.Add((ExitReason.StopLoss, stopConfidence, "Сработал стоп-лосс"));

        // 3. Временной выход (позиция слишком долго открыта)
        var (timeExit, timeConfidence) = await CheckTimeBasedExit(symbol, positionType, cancellationToken);
        if (timeExit) reasons.Add((ExitReason.TimeBased, timeConfidence, "Превышено время удержания"));

        if (reasons.Count == 0)
            return new ExitSignal { Confidence = 0 };
            // ShouldExit автоматически будет false, так как Confidence = 0 < 60

        var bestReason = reasons.OrderByDescending(r => r.Confidence).First();

        return new ExitSignal
        {
            Reason = bestReason.Reason,
            ExitPrice = currentPrice,
            SuggestedStop = CalculateStopPrice(currentPrice, positionType, bestReason.Reason),
            SuggestedTarget = currentPrice,
            SignalTime = DateTimeOffset.UtcNow,
            Description = bestReason.Description,
            Confidence = bestReason.Confidence
        };
    }

    private async Task<(bool Hit, decimal Confidence)> CheckTargetReached(string symbol, string positionType, decimal currentPrice, CancellationToken cancellationToken)
    {
        // TODO: Реализовать проверку тейк-профита на основе истории позиций
        await Task.CompletedTask;
        return (false, 0);
    }

    private async Task<(bool Hit, decimal Confidence)> CheckStopLoss(string symbol, string positionType, decimal currentPrice, CancellationToken cancellationToken)
    {
        // TODO: Реализовать проверку стоп-лосса на основе истории позиций
        await Task.CompletedTask;
        return (false, 0);
    }

    private async Task<(bool Exit, decimal Confidence)> CheckTimeBasedExit(string symbol, string positionType, CancellationToken cancellationToken)
    {
        // TODO: Реализовать проверку временного выхода на основе истории позиций
        await Task.CompletedTask;
        return (false, 0);
    }

    private decimal CalculateEmergencyStop(decimal currentPrice, string positionType)
    {
        var stopPercent = 0.02m; // 2%
        return positionType.ToUpper() switch
        {
            "LONG" => currentPrice * (1 - stopPercent),
            "SHORT" => currentPrice * (1 + stopPercent),
            _ => currentPrice
        };
    }

    private decimal CalculateStopPrice(decimal currentPrice, string positionType, ExitReason reason)
    {
        return reason switch
        {
            ExitReason.StopLoss => CalculateEmergencyStop(currentPrice, positionType),
            _ => currentPrice
        };
    }

    private async Task<decimal> GetCurrentPriceAsync(string symbol, CancellationToken cancellationToken)
    {
        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddMinutes(-5);
        var candles = await _repository.GetCandlesAsync(symbol, "1m", startTime, endTime, cancellationToken);
        return candles.Count > 0 ? candles.Last().Close : 0;
    }

    private List<SupportLevel> FindSupportLevels(IReadOnlyList<Candle> candles)
    {
        var levels = new List<SupportLevel>();
        var priceGroups = candles
            .GroupBy(c => Math.Round(c.Low, 4))
            .Where(g => g.Count() >= 2)
            .OrderByDescending(g => g.Count())
            .Take(5)
            .ToList();

        foreach (var group in priceGroups)
        {
            levels.Add(new SupportLevel
            {
                Price = group.Key,
                Strength = (decimal)group.Count() / candles.Count,
                TouchCount = group.Count(),
                LastTouchTime = group.Max(c => c.OpenTime)
            });
        }

        return levels;
    }

    private (decimal VolumeRatio, bool IsHigh) AnalyzeBreakdownVolume(IReadOnlyList<Candle> breakdownCandles, IReadOnlyList<Candle> allCandles)
    {
        var breakdownVolume = breakdownCandles.Average(c => c.Volume);
        var avgVolume = allCandles.Take(allCandles.Count - breakdownCandles.Count).Average(c => c.Volume);
        var ratio = avgVolume > 0 ? breakdownVolume / avgVolume : 1;
        return (ratio, ratio > 2.0m);
    }

    private decimal CalculateSupportBreakdownStrength(SupportLevel support, (decimal VolumeRatio, bool IsHigh) volumeAnalysis, IReadOnlyList<Candle> breakdownCandles)
    {
        var strength = (int)(support.Strength * 50);
        if (volumeAnalysis.IsHigh) strength += 30;
        if (breakdownCandles.Count >= 2) strength += 20;
        return Math.Min(strength, 100);
    }

    private decimal CalculateSMA(IReadOnlyList<Candle> candles, int period)
    {
        if (candles.Count < period)
            return candles.Last().Close;

        return candles.TakeLast(period).Average(c => c.Close);
    }

    private IEnumerable<double> CalculateRSI(IReadOnlyList<Candle> candles, int period)
    {
        if (candles.Count < period + 1)
            return Enumerable.Repeat(50.0, candles.Count);

        var gains = new List<double>();
        var losses = new List<double>();

        for (int i = 1; i < candles.Count; i++)
        {
            var change = (double)(candles[i].Close - candles[i - 1].Close);
            gains.Add(change > 0 ? change : 0);
            losses.Add(change < 0 ? -change : 0);
        }

        var rsiValues = new List<double>();
        var avgGain = gains.Take(period).Average();
        var avgLoss = losses.Take(period).Average();

        if (avgLoss == 0)
        {
            rsiValues.Add(100.0);
        }
        else
        {
            var rs = avgGain / avgLoss;
            rsiValues.Add(100.0 - (100.0 / (1.0 + rs)));
        }

        for (int i = period; i < gains.Count; i++)
        {
            avgGain = (avgGain * (period - 1) + gains[i]) / period;
            avgLoss = (avgLoss * (period - 1) + losses[i]) / period;

            if (avgLoss == 0)
            {
                rsiValues.Add(100.0);
            }
            else
            {
                var rs = avgGain / avgLoss;
                rsiValues.Add(100.0 - (100.0 / (1.0 + rs)));
            }
        }

        return rsiValues;
    }
}

