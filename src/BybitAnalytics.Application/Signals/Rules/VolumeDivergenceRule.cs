using BybitAnalytics.Application.Configuration;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Application.Signals.Rules;

/// <summary>
/// Правило для детекции расхождения объёмов (Volume Divergence).
/// Срабатывает при аномальном объёме при относительно стабильной цене.
/// </summary>
public sealed class VolumeDivergenceRule : ISignalRule
{
    private readonly ILogger<VolumeDivergenceRule> _logger;
    private readonly SignalRuleThresholdsOptions _thresholdsOptions;

    /// <summary>
    /// Базовый минимальный Z-score для уровня Observation.
    /// </summary>
    private const decimal BaseObservationZScoreThreshold = 2.5m;

    /// <summary>
    /// Базовый минимальный Z-score для уровня Warning.
    /// </summary>
    private const decimal BaseWarningZScoreThreshold = 3.5m;

    /// <summary>
    /// Базовый минимальный Z-score для уровня Entry.
    /// </summary>
    private const decimal BaseEntryZScoreThreshold = 5.0m;

    /// <summary>
    /// Множитель для ужесточения порогов для нестабильных токенов.
    /// </summary>
    private const decimal UnstableTokenMultiplier = 1.5m;

    public string RuleName => "VolumeDivergence";

    public VolumeDivergenceRule(
        ILogger<VolumeDivergenceRule> logger,
        IOptions<SignalRuleThresholdsOptions> thresholdsOptions)
    {
        _logger = logger;
        _thresholdsOptions = thresholdsOptions.Value;
    }

    public Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken = default)
    {
        // Проверяем наличие недавних аномалий объёма
        var recentAnomalies = context.VolumeAnomalies
            .Where(a => a.DetectedAtUtc >= context.AnalysisTimeUtc.AddHours(-1))
            .OrderByDescending(a => a.DetectedAtUtc)
            .ToList();

        if (recentAnomalies.Count == 0)
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Берём самую последнюю аномалию
        var latestAnomaly = recentAnomalies.First();

        // Дополнительные проверки качества аномалии
        if (!IsValidVolumeAnomaly(latestAnomaly, context))
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        var correspondingVelocity = FindCorrespondingVelocity(latestAnomaly, context);

        // Проверка расхождения: аномальный объем + стабильная цена
        if (!IsVolumeDivergence(latestAnomaly, correspondingVelocity, context))
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        var (level, confidence, reason) = CalculateSignalLevel(latestAnomaly, correspondingVelocity, context);

        if (level.HasValue)
        {
            var metrics = CreateMetrics(latestAnomaly, correspondingVelocity);

            _logger.LogDebug(
                "VolumeDivergence правило сработало для {Symbol}: уровень {Level}, уверенность {Confidence}%, Z-score={ZScore}",
                context.Symbol,
                level.Value,
                confidence,
                Math.Abs(latestAnomaly.ZScore));

            return Task.FromResult(SignalRuleResult.Triggered(
                level.Value,
                reason,
                confidence,
                latestAnomaly.OpenTime,
                null,
                metrics));
        }

        return Task.FromResult(SignalRuleResult.NotTriggered());
    }

    /// <summary>
    /// Проверяет валидность аномалии объема.
    /// </summary>
    private bool IsValidVolumeAnomaly(VolumeAnomaly anomaly, SignalRuleContext context)
    {
        // Проверка на положительную аномалию (всплеск объема)
        if (anomaly.ZScore < 0)
        {
            _logger.LogDebug("Отрицательная аномалия объема (дефицит), пропускаем: Z-score={ZScore}", anomaly.ZScore);
            return false;
        }

        // Используем конфигурируемый минимальный абсолютный объем
        var minAbsoluteVolume = _thresholdsOptions.VolumeDivergence.MinimumAbsoluteVolume;
        
        // Для нестабильных токенов увеличиваем минимальный объем
        if (HasUnstableVolume(context))
        {
            minAbsoluteVolume *= UnstableTokenMultiplier;
            _logger.LogDebug("Применен увеличенный минимальный объем для нестабильного токена: {MinVolume}", minAbsoluteVolume);
        }

        // Проверка абсолютного объема
        if (anomaly.Volume < minAbsoluteVolume)
        {
            _logger.LogDebug("Аномалия с малым абсолютным объемом: {Volume} < {MinVolume}", anomaly.Volume, minAbsoluteVolume);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Находит соответствующую velocity метрику для аномалии объема.
    /// </summary>
    private VelocityMetrics? FindCorrespondingVelocity(VolumeAnomaly anomaly, SignalRuleContext context)
    {
        var windowMinutes = (int)_thresholdsOptions.VolumeDivergence.VelocityMatchingWindowMinutes;
        if (windowMinutes <= 0)
        {
            windowMinutes = 2; // Значение по умолчанию
        }

        return context.VelocityMetrics
            .Where(v => v.OpenTime >= anomaly.OpenTime.AddMinutes(-windowMinutes) &&
                       v.OpenTime <= anomaly.OpenTime.AddMinutes(windowMinutes))
            .OrderBy(v => Math.Abs((v.OpenTime - anomaly.OpenTime).TotalMinutes))
            .FirstOrDefault();
    }

    /// <summary>
    /// Проверяет, является ли ситуация расхождением объема (аномальный объем при стабильной цене).
    /// </summary>
    private bool IsVolumeDivergence(VolumeAnomaly anomaly, VelocityMetrics? velocity, SignalRuleContext context)
    {
        // Если нет данных о цене, считаем что расхождения нет
        if (velocity == null)
        {
            _logger.LogDebug("Нет данных о движении цены для аномалии объема");
            return false;
        }

        // Используем конфигурируемый максимальный порог изменения цены
        var maxPriceChange = _thresholdsOptions.VolumeDivergence.MaxPriceChange;
        
        // Для нестабильных токенов используем более строгий порог
        if (HasUnstableVolume(context))
        {
            maxPriceChange *= 0.7m; // Уменьшаем порог на 30%
            _logger.LogDebug("Применен более строгий порог изменения цены для нестабильного токена: {MaxPriceChange}%", maxPriceChange);
        }

        // Проверяем что цена не изменилась значительно
        var significantPriceMove = Math.Abs(velocity.PriceVelocity) > maxPriceChange;

        if (significantPriceMove)
        {
            _logger.LogDebug("Значительное движение цены: {Velocity}%/период > {MaxPriceChange}%/период, пропускаем аномалию",
                velocity.PriceVelocity,
                maxPriceChange);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Рассчитывает уровень сигнала, уверенность и причину на основе аномалии объема.
    /// </summary>
    private (SignalLevel? Level, decimal Confidence, string Reason) CalculateSignalLevel(
        VolumeAnomaly anomaly,
        VelocityMetrics? velocity,
        SignalRuleContext context)
    {
        var zScore = Math.Abs(anomaly.ZScore);
        var volumeRatio = anomaly.Volume / Math.Max(anomaly.RollingAverage, 1m);

        // Определяем пороги с учетом качества токена
        var (observationThreshold, warningThreshold, entryThreshold) = GetThresholds(context);

        SignalLevel? level = null;
        decimal confidence = 0m;
        string reason = string.Empty;

        if (zScore >= entryThreshold)
        {
            level = SignalLevel.Entry;
            confidence = Math.Min(85m, 50m + zScore * 5m);
            reason = $"Критическое расхождение: Z-score={zScore:F2}, объём ×{volumeRatio:F1}";
        }
        else if (zScore >= warningThreshold)
        {
            level = SignalLevel.Warning;
            confidence = Math.Min(70m, 35m + zScore * 5m);
            reason = $"Сильное расхождение: Z-score={zScore:F2}, объём ×{volumeRatio:F1}";
        }
        else if (zScore >= observationThreshold)
        {
            level = SignalLevel.Observation;
            confidence = Math.Min(55m, 20m + zScore * 5m);
            reason = $"Умеренное расхождение: Z-score={zScore:F2}, объём ×{volumeRatio:F1}";
        }

        // Добавляем информацию о движении цены
        if (level.HasValue && velocity != null)
        {
            reason += $", цена {velocity.PriceVelocity:+#.##;-#.##;0}%/период";
        }

        // Добавляем пометку о применении строгих порогов
        if (HasUnstableVolume(context) && level.HasValue)
        {
            reason += " (строгие пороги для нестабильного токена)";
        }

        return (level, confidence, reason);
    }

    /// <summary>
    /// Получает пороги Z-score с учетом качества токена.
    /// </summary>
    private (decimal ObservationThreshold, decimal WarningThreshold, decimal EntryThreshold) GetThresholds(SignalRuleContext context)
    {
        // Базовые пороги из конфигурации или константы
        var baseObservation = _thresholdsOptions.VolumeDivergence.MinZScore > 0
            ? _thresholdsOptions.VolumeDivergence.MinZScore
            : BaseObservationZScoreThreshold;
        
        var baseWarning = baseObservation * 1.4m; // Warning примерно в 1.4 раза выше Observation
        var baseEntry = baseObservation * 2.0m; // Entry примерно в 2 раза выше Observation

        // Для нестабильных токенов увеличиваем пороги
        if (HasUnstableVolume(context))
        {
            baseObservation *= UnstableTokenMultiplier;
            baseWarning *= UnstableTokenMultiplier;
            baseEntry *= UnstableTokenMultiplier;
        }

        return (baseObservation, baseWarning, baseEntry);
    }

    /// <summary>
    /// Проверяет, имеет ли токен нестабильный объем или высокую волатильность объема.
    /// </summary>
    private bool HasUnstableVolume(SignalRuleContext context)
    {
        if (context.TokenQuality?.Metrics == null)
        {
            return false;
        }

        var metrics = context.TokenQuality.Metrics;
        
        // Проверяем нестабильность объема (VolumeStability < 20%)
        if (metrics.VolumeStability < 20.0)
        {
            return true;
        }

        // Проверяем высокую волатильность объема (VolumeVolatility > 2x AverageVolume)
        var volumeVolatilityRatio = metrics.AverageVolume > 0
            ? (metrics.VolumeVolatility / metrics.AverageVolume)
            : 0;
        
        if (volumeVolatilityRatio > 2.0)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Создает словарь метрик для аномалии объема.
    /// </summary>
    private Dictionary<string, object> CreateMetrics(VolumeAnomaly anomaly, VelocityMetrics? velocity)
    {
        return new Dictionary<string, object>
        {
            ["ZScore"] = anomaly.ZScore,
            ["Volume"] = anomaly.Volume,
            ["RollingAverage"] = anomaly.RollingAverage,
            ["RollingStandardDeviation"] = anomaly.RollingStandardDeviation,
            ["VolumeRatio"] = anomaly.Volume / Math.Max(anomaly.RollingAverage, 1m),
            ["PriceVelocity"] = velocity?.PriceVelocity ?? 0m,
            ["PriceAcceleration"] = velocity?.PriceAcceleration ?? 0m
        };
    }
}

