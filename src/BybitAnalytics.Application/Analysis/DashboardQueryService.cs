using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Notifications;
using BybitAnalytics.Application.Signals;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Собирает агрегированные данные для отображения на дашборде (свечи, аномалии, ордербуки, velocity метрики, сигналы).
/// </summary>
public sealed class DashboardQueryService
{
    private readonly IMarketDataRepository _repository;
    private readonly IOrderBookDepthRepository _orderBookDepthRepository;
    private readonly VelocityMetricsCalculator _velocityCalculator;
    private readonly LiquidityDrainAnalyzer _liquidityDrainAnalyzer;
    private readonly SignalRuleEngine _signalRuleEngine;
    private readonly IPumpSignalRepository _signalRepository;
    private readonly ITelegramNotifier? _telegramNotifier;
    private readonly ILogger<DashboardQueryService> _logger;

    public DashboardQueryService(
        IMarketDataRepository repository,
        IOrderBookDepthRepository orderBookDepthRepository,
        VelocityMetricsCalculator velocityCalculator,
        LiquidityDrainAnalyzer liquidityDrainAnalyzer,
        SignalRuleEngine signalRuleEngine,
        IPumpSignalRepository signalRepository,
        ITelegramNotifier? telegramNotifier,
        ILogger<DashboardQueryService> logger)
    {
        _repository = repository;
        _orderBookDepthRepository = orderBookDepthRepository;
        _velocityCalculator = velocityCalculator;
        _liquidityDrainAnalyzer = liquidityDrainAnalyzer;
        _signalRuleEngine = signalRuleEngine;
        _signalRepository = signalRepository;
        _telegramNotifier = telegramNotifier;
        _logger = logger;
    }

    /// <summary>
    /// Возвращает агрегированный ответ для UI; использует параллельное чтение данных и расчёт метрик.
    /// </summary>
    public async Task<DashboardResponse> GetAsync(DashboardRequest request, CancellationToken cancellationToken)
    {
        var symbol = request.Symbol.ToUpperInvariant();

        var candlesTask = _repository.GetCandlesAsync(symbol, request.Interval, request.StartTime, request.EndTime, cancellationToken);
        var anomaliesTask = _repository.GetVolumeAnomaliesAsync(symbol, request.Interval, request.StartTime, request.EndTime, cancellationToken);
        var orderBooksTask = _repository.GetOrderBookSnapshotsAsync(symbol, request.StartTime, request.EndTime, cancellationToken);

        await Task.WhenAll(candlesTask, anomaliesTask, orderBooksTask);

        var candles = candlesTask.Result;
        var anomalies = anomaliesTask.Result;
        var orderBooks = orderBooksTask.Result;

        if (candles.Count == 0)
        {
            _logger.LogInformation("Свечи для {Symbol} {Interval} не найдены, возвращаем пустой отчет.", symbol, request.Interval);
            return new DashboardResponse(
                symbol,
                request.Interval,
                [],
                [],
                [],
                [],
                [],
                [],
                new DashboardStatistics(0, 0, 0, 0, 0, 0, 0, 0, 0));
        }

        var candlePoints = candles
            .Select(c => new CandlePoint(
                MoscowTime.Convert(c.OpenTime),
                MoscowTime.Convert(c.CloseTime),
                c.Open,
                c.High,
                c.Low,
                c.Close,
                c.Volume))
            .ToList();

        var anomalyPoints = anomalies
            .Select(a => new VolumeAnomalyPoint(
                MoscowTime.Convert(a.OpenTime),
                a.Volume,
                a.ZScore,
                a.RollingAverage,
                a.RollingStandardDeviation,
                a.TriggerReason))
            .ToList();

        var orderPoints = orderBooks
            .Select(o => new OrderBookPoint(
                MoscowTime.Convert(o.CapturedAt),
                o.BestBidPrice,
                o.BestAskPrice,
                o.BidAskSpread,
                o.BidVolumeUsd,
                o.AskVolumeUsd,
                o.Imbalance))
            .ToList();

        // Расчёт velocity метрик
        var velocityMetricsTask = _velocityCalculator.CalculateAsync(
            symbol,
            request.Interval,
            request.StartTime,
            request.EndTime,
            cancellationToken);

        // Анализ истощения ликвидности
        var liquidityDrainEventsTask = _liquidityDrainAnalyzer.AnalyzeAsync(
            symbol,
            request.StartTime,
            request.EndTime,
            cancellationToken);

        await Task.WhenAll(velocityMetricsTask, liquidityDrainEventsTask);

        var velocityMetrics = velocityMetricsTask.Result;
        var liquidityDrainEvents = liquidityDrainEventsTask.Result;

        // Сохраняем velocity метрики в базу данных для последующего анализа
        if (velocityMetrics.Count > 0)
        {
            try
            {
                await _repository.UpsertVelocityMetricsAsync(velocityMetrics, cancellationToken);
                _logger.LogDebug(
                    "Сохранено {Count} velocity метрик для {Symbol} {Interval}.",
                    velocityMetrics.Count,
                    symbol,
                    request.Interval);
            }
            catch (Exception ex)
            {
                // Логируем ошибку, но не прерываем выполнение
                _logger.LogWarning(ex, "Не удалось сохранить velocity метрики в базу данных.");
            }
        }

        // Сохраняем события истощения ликвидности в базу данных
        if (liquidityDrainEvents.Count > 0)
        {
            try
            {
                await _repository.UpsertLiquidityDrainEventsAsync(liquidityDrainEvents, cancellationToken);
                _logger.LogDebug(
                    "Сохранено {Count} событий истощения ликвидности для {Symbol}.",
                    liquidityDrainEvents.Count,
                    symbol);
            }
            catch (Exception ex)
            {
                // Логируем ошибку, но не прерываем выполнение
                _logger.LogWarning(ex, "Не удалось сохранить события истощения ликвидности в базу данных.");
            }
        }

        var velocityPoints = velocityMetrics
            .Select(v => new VelocityMetricsPoint(
                MoscowTime.Convert(v.OpenTime),
                v.PriceVelocity,
                v.PriceAcceleration,
                v.VolumeVelocity,
                v.VolumeAcceleration))
            .ToList();

        var liquidityDrainPoints = liquidityDrainEvents
            .Select(e => new LiquidityDrainEventPoint(
                MoscowTime.Convert(e.StartTimeUtc),
                MoscowTime.Convert(e.EndTimeUtc),
                e.BidDrainSpeedPercentPerMinute,
                e.AskDrainSpeedPercentPerMinute,
                e.CostToMoveBidVelocityPercentPerMinute,
                e.CostToMoveAskVelocityPercentPerMinute,
                e.IsSignificant,
                e.TriggerReason))
            .ToList();

        // Генерация сигналов через систему правил
        var signals = new List<Core.Models.PumpSignal>();
        try
        {
            // Загружаем OrderBookDepthSnapshots для контекста правил
            var orderBookDepthSnapshots = await _orderBookDepthRepository.GetSnapshotsAsync(
                symbol,
                request.StartTime,
                request.EndTime,
                cancellationToken);

            // Создаём контекст для правил
            var ruleContext = new SignalRuleContext
            {
                Symbol = symbol,
                Interval = request.Interval,
                AnalysisTimeUtc = request.EndTime ?? DateTimeOffset.UtcNow,
                VelocityMetrics = velocityMetrics,
                LiquidityDrainEvents = liquidityDrainEvents,
                VolumeAnomalies = anomalies,
                OrderBookSnapshots = orderBookDepthSnapshots
            };

            // Оцениваем все правила
            var generatedSignals = await _signalRuleEngine.EvaluateAllRulesAsync(ruleContext, excludedRuleNames: null, cancellationToken);

            // Сохраняем сигналы в базу данных
            if (generatedSignals.Count > 0)
            {
                await _signalRepository.CreateAsync(generatedSignals, cancellationToken);
                _logger.LogInformation(
                    "Сгенерировано и сохранено {Count} сигналов для {Symbol}",
                    generatedSignals.Count,
                    symbol);

                // Отправляем уведомления в Telegram (если настроено)
                if (_telegramNotifier != null)
                {
                    try
                    {
                        var sentCount = await _telegramNotifier.SendSignalNotificationsAsync(generatedSignals, cancellationToken);
                        _logger.LogInformation(
                            "Отправлено {SentCount} из {TotalCount} Telegram уведомлений для {Symbol}",
                            sentCount,
                            generatedSignals.Count,
                            symbol);
                    }
                    catch (Exception ex)
                    {
                        // Логируем ошибку, но не прерываем выполнение
                        _logger.LogWarning(ex, "Не удалось отправить уведомления в Telegram");
                    }
                }
            }

            signals = generatedSignals.ToList();
        }
        catch (Exception ex)
        {
            // Логируем ошибку, но не прерываем выполнение
            _logger.LogWarning(ex, "Не удалось сгенерировать сигналы для {Symbol}", symbol);
        }

        // Загружаем существующие сигналы из базы данных для отображения
        var existingSignals = await _signalRepository.GetAsync(
            symbol,
            request.StartTime,
            request.EndTime,
            null,
            cancellationToken);

        // Объединяем новые и существующие сигналы (убираем дубликаты по Id)
        var allSignals = signals
            .Concat(existingSignals)
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .ToList();

        var signalPoints = allSignals
            .Select(s => new PumpSignalPoint(
                s.Id,
                MoscowTime.Convert(s.DetectedAtUtc),
                MoscowTime.Convert(s.StartTimeUtc),
                s.EndTimeUtc.HasValue ? MoscowTime.Convert(s.EndTimeUtc.Value) : null,
                s.Level,
                s.RuleName,
                s.Reason,
                s.Confidence,
                s.IsConfirmed))
            .ToList();

        var statistics = CalculateStatistics(candles, orderBooks, velocityMetrics);

        return new DashboardResponse(
            symbol,
            request.Interval,
            candlePoints,
            anomalyPoints,
            orderPoints,
            velocityPoints,
            liquidityDrainPoints,
            signalPoints,
            statistics);
    }

    /// <summary>
    /// Вычисляет базовые метрики, которые показываем карточками (объём, спред, дисбаланс, доходность, velocity).
    /// </summary>
    private static DashboardStatistics CalculateStatistics(
        IReadOnlyList<Core.Models.Candle> candles,
        IReadOnlyList<Core.Models.OrderBookSnapshot> orderBooks,
        IReadOnlyList<Core.Models.VelocityMetrics> velocityMetrics)
    {
        var avgVolume = candles.Average(c => c.Volume);
        var volumeVariance = candles.Sum(c => Math.Pow((double)(c.Volume - avgVolume), 2)) / candles.Count;
        var volumeStdDev = (decimal)Math.Sqrt(volumeVariance);

        var avgSpread = orderBooks.Count > 0 ? orderBooks.Average(o => o.BidAskSpread) : 0m;
        var avgImbalance = orderBooks.Count > 0 ? orderBooks.Average(o => o.Imbalance) : 0m;

        var returns = new List<decimal>();
        for (var i = 1; i < candles.Count; i++)
        {
            var previous = candles[i - 1];
            var current = candles[i];
            if (previous.Close == 0)
            {
                continue;
            }

            returns.Add((current.Close - previous.Close) / previous.Close);
        }

        var avgReturn = returns.Count > 0 ? returns.Average() : 0m;

        // Средние velocity метрики
        var avgPriceVelocity = velocityMetrics.Count > 0 ? velocityMetrics.Average(v => v.PriceVelocity) : 0m;
        var avgPriceAcceleration = velocityMetrics.Count > 0 ? velocityMetrics.Average(v => v.PriceAcceleration) : 0m;
        var avgVolumeVelocity = velocityMetrics.Count > 0 ? velocityMetrics.Average(v => v.VolumeVelocity) : 0m;
        var avgVolumeAcceleration = velocityMetrics.Count > 0 ? velocityMetrics.Average(v => v.VolumeAcceleration) : 0m;

        return new DashboardStatistics(
            AverageVolume: avgVolume,
            VolumeStdDev: volumeStdDev,
            AverageSpread: avgSpread,
            AverageImbalance: avgImbalance,
            AverageReturn: avgReturn,
            AveragePriceVelocity: avgPriceVelocity,
            AveragePriceAcceleration: avgPriceAcceleration,
            AverageVolumeVelocity: avgVolumeVelocity,
            AverageVolumeAcceleration: avgVolumeAcceleration);
    }
}

