using BybitAnalytics.Application.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// Контроллер для диагностики данных и проверки наличия данных для анализа.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class DiagnosticsController : ControllerBase
{
    private readonly IMarketDataRepository _marketDataRepository;
    private readonly IOrderBookDepthRepository _orderBookDepthRepository;
    private readonly IPumpSignalRepository _pumpSignalRepository;

    public DiagnosticsController(
        IMarketDataRepository marketDataRepository,
        IOrderBookDepthRepository orderBookDepthRepository,
        IPumpSignalRepository pumpSignalRepository)
    {
        _marketDataRepository = marketDataRepository;
        _orderBookDepthRepository = orderBookDepthRepository;
        _pumpSignalRepository = pumpSignalRepository;
    }

    /// <summary>
    /// Проверяет наличие данных для токена за указанный период.
    /// </summary>
    [HttpGet("check-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> CheckData(
        [FromQuery] string symbol,
        [FromQuery] string interval,
        [FromQuery] DateTimeOffset startTime,
        [FromQuery] DateTimeOffset endTime,
        CancellationToken cancellationToken)
    {
        symbol = symbol.ToUpperInvariant();

        var candles = await _marketDataRepository.GetCandlesAsync(
            symbol, interval, startTime, endTime, cancellationToken);

        var anomalies = await _marketDataRepository.GetVolumeAnomaliesAsync(
            symbol, interval, startTime, endTime, cancellationToken);

        var orderBookSnapshots = await _marketDataRepository.GetOrderBookSnapshotsAsync(
            symbol, startTime, endTime, cancellationToken);

        var orderBookDepthSnapshots = await _orderBookDepthRepository.GetSnapshotsAsync(
            symbol, startTime, endTime, cancellationToken);

        var signals = await _pumpSignalRepository.GetAsync(
            symbol, startTime, endTime, null, cancellationToken);

        // Анализ данных
        var hasPriceSpike = false;
        var maxPriceChange = 0m;
        var priceChangeTime = (DateTimeOffset?)null;

        if (candles.Count >= 2)
        {
            var firstCandle = candles.OrderBy(c => c.OpenTime).First();
            var lastCandle = candles.OrderByDescending(c => c.OpenTime).First();

            // Ищем максимальное изменение цены
            foreach (var candle in candles.OrderBy(c => c.OpenTime))
            {
                var change = ((candle.Close - firstCandle.Open) / firstCandle.Open) * 100m;
                if (Math.Abs(change) > Math.Abs(maxPriceChange))
                {
                    maxPriceChange = change;
                    priceChangeTime = candle.OpenTime;
                }
            }

            hasPriceSpike = Math.Abs(maxPriceChange) >= 50m; // 50% изменение = значительное
        }

        return Ok(new
        {
            Symbol = symbol,
            Interval = interval,
            Period = new
            {
                Start = startTime,
                End = endTime,
                DurationHours = (endTime - startTime).TotalHours
            },
            DataAvailability = new
            {
                Candles = new
                {
                    Count = candles.Count,
                    HasData = candles.Count > 0,
                    FirstCandleTime = candles.OrderBy(c => c.OpenTime).FirstOrDefault()?.OpenTime,
                    LastCandleTime = candles.OrderByDescending(c => c.OpenTime).FirstOrDefault()?.OpenTime
                },
                VolumeAnomalies = new
                {
                    Count = anomalies.Count,
                    HasData = anomalies.Count > 0,
                    MaxZScore = anomalies.Count > 0 ? anomalies.Max(a => Math.Abs(a.ZScore)) : (decimal?)null
                },
                OrderBookSnapshots = new
                {
                    Count = orderBookSnapshots.Count,
                    HasData = orderBookSnapshots.Count > 0
                },
                OrderBookDepthSnapshots = new
                {
                    Count = orderBookDepthSnapshots.Count,
                    HasData = orderBookDepthSnapshots.Count > 0,
                    FirstSnapshotTime = orderBookDepthSnapshots.OrderBy(s => s.CapturedAtUtc).FirstOrDefault()?.CapturedAtUtc,
                    LastSnapshotTime = orderBookDepthSnapshots.OrderByDescending(s => s.CapturedAtUtc).FirstOrDefault()?.CapturedAtUtc
                }
            },
            PriceAnalysis = candles.Count >= 2 ? new
            {
                FirstPrice = candles.OrderBy(c => c.OpenTime).First().Open,
                LastPrice = candles.OrderByDescending(c => c.OpenTime).First().Close,
                MaxPriceChangePercent = maxPriceChange,
                MaxPriceChangeTime = priceChangeTime,
                HasSignificantSpike = hasPriceSpike
            } : null,
            Signals = new
            {
                Count = signals.Count,
                HasSignals = signals.Count > 0,
                Signals = signals.Select(s => new
                {
                    s.Id,
                    s.Level,
                    s.RuleName,
                    s.Confidence,
                    s.DetectedAtUtc,
                    s.Reason
                })
            },
            Recommendations = GetRecommendations(
                candles.Count,
                orderBookDepthSnapshots.Count,
                anomalies.Count,
                signals.Count,
                hasPriceSpike)
        });
    }

    private static List<string> GetRecommendations(
        int candleCount,
        int depthSnapshotCount,
        int anomalyCount,
        int signalCount,
        bool hasPriceSpike)
    {
        var recommendations = new List<string>();

        if (candleCount == 0)
        {
            recommendations.Add("❌ Нет свечей в базе данных. Необходимо собрать данные через API /api/market-data/ingest или включить автоматический сбор.");
        }
        else if (candleCount < 10)
        {
            recommendations.Add("⚠️ Мало свечей в базе данных. Рекомендуется собрать больше данных для качественного анализа.");
        }

        if (depthSnapshotCount == 0)
        {
            recommendations.Add("❌ Нет данных стакана (OrderBookDepthSnapshots). Включите OrderBookIngestion.Enabled = true и добавьте токен в список отслеживаемых.");
        }
        else if (depthSnapshotCount < 50)
        {
            recommendations.Add("⚠️ Мало данных стакана. Для анализа нужны snapshots каждые 3 секунды.");
        }

        if (hasPriceSpike && signalCount == 0)
        {
            recommendations.Add("⚠️ Обнаружен значительный скачок цены, но сигналов не сгенерировано. Проверьте:");
            recommendations.Add("  1. Включен ли SignalGeneration.Enabled = true");
            recommendations.Add("  2. Достаточно ли данных для работы правил (velocity метрики, стаканы)");
            recommendations.Add("  3. Соответствуют ли данные порогам правил сигналов");
        }

        if (anomalyCount == 0 && hasPriceSpike)
        {
            recommendations.Add("⚠️ Нет аномалий объема при значительном скачке цены. Проверьте настройки VolumeAnomalyDetector.");
        }

        if (recommendations.Count == 0)
        {
            recommendations.Add("✅ Данные выглядят достаточными для анализа.");
        }

        return recommendations;
    }
}

