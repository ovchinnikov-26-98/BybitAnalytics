using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Contracts;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Ingestion;

/// <summary>
/// Отвечает за получение актуальных данных с биржи, сохранение их в хранилище и запуск анализа.
/// </summary>
public sealed class MarketDataIngestionService
{
    private readonly IMarketDataProvider _marketDataProvider;
    private readonly IMarketDataRepository _repository;
    private readonly VolumeAnomalyDetector _anomalyDetector;
    private readonly ILogger<MarketDataIngestionService> _logger;

    public MarketDataIngestionService(
        IMarketDataProvider marketDataProvider,
        IMarketDataRepository repository,
        VolumeAnomalyDetector anomalyDetector,
        ILogger<MarketDataIngestionService> logger)
    {
        _marketDataProvider = marketDataProvider;
        _repository = repository;
        _anomalyDetector = anomalyDetector;
        _logger = logger;
    }

    /// <summary>
    /// Основная точка выполнения пайплайна: скачивает свечи и ордербук, сохраняет и запускает анализ.
    /// </summary>
    public async Task<MarketDataIngestionResult> IngestAsync(MarketDataIngestionRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Начинаем сбор данных: {Symbol} {Interval} c {Start} по {End}", request.Symbol, request.Interval, request.StartTime, request.EndTime);

        var candles = await FetchCandlesAsync(request, cancellationToken);
        await _repository.UpsertCandlesAsync(candles, cancellationToken);

        var orderBookStored = 0;
        if (request.IncludeOrderBookSnapshot)
        {
            var snapshot = await FetchOrderBookAsync(request.Symbol, cancellationToken);
            if (snapshot is not null)
            {
                await _repository.UpsertOrderBookSnapshotsAsync(new[] { snapshot }, cancellationToken);
                orderBookStored = 1;
            }
        }

        var anomalies = await _anomalyDetector.DetectAsync(request.Symbol, request.Interval, cancellationToken);
        await _repository.UpsertVolumeAnomaliesAsync(anomalies, cancellationToken);

        return new MarketDataIngestionResult(
            CandlesStored: candles.Count,
            OrderBookSnapshotsStored: orderBookStored,
            VolumeAnomaliesDetected: anomalies.Count);
    }

    /// <summary>
    /// Получает свечи с API, конвертирует DTO в доменные сущности и убирает дубликаты по ключу.
    /// </summary>
    private async Task<List<Candle>> FetchCandlesAsync(MarketDataIngestionRequest request, CancellationToken cancellationToken)
    {
        var startUtc = request.StartTime.ToUniversalTime();
        var endUtc = request.EndTime?.ToUniversalTime();

        var slices = await _marketDataProvider.GetKlinesAsync(
            request.Symbol,
            request.Interval,
            startUtc,
            endUtc,
            cancellationToken);

        return slices
            .Select(slice =>
            {
                var openMoscow = MoscowTime.Convert(slice.OpenTime);
                var closeMoscow = MoscowTime.Convert(slice.CloseTime);

                return new Candle
                {
                    Id = Guid.NewGuid(),
                    Symbol = request.Symbol.ToUpperInvariant(),
                    Interval = request.Interval,
                    OpenTime = MoscowTime.ToUtc(openMoscow),
                    CloseTime = MoscowTime.ToUtc(closeMoscow),
                    Open = slice.Open,
                    High = slice.High,
                    Low = slice.Low,
                    Close = slice.Close,
                    Volume = slice.Volume,
                    Turnover = slice.Turnover,
                    CreatedAtUtc = MoscowTime.UtcNow
                };
            })
            .DistinctBy(c => new { c.Symbol, c.Interval, c.OpenTime })
            .ToList();
    }

    /// <summary>
    /// Загружает единичный снимок стакана и дополнительно рассчитывает derived метрики (spread, дисбаланс).
    /// </summary>
    private async Task<OrderBookSnapshot?> FetchOrderBookAsync(string symbol, CancellationToken cancellationToken)
    {
        var depth = await _marketDataProvider.GetOrderBookAsync(symbol, cancellationToken);

        if (depth is null)
        {
            return null;
        }

        var bestBid = depth.BestBidPrice;
        var bestAsk = depth.BestAskPrice;
        var spread = bestAsk > 0 ? bestAsk - bestBid : 0m;

        decimal SumSide(IEnumerable<OrderBookLevel> levels)
            => levels.Sum(l => l.Quantity * l.Price);

        var bidUsd = SumSide(depth.Bids);
        var askUsd = SumSide(depth.Asks);
        var imbalance = (bidUsd + askUsd) == 0 ? 0 : (bidUsd - askUsd) / (bidUsd + askUsd);

        var capturedMoscow = MoscowTime.Convert(depth.Timestamp);

        return new OrderBookSnapshot
        {
            Id = Guid.NewGuid(),
            Symbol = symbol.ToUpperInvariant(),
            CapturedAt = MoscowTime.ToUtc(capturedMoscow),
            BestBidPrice = bestBid,
            BestBidQuantity = depth.BestBidQuantity,
            BestAskPrice = bestAsk,
            BestAskQuantity = depth.BestAskQuantity,
            BidAskSpread = spread,
            BidVolumeUsd = bidUsd,
            AskVolumeUsd = askUsd,
            Imbalance = imbalance,
            CreatedAtUtc = MoscowTime.UtcNow
        };
    }
}

