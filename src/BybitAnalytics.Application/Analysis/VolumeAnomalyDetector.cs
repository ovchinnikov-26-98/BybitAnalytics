using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Реализует детекцию аномалий объёма на основе статистического анализа (окно + z-score).
/// <para>z-score показывает, на сколько стандартных отклонений текущий объём отличается от среднего по окну.</para>
/// </summary>
public sealed class VolumeAnomalyDetector
{
    private readonly IMarketDataRepository _repository;
    private readonly ILogger<VolumeAnomalyDetector> _logger;

    /// <summary>
    /// Размер окна (в свечах), по которому считаем базовую статистику объёмов.
    /// </summary>
    private const int DefaultWindowSize = 15;

    /// <summary>
    /// Минимальный модуль z-score, при превышении которого считаем объём аномальным.
    /// </summary>
    private const decimal DefaultThreshold = 2.5m;

    /// <summary>
    /// Включает использование робастной статистики (медиана + MAD) для расчёта z-score.
    /// </summary>
    private const bool UseRobustStatistics = true;

    /// <summary>
    /// Коэффициент масштабирования для MAD, чтобы привести к σ при нормальном распределении.
    /// </summary>
    private const decimal MadToSigmaScale = 1.4826m;

    /// <summary>
    /// Порог отношения классического σ к робастному σ, указывающий на наличие выбросов.
    /// </summary>
    private const decimal OutlierRatioThreshold = 2.0m;

    /// <summary>
    /// Порог модуля асимметрии распределения (skewness), при превышении которого выбирается робастный метод.
    /// </summary>
    private const decimal SkewnessThreshold = 1.0m;

    /// <summary>
    /// Минимальное число точек в окне для расчёта корр. skewness.
    /// </summary>
    private const int MinimumDataPointsForSkewness = 5;

    /// <summary>
    /// Метод детекции аномалий.
    /// </summary>
    private enum DetectionMethod
    {
        Classic,
        Robust,
        Auto
    }

    /// <summary>
    /// Выбранный метод детекции. Auto автоматически подберёт на основе данных окна.
    /// </summary>
    private const DetectionMethod SelectedDetectionMethod = DetectionMethod.Auto;

    public VolumeAnomalyDetector(IMarketDataRepository repository, ILogger<VolumeAnomalyDetector> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Рассчитывает аномалии для выбранного инструмента и интервала.
    /// </summary>
    /// <remarks>
    /// Аномалией считаем свечу, объём которой превышает средний по предыдущим N свечам более чем на DefaultThreshold стандартных отклонений.
    /// </remarks>
    public async Task<List<VolumeAnomaly>> DetectAsync(string symbol, string interval, CancellationToken cancellationToken)
    {
        // Загружаем всю историю свечей для тикера и интервала. Модель хранится в UTC.
        var candles = await _repository.GetCandlesAsync(symbol, interval, null, null, cancellationToken);

        // Если данных меньше окна, статистику посчитать нельзя — завершаем без аномалий.
        if (candles.Count < DefaultWindowSize)
        {
            _logger.LogDebug("Недостаточно свечей ({Count}) для анализа аномалий.", candles.Count);
            return [];
        }

        // Гарантируем сортировку по времени (на всякий случай, если репозиторий поменяется).
        var ordered = candles.OrderBy(c => c.OpenTime).ToList();
        var anomalies = new List<VolumeAnomaly>();

        // Предподсчёт ожидаемого интервала для детекта больших разрывов
        var expectedInterval = TimeSpan.FromMinutes(int.TryParse(interval, out var m) ? m : 0);

        // Скользящее окно (очередь) для эффективного расчёта среднего и дисперсии
        var windowQueue = new Queue<decimal>(DefaultWindowSize);
        decimal windowSum = 0m;

        // Инициализируем окно первыми N значениями
        for (var i = 0; i < DefaultWindowSize; i++)
        {
            var v = ordered[i].Volume;
            windowQueue.Enqueue(v);
            windowSum += v;
        }

        var detectionMetrics = new DetectionMetrics();

        for (var i = DefaultWindowSize; i < ordered.Count; i++)
        {
            var current = ordered[i];
            var prev = ordered[i - 1];

            // Обнаружение временных разрывов: если gap вдвое больше ожидаемого интервала — логируем
            if (expectedInterval > TimeSpan.Zero)
            {
                var timeGap = current.OpenTime - prev.OpenTime;
                if (timeGap <= TimeSpan.Zero)
                {
                    _logger.LogWarning("Некорректные временные метки: {Current} <= {Previous} для {Symbol} {Interval}",
                        current.OpenTime, prev.OpenTime, symbol, interval);
                    continue;
                }
                if (timeGap > expectedInterval + expectedInterval)
                {
                    _logger.LogDebug("Обнаружен временной разрыв: {Gap} для {Symbol} {Interval} ({Prev} -> {Curr})",
                        timeGap, symbol, interval, prev.OpenTime, current.OpenTime);
                }
            }

            // Комплексные статистики окна (классические + робастные)
            var stats = CalculateAllStatistics(windowQueue);

            var currentVolume = current.Volume;

            // Выбор метода z-score
            var method = SelectedDetectionMethod == DetectionMethod.Auto
                ? GetOptimalMethod(windowQueue, stats)
                : SelectedDetectionMethod;

            var useRobust = method == DetectionMethod.Robust && stats.MadScaled > 0;
            var zScore = useRobust
                ? (currentVolume - stats.Median) / stats.MadScaled
                : (stats.StdDev > 0 ? (currentVolume - stats.Mean) / stats.StdDev : 0m);

            detectionMetrics.TotalWindows++;
            if (method == DetectionMethod.Robust) detectionMetrics.RobustMethodUsed++;
            if (method == DetectionMethod.Classic) detectionMetrics.ClassicMethodUsed++;
            if (SelectedDetectionMethod == DetectionMethod.Auto)
            {
                if (method == DetectionMethod.Robust) detectionMetrics.AutoMethodSelectedRobust++;
                if (method == DetectionMethod.Classic) detectionMetrics.AutoMethodSelectedClassic++;
            }

            if (zScore != 0m && Math.Abs(zScore) >= DefaultThreshold)
            {
                var reasonSuffix = useRobust ? " (robust)" : "";

                anomalies.Add(new VolumeAnomaly
                {
                    Id = Guid.NewGuid(),
                    CandleId = current.Id,
                    Symbol = symbol.ToUpperInvariant(),
                    Interval = interval,
                    OpenTime = current.OpenTime,
                    Volume = currentVolume,
                    ZScore = zScore,
                    RollingAverage = useRobust ? stats.Median : stats.Mean,
                    RollingStandardDeviation = useRobust ? stats.MadScaled : stats.StdDev,
                    TriggerReason = $"Z-score{reasonSuffix} {zScore:F2} выше порога {DefaultThreshold}",
                    DetectedAtUtc = DateTimeOffset.UtcNow
                });
            }

            // Обновляем окно для следующей итерации: выкидываем самый старый и добавляем следующий объём
            if (i < ordered.Count - 1)
            {
                var oldest = windowQueue.Dequeue();
                windowSum -= oldest;

                var nextVolume = ordered[i + 1].Volume;
                windowQueue.Enqueue(nextVolume);
                windowSum += nextVolume;
            }
        }

        _logger.LogInformation("Обнаружено {Count} аномалий объёма для {Symbol} {Interval}.", anomalies.Count, symbol, interval);
        _logger.LogInformation("Метрики детекции (окна/методы): {Metrics}", JsonSerializer.Serialize(detectionMetrics));
        return anomalies;
    }

    private static decimal CalculateVariance(Queue<decimal> window, decimal mean)
    {
        if (window.Count == 0) return 0m;
        decimal sumSq = 0m;
        foreach (var v in window)
        {
            var diff = v - mean;
            sumSq += diff * diff;
        }
        return sumSq / window.Count;
    }

    /// <summary>
    /// Робастные статистики: медиана и MAD (median absolute deviation).
    /// </summary>
    private static (decimal median, decimal mad) CalculateRobustStats(Queue<decimal> window)
    {
        if (window.Count == 0)
        {
            return (0m, 0m);
        }

        var sorted = window.OrderBy(v => v).ToList();
        decimal median;
        var n = sorted.Count;
        if (n % 2 == 1)
        {
            median = sorted[n / 2];
        }
        else
        {
            median = (sorted[(n / 2) - 1] + sorted[n / 2]) / 2m;
        }

        var deviations = sorted
            .Select(v => Math.Abs(v - median))
            .OrderBy(d => d)
            .ToList();

        decimal mad;
        if (n % 2 == 1)
        {
            mad = deviations[n / 2];
        }
        else
        {
            mad = (deviations[(n / 2) - 1] + deviations[n / 2]) / 2m;
        }

        return (median, mad);
    }

    private sealed class WindowStatistics
    {
        public decimal Mean { get; init; }
        public decimal Variance { get; init; }
        public decimal StdDev { get; init; }
        public decimal Median { get; init; }
        public decimal MadRaw { get; init; }
        public decimal MadScaled { get; init; }
    }

    private static WindowStatistics CalculateAllStatistics(Queue<decimal> window)
    {
        var mean = window.Sum() / window.Count;
        var variance = CalculateVariance(window, mean);
        var stdDev = variance > 0 ? (decimal)Math.Sqrt((double)variance) : 0m;
        var (median, madRaw) = CalculateRobustStatsOptimized(window);
        var madScaled = madRaw > 0 ? madRaw * MadToSigmaScale : 0m;

        return new WindowStatistics
        {
            Mean = mean,
            Variance = variance,
            StdDev = stdDev,
            Median = median,
            MadRaw = madRaw,
            MadScaled = madScaled
        };
    }

    private sealed class DetectionMetrics
    {
        public int TotalWindows { get; set; }
        public int ClassicMethodUsed { get; set; }
        public int RobustMethodUsed { get; set; }
        public int AutoMethodSelectedRobust { get; set; }
        public int AutoMethodSelectedClassic { get; set; }
    }

    /// <summary>
    /// Оптимизированный расчёт медианы и MAD без полной сортировки (quickselect).
    /// </summary>
    private static (decimal median, decimal mad) CalculateRobustStatsOptimized(Queue<decimal> window)
    {
        var n = window.Count;
        if (n == 0) return (0m, 0m);

        var data = window.ToArray();
        var kHigh = n / 2;
        var median = QuickSelect(data, kHigh);

        if (n % 2 == 0)
        {
            var kLow = kHigh - 1;
            var median2 = QuickSelect(data, kLow);
            median = (median + median2) / 2m;
        }

        var deviations = new decimal[n];
        for (var i = 0; i < n; i++)
        {
            deviations[i] = Math.Abs(data[i] - median);
        }

        var mad = QuickSelect(deviations, kHigh);
        if (n % 2 == 0)
        {
            var mad2 = QuickSelect(deviations, kHigh - 1);
            mad = (mad + mad2) / 2m;
        }

        return (median, mad);
    }

    /// <summary>
    /// Быстрый выбор k-й порядковой статистики (0-based) методом quickselect.
    /// Средняя сложность O(n).
    /// </summary>
    private static decimal QuickSelect(decimal[] array, int k)
    {
        if (array.Length == 0) return 0m;
        if (k <= 0) return array.Min();
        if (k >= array.Length - 1) return array.Max();

        var left = 0;
        var right = array.Length - 1;
        var rng = new Random(17);

        while (true)
        {
            if (left == right)
            {
                return array[left];
            }

            var pivotIndex = left + rng.Next(right - left + 1);
            pivotIndex = Partition(array, left, right, pivotIndex);

            if (k == pivotIndex)
            {
                return array[k];
            }
            else if (k < pivotIndex)
            {
                right = pivotIndex - 1;
            }
            else
            {
                left = pivotIndex + 1;
            }
        }
    }

    private static int Partition(decimal[] array, int left, int right, int pivotIndex)
    {
        var pivotValue = array[pivotIndex];
        (array[pivotIndex], array[right]) = (array[right], array[pivotIndex]);
        var storeIndex = left;

        for (var i = left; i < right; i++)
        {
            if (array[i] < pivotValue)
            {
                (array[storeIndex], array[i]) = (array[i], array[storeIndex]);
                storeIndex++;
            }
        }

        (array[right], array[storeIndex]) = (array[storeIndex], array[right]);
        return storeIndex;
    }

    /// <summary>
    /// Автоматический выбор метода детекции на основе устойчивости данных.
    /// </summary>
    private static DetectionMethod GetOptimalMethod(Queue<decimal> window, WindowStatistics stats)
    {
        if (window.Count < MinimumDataPointsForSkewness || stats.MadRaw <= 0m)
        {
            return DetectionMethod.Classic;
        }

        var classicStdDev = stats.StdDev;
        var robustStdDev = stats.MadScaled;
        if (classicStdDev <= 0 || robustStdDev <= 0)
        {
            return DetectionMethod.Classic;
        }

        var outlierRatio = classicStdDev / robustStdDev;
        var skewness = window.Count >= MinimumDataPointsForSkewness
            ? CalculateSkewness(window, stats.Mean, classicStdDev)
            : 0m;

        return outlierRatio > OutlierRatioThreshold || Math.Abs(skewness) > SkewnessThreshold
            ? DetectionMethod.Robust
            : DetectionMethod.Classic;
    }

    private static decimal CalculateSkewness(Queue<decimal> data, decimal mean, decimal stdDev)
    {
        if (stdDev == 0) return 0m;
        var n = data.Count;
        if (n < 3) return 0m;

        decimal sumCubes = 0m;
        foreach (var x in data)
        {
            var d = x - mean;
            sumCubes += d * d * d;
        }

        // Несмещённая выборочная оценка skewness (с коррекцией на размер выборки)
        var skewness = (sumCubes / n) / (stdDev * stdDev * stdDev);
        var correction = (decimal)Math.Sqrt((double)(n * (n - 1))) / (n - 2);
        return skewness * correction;
    }
}

