using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Вычисляет метрики скорости изменения (velocity) цены и объёма для свечей.
/// </summary>
public sealed class VelocityMetricsCalculator
{
    private readonly IMarketDataRepository _repository;
    private readonly ILogger<VelocityMetricsCalculator> _logger;

    public VelocityMetricsCalculator(
        IMarketDataRepository repository,
        ILogger<VelocityMetricsCalculator> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Вычисляет velocity метрики для указанного инструмента и интервала.
    /// </summary>
    /// <param name="symbol">Символ инструмента (например, BTCUSDT).</param>
    /// <param name="interval">Интервал свечей (например, "60").</param>
    /// <param name="startTime">Начальное время для анализа (опционально).</param>
    /// <param name="endTime">Конечное время для анализа (опционально).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список velocity метрик для каждой свечи.</returns>
    public async Task<List<VelocityMetrics>> CalculateAsync(
        string symbol,
        string interval,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default)
    {
        // Загружаем свечи для анализа
        var candles = await _repository.GetCandlesAsync(symbol, interval, startTime, endTime, cancellationToken);

        if (candles.Count < 3)
        {
            _logger.LogDebug(
                "Недостаточно свечей ({Count}) для расчёта velocity метрик. Требуется минимум 3 свечи.",
                candles.Count);
            return [];
        }

        // Сортируем свечи по времени (на всякий случай)
        var ordered = candles.OrderBy(c => c.OpenTime).ToList();
        var metrics = new List<VelocityMetrics>();

        // Предварительно накапливаем velocities для расчёта ускорений
        var priceVelocities = new List<decimal>();
        var volumeVelocities = new List<decimal>();

        // Вычисляем velocity метрики для каждой свечи, начиная со второй (нужна история)
        for (var i = 1; i < ordered.Count; i++)
        {
            var current = ordered[i];
            var previous = ordered[i - 1];

            // Проверяем данные предыдущей свечи
            if (previous.Close == 0)
            {
                continue;
            }

            // Фактическая длительность между свечами (в минутах) — для нормализации
            var timeSpan = current.OpenTime - previous.OpenTime;
            var minutes = (decimal)timeSpan.TotalMinutes;
            if (minutes <= 0)
            {
                _logger.LogDebug("Пропущена свеча с некорректным временем: {Time} (prev: {PrevTime}) для {Symbol} {Interval}",
                    current.OpenTime, previous.OpenTime, symbol, interval);
                continue;
            }

            // === Расчёт Price Velocity (первая производная цены) ===
            // Процентное изменение цены за шаг, нормализованное по минутам
            var priceChange = current.Close - previous.Close;
            var priceVelocityStepPercent = (priceChange / previous.Close) * 100m;
            var priceVelocityPerMinute = priceVelocityStepPercent / minutes;

            // Ограничение на выбросы (опционально логируем)
            const decimal MaxReasonableChangePerMinute = 50m;
            if (Math.Abs(priceVelocityPerMinute) > MaxReasonableChangePerMinute)
            {
                _logger.LogWarning("Подозрительно высокое изменение цены: {Velocity}%/min для {Symbol} {Interval} ({From} -> {To})",
                    priceVelocityPerMinute, symbol, interval, previous.OpenTime, current.OpenTime);
            }

            // === Расчёт Volume Velocity (первая производная объёма) ===
            // Процентное изменение объёма относительно предыдущей свечи, нормализованное по минутам
            decimal volumeVelocityPerMinute = 0m;
            if (previous.Volume != 0)
            {
                var volumeChange = (decimal)current.Volume - (decimal)previous.Volume;
                var volumeVelocityStepPercent = (volumeChange / (decimal)previous.Volume) * 100m;
                volumeVelocityPerMinute = volumeVelocityStepPercent / minutes;
            }
            else
            {
                // Fallback: если предыдущий объём был 0, используем абсолютный признак изменения
                // Единицы согласованы (%/мин)
                volumeVelocityPerMinute = current.Volume > 0 ? (100m / minutes) : 0m;
            }

            // Накапливаем последовательности velocity для расчёта ускорений
            priceVelocities.Add(priceVelocityPerMinute);
            volumeVelocities.Add(volumeVelocityPerMinute);

            // === Расчёт Price Acceleration (вторая производная цены) ===
            // Ускорение = разница текущей и предыдущей velocity (уже в %/мин)
            decimal priceAcceleration = 0m;
            if (priceVelocities.Count >= 2)
            {
                priceAcceleration = priceVelocities[priceVelocities.Count - 1] - priceVelocities[priceVelocities.Count - 2];
            }

            // === Расчёт Volume Acceleration (вторая производная объёма) ===
            // Ускорение = разница текущей и предыдущей velocity (уже в %/мин)
            decimal volumeAcceleration = 0m;
            if (volumeVelocities.Count >= 2)
            {
                volumeAcceleration = volumeVelocities[volumeVelocities.Count - 1] - volumeVelocities[volumeVelocities.Count - 2];
            }

            var metric = new VelocityMetrics
            {
                Id = Guid.NewGuid(),
                Symbol = symbol,
                Interval = interval,
                OpenTime = current.OpenTime,
                CandleId = current.Id,
                PriceVelocity = priceVelocityPerMinute,
                PriceAcceleration = priceAcceleration,
                VolumeVelocity = volumeVelocityPerMinute,
                VolumeAcceleration = volumeAcceleration,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            metrics.Add(metric);
        }

        _logger.LogDebug(
            "Вычислено {Count} velocity метрик (%/min) для {Symbol} {Interval}.",
            metrics.Count,
            symbol,
            interval);

        return metrics;
    }
}

