using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Сервис для анализа сигналов и расчета win rate на основе реальных движений цены.
/// </summary>
public sealed class SignalAnalysisService
{
    private readonly IPumpSignalRepository _signalRepository;
    private readonly IMarketDataRepository _marketDataRepository;
    private readonly ILogger<SignalAnalysisService> _logger;

    // Пороги для определения успешности сигнала
    private const decimal MinPriceChangePercent = 2.0m; // Минимальное изменение цены для успешного сигнала (2%)
    private const int MaxLookaheadMinutes = 120; // Максимальное время после сигнала для проверки движения (2 часа)
    private const int MinLookaheadMinutes = 5; // Минимальное время после сигнала для проверки движения (5 минут)

    public SignalAnalysisService(
        IPumpSignalRepository signalRepository,
        IMarketDataRepository marketDataRepository,
        ILogger<SignalAnalysisService> logger)
    {
        _signalRepository = signalRepository;
        _marketDataRepository = marketDataRepository;
        _logger = logger;
    }

    /// <summary>
    /// Анализирует токены с низким win rate и возвращает причины проблем.
    /// </summary>
    public async Task<LowWinRateAnalysisResult> AnalyzeLowWinRateTokensAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        double minWinRate = 30.0,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Анализ токенов с низким win rate (< {MinWinRate}%) с {StartTime} по {EndTime}",
            minWinRate,
            startTime,
            endTime);

        var analysisResult = await AnalyzeSignalsAsync(startTime, endTime, cancellationToken);

        var lowWinRateTokens = analysisResult.BySymbol
            .Where(kvp => kvp.Value.WinRate < minWinRate)
            .OrderBy(kvp => kvp.Value.WinRate)
            .ToList();

        return new LowWinRateAnalysisResult
        {
            StartTime = startTime,
            EndTime = endTime,
            MinWinRateThreshold = minWinRate,
            LowWinRateTokens = lowWinRateTokens.Select(kvp => new TokenWinRateInfo
            {
                Symbol = kvp.Key,
                WinRate = kvp.Value.WinRate,
                TotalSignals = kvp.Value.Total,
                SuccessfulSignals = kvp.Value.Successful,
                AveragePriceChange = kvp.Value.AveragePriceChange
            }).ToList()
        };
    }

    /// <summary>
    /// Анализирует все сигналы за указанный период и рассчитывает win rate.
    /// </summary>
    public async Task<SignalAnalysisResult> AnalyzeSignalsAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Начинаем анализ сигналов с {StartTime} по {EndTime}",
            startTime,
            endTime);

        // Получаем все сигналы за период
        var allSignals = await _signalRepository.GetAllAsync(
            startTime,
            endTime,
            level: null,
            cancellationToken);

        _logger.LogInformation("Найдено {Count} сигналов за период", allSignals.Count);

        if (allSignals.Count == 0)
        {
            return new SignalAnalysisResult
            {
                StartTime = startTime,
                EndTime = endTime,
                TotalSignals = 0
            };
        }

        // Группируем сигналы по символам для эффективной загрузки данных
        var signalsBySymbol = allSignals.GroupBy(s => s.Symbol).ToList();

        var analyzedSignals = new List<AnalyzedSignal>();
        var processedCount = 0;

        foreach (var symbolGroup in signalsBySymbol)
        {
            var symbol = symbolGroup.Key;
            var signals = symbolGroup.ToList();

            try
            {
                // Загружаем свечи для этого символа
                var candles = await _marketDataRepository.GetCandlesAsync(
                    symbol,
                    "15", // Используем 15-минутные свечи для анализа
                    startTime.AddHours(-1), // Загружаем немного раньше для контекста
                    endTime.AddHours(3), // И немного позже для проверки движений
                    cancellationToken);

                if (candles.Count == 0)
                {
                    _logger.LogWarning("Не найдено свечей для {Symbol}, пропускаем анализ", symbol);
                    continue;
                }

                // Анализируем каждый сигнал
                foreach (var signal in signals)
                {
                    var analyzed = await AnalyzeSingleSignalAsync(signal, candles, cancellationToken);
                    analyzedSignals.Add(analyzed);
                    processedCount++;

                    if (processedCount % 100 == 0)
                    {
                        _logger.LogDebug("Обработано {Count} из {Total} сигналов", processedCount, allSignals.Count);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при анализе сигналов для {Symbol}", symbol);
            }
        }

        _logger.LogInformation("Анализ завершен. Обработано {Count} сигналов", analyzedSignals.Count);

        // Рассчитываем статистику
        return CalculateStatistics(analyzedSignals, startTime, endTime);
    }

    /// <summary>
    /// Анализирует один сигнал и определяет, был ли он успешным.
    /// </summary>
    private async Task<AnalyzedSignal> AnalyzeSingleSignalAsync(
        PumpSignal signal,
        IReadOnlyList<Candle> candles,
        CancellationToken cancellationToken)
    {
        var signalTime = signal.DetectedAtUtc;
        var signalPrice = GetPriceAtTime(candles, signalTime);

        if (signalPrice == null)
        {
            return new AnalyzedSignal
            {
                Signal = signal,
                IsSuccessful = false,
                PriceChangePercent = 0,
                Reason = "Не найдена цена на момент сигнала"
            };
        }

        // Ищем максимальное движение цены в течение следующих 2 часов
        var maxPriceChange = 0m;
        var minPriceChange = 0m;
        var bestPrice = signalPrice.Value;
        var worstPrice = signalPrice.Value;

        var lookaheadEnd = signalTime.AddMinutes(MaxLookaheadMinutes);
        var lookaheadStart = signalTime.AddMinutes(MinLookaheadMinutes);

        foreach (var candle in candles)
        {
            if (candle.OpenTime < lookaheadStart || candle.OpenTime > lookaheadEnd)
                continue;

            // Проверяем максимальный рост (high)
            var highChange = ((candle.High - signalPrice.Value) / signalPrice.Value) * 100;
            if (highChange > maxPriceChange)
            {
                maxPriceChange = highChange;
                bestPrice = candle.High;
            }

            // Проверяем максимальное падение (low)
            var lowChange = ((candle.Low - signalPrice.Value) / signalPrice.Value) * 100;
            if (lowChange < minPriceChange)
            {
                minPriceChange = lowChange;
                worstPrice = candle.Low;
            }
        }

        // Определяем направление сигнала на основе метрик (если есть)
        var direction = DetermineSignalDirection(signal);

        // Сигнал считается успешным, если:
        // - Для LONG: цена выросла на MinPriceChangePercent или больше
        // - Для SHORT: цена упала на MinPriceChangePercent или больше
        // - Для UNKNOWN: цена изменилась на MinPriceChangePercent в любую сторону
        var isSuccessful = direction switch
        {
            SignalDirection.LONG => maxPriceChange >= MinPriceChangePercent,
            SignalDirection.SHORT => minPriceChange <= -MinPriceChangePercent,
            SignalDirection.UNKNOWN => Math.Abs(maxPriceChange) >= MinPriceChangePercent || Math.Abs(minPriceChange) >= MinPriceChangePercent,
            _ => maxPriceChange >= MinPriceChangePercent // По умолчанию считаем LONG
        };

        var priceChange = direction switch
        {
            SignalDirection.LONG => maxPriceChange,
            SignalDirection.SHORT => Math.Abs(minPriceChange),
            _ => Math.Max(Math.Abs(maxPriceChange), Math.Abs(minPriceChange))
        };

        return new AnalyzedSignal
        {
            Signal = signal,
            IsSuccessful = isSuccessful,
            PriceChangePercent = priceChange,
            MaxPriceChangePercent = maxPriceChange,
            MinPriceChangePercent = minPriceChange,
            Direction = direction,
            SignalPrice = signalPrice.Value,
            BestPrice = bestPrice,
            WorstPrice = worstPrice,
            Reason = isSuccessful
                ? $"Цена изменилась на {priceChange:F2}% в ожидаемом направлении"
                : $"Цена не достигла порога {MinPriceChangePercent}% (макс: {maxPriceChange:F2}%, мин: {minPriceChange:F2}%)"
        };
    }

    /// <summary>
    /// Определяет направление сигнала на основе метрик.
    /// </summary>
    private SignalDirection DetermineSignalDirection(PumpSignal signal)
    {
        // Пытаемся определить направление из метрик
        if (!string.IsNullOrWhiteSpace(signal.MetricsJson))
        {
            try
            {
                // Простая проверка на наличие ключевых слов в JSON
                var json = signal.MetricsJson.ToLowerInvariant();
                if (json.Contains("\"direction\":\"long\"") || json.Contains("\"direction\":\"up\""))
                    return SignalDirection.LONG;
                if (json.Contains("\"direction\":\"short\"") || json.Contains("\"direction\":\"down\""))
                    return SignalDirection.SHORT;
            }
            catch
            {
                // Игнорируем ошибки парсинга
            }
        }

        // По умолчанию считаем, что сигналы на pump (LONG)
        return SignalDirection.LONG;
    }

    /// <summary>
    /// Получает цену на указанное время из свечей.
    /// </summary>
    private decimal? GetPriceAtTime(IReadOnlyList<Candle> candles, DateTimeOffset time)
    {
        // Ищем свечу, которая содержит это время
        var candle = candles.FirstOrDefault(c =>
            c.OpenTime <= time && (c.CloseTime >= time || c.OpenTime.AddMinutes(15) >= time));

        if (candle != null)
        {
            // Используем цену закрытия свечи или среднюю цену
            return candle.Close;
        }

        // Если не нашли, берем ближайшую свечу
        var nearest = candles
            .OrderBy(c => Math.Abs((c.OpenTime - time).TotalMinutes))
            .FirstOrDefault();

        return nearest?.Close;
    }

    /// <summary>
    /// Рассчитывает статистику на основе проанализированных сигналов.
    /// </summary>
    private SignalAnalysisResult CalculateStatistics(
        IReadOnlyList<AnalyzedSignal> analyzedSignals,
        DateTimeOffset startTime,
        DateTimeOffset endTime)
    {
        var totalSignals = analyzedSignals.Count;
        var successfulSignals = analyzedSignals.Count(s => s.IsSuccessful);
        var winRate = totalSignals > 0 ? (double)successfulSignals / totalSignals * 100 : 0;

        // Статистика по уровням
        var byLevel = analyzedSignals
            .GroupBy(s => s.Signal.Level)
            .ToDictionary(
                g => g.Key.ToString(),
                g => new LevelStatistics
                {
                    Total = g.Count(),
                    Successful = g.Count(s => s.IsSuccessful),
                    WinRate = g.Count() > 0 ? (double)g.Count(s => s.IsSuccessful) / g.Count() * 100 : 0,
                    AveragePriceChange = g.Where(s => s.IsSuccessful).Any()
                        ? (double)g.Where(s => s.IsSuccessful).Average(s => (double)s.PriceChangePercent)
                        : 0,
                    AverageConfidence = g.Any() ? (double)g.Average(s => s.Signal.Confidence) : 0
                });

        // Статистика по правилам
        var byRule = analyzedSignals
            .GroupBy(s => s.Signal.RuleName)
            .ToDictionary(
                g => g.Key,
                g => new RuleStatistics
                {
                    Total = g.Count(),
                    Successful = g.Count(s => s.IsSuccessful),
                    WinRate = g.Count() > 0 ? (double)g.Count(s => s.IsSuccessful) / g.Count() * 100 : 0,
                    AveragePriceChange = g.Where(s => s.IsSuccessful).Any()
                        ? (double)g.Where(s => s.IsSuccessful).Average(s => (double)s.PriceChangePercent)
                        : 0,
                    AverageConfidence = g.Any() ? (double)g.Average(s => s.Signal.Confidence) : 0
                });

        // Статистика по символам
        var bySymbol = analyzedSignals
            .GroupBy(s => s.Signal.Symbol)
            .OrderByDescending(g => g.Count())
            .Take(20)
            .ToDictionary(
                g => g.Key,
                g => new SymbolStatistics
                {
                    Total = g.Count(),
                    Successful = g.Count(s => s.IsSuccessful),
                    WinRate = g.Count() > 0 ? (double)g.Count(s => s.IsSuccessful) / g.Count() * 100 : 0,
                    AveragePriceChange = g.Where(s => s.IsSuccessful).Any()
                        ? (double)g.Where(s => s.IsSuccessful).Average(s => s.PriceChangePercent)
                        : 0
                });

        // Статистика по направлениям
        var byDirection = analyzedSignals
            .GroupBy(s => s.Direction)
            .ToDictionary(
                g => g.Key.ToString(),
                g => new DirectionStatistics
                {
                    Total = g.Count(),
                    Successful = g.Count(s => s.IsSuccessful),
                    WinRate = g.Count() > 0 ? (double)g.Count(s => s.IsSuccessful) / g.Count() * 100 : 0,
                    AveragePriceChange = g.Where(s => s.IsSuccessful).Any()
                        ? (double)g.Where(s => s.IsSuccessful).Average(s => s.PriceChangePercent)
                        : 0
                });

        // Топ успешных сигналов
        var topSuccessful = analyzedSignals
            .Where(s => s.IsSuccessful)
            .OrderByDescending(s => s.PriceChangePercent)
            .Take(10)
            .Select(s => new SignalDetail
            {
                SignalId = s.Signal.Id,
                Symbol = s.Signal.Symbol,
                Level = s.Signal.Level.ToString(),
                RuleName = s.Signal.RuleName,
                DetectedAt = s.Signal.DetectedAtUtc,
                Confidence = s.Signal.Confidence,
                PriceChangePercent = s.PriceChangePercent,
                Direction = s.Direction.ToString()
            })
            .ToList();

        // Топ неудачных сигналов
        var topFailed = analyzedSignals
            .Where(s => !s.IsSuccessful)
            .OrderByDescending(s => Math.Abs(s.MaxPriceChangePercent))
            .Take(10)
            .Select(s => new SignalDetail
            {
                SignalId = s.Signal.Id,
                Symbol = s.Signal.Symbol,
                Level = s.Signal.Level.ToString(),
                RuleName = s.Signal.RuleName,
                DetectedAt = s.Signal.DetectedAtUtc,
                Confidence = s.Signal.Confidence,
                PriceChangePercent = s.MaxPriceChangePercent,
                Direction = s.Direction.ToString()
            })
            .ToList();

        return new SignalAnalysisResult
        {
            StartTime = startTime,
            EndTime = endTime,
            TotalSignals = totalSignals,
            SuccessfulSignals = successfulSignals,
            WinRate = winRate,
            AveragePriceChange = analyzedSignals.Where(s => s.IsSuccessful).Any()
                ? analyzedSignals.Where(s => s.IsSuccessful).Average(s => (double)s.PriceChangePercent)
                : 0,
            AverageConfidence = analyzedSignals.Any() ? (double)analyzedSignals.Average(s => s.Signal.Confidence) : 0,
            ByLevel = byLevel,
            ByRule = byRule,
            BySymbol = bySymbol,
            ByDirection = byDirection,
            TopSuccessfulSignals = topSuccessful,
            TopFailedSignals = topFailed
        };
    }
}

/// <summary>
/// Результат анализа одного сигнала.
/// </summary>
internal sealed class AnalyzedSignal
{
    public PumpSignal Signal { get; set; } = null!;
    public bool IsSuccessful { get; set; }
    public decimal PriceChangePercent { get; set; }
    public decimal MaxPriceChangePercent { get; set; }
    public decimal MinPriceChangePercent { get; set; }
    public SignalDirection Direction { get; set; }
    public decimal SignalPrice { get; set; }
    public decimal BestPrice { get; set; }
    public decimal WorstPrice { get; set; }
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Направление сигнала.
/// </summary>
internal enum SignalDirection
{
    LONG,
    SHORT,
    UNKNOWN
}

