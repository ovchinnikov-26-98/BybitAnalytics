using BybitAnalytics.Application.Configuration;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Application.Signals.Rules;

/// <summary>
/// Правило для детекции всплеска скорости цены (Price Velocity Spike).
/// Срабатывает при резком ускорении роста цены в сочетании с объёмом.
/// <para>Примеры использования:</para>
/// <para>1. С автономным backtesting:</para>
/// <code>
/// var rule = new PriceVelocitySpikeRule(logger, thresholdsOptions);
/// var result = await rule.EvaluateAsync(context);
/// if (result.IsTriggered &amp;&amp; result.Level &gt;= SignalLevel.Warning)
/// {
///     // Сигнал достаточно сильный для торговли
///     await tradingEngine.ExecuteSignalAsync(result);
/// }
/// </code>
/// <para>2. С risk management системой:</para>
/// <code>
/// if (result.Level == SignalLevel.Entry)
/// {
///     // Критический всплеск - увеличить лимиты риска
///     riskEngine.IncreaseRiskLimits(symbol, 1.5);
/// }
/// </code>
/// </summary>
public sealed class PriceVelocitySpikeRule : ISignalRule
{
    private readonly ILogger<PriceVelocitySpikeRule> _logger;
    private readonly SignalRuleThresholdsOptions _thresholdsOptions;

    /// <summary>
    /// Множитель для ужесточения порогов для токенов с большим количеством spikes.
    /// </summary>
    private const decimal HighSpikesMultiplier = 1.5m;

    public string RuleName => "PriceVelocitySpike";

    public PriceVelocitySpikeRule(
        ILogger<PriceVelocitySpikeRule> logger,
        IOptions<SignalRuleThresholdsOptions> thresholdsOptions)
    {
        _logger = logger;
        _thresholdsOptions = thresholdsOptions.Value;
    }

    public Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken = default)
    {
        // Проверяем наличие недавних velocity метрик
        var recentMetrics = context.VelocityMetrics
            .Where(v => v.OpenTime >= context.AnalysisTimeUtc.AddHours(-1))
            .OrderByDescending(v => v.OpenTime)
            .ToList();

        if (recentMetrics.Count == 0)
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Берём самую последнюю метрику
        var latestMetric = recentMetrics.First();

        // Проверяем только растущие цены (положительная velocity)
        if (latestMetric.PriceVelocity <= 0)
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Дополнительные проверки качества сигнала
        if (!IsSignalQualityGood(recentMetrics, context))
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Основная логика определения уровня
        var (level, confidence, reason) = CalculateSignalLevel(latestMetric, recentMetrics, context);

        if (level.HasValue)
        {
            var metrics = CreateMetrics(latestMetric, recentMetrics, context);

            _logger.LogDebug(
                "PriceVelocitySpike правило сработало для {Symbol}: уровень {Level}, уверенность {Confidence}%, {Reason}",
                context.Symbol,
                level.Value,
                confidence,
                reason);

            return Task.FromResult(SignalRuleResult.Triggered(
                level.Value,
                reason,
                confidence,
                latestMetric.OpenTime,
                null,
                metrics));
        }

        return Task.FromResult(SignalRuleResult.NotTriggered());
    }

    /// <summary>
    /// Проверяет качество сигнала на основе дополнительных критериев.
    /// </summary>
    private bool IsSignalQualityGood(IReadOnlyList<VelocityMetrics> recentMetrics, SignalRuleContext context)
    {
        var latest = recentMetrics.First();
        var thresholds = GetThresholds(context);

        // Проверка на физически невозможные значения
        var maxReasonable = _thresholdsOptions.PriceVelocitySpike.MaxReasonablePriceVelocity > 0
            ? _thresholdsOptions.PriceVelocitySpike.MaxReasonablePriceVelocity
            : 50m;

        if (Math.Abs(latest.PriceVelocity) > maxReasonable)
        {
            _logger.LogWarning(
                "Подозрительно высокая скорость цены: {Velocity}%/период для {Symbol}. Сигнал отброшен.",
                latest.PriceVelocity,
                context.Symbol);
            return false;
        }

        // Проверка подтверждения тренда
        if (!IsTrendConfirmed(recentMetrics, thresholds.MinimumPositivePeriods))
        {
            _logger.LogDebug("Тренд не подтвержден: недостаточно периодов роста");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Проверяет, подтвержден ли тренд роста на основе последних периодов.
    /// </summary>
    private bool IsTrendConfirmed(IReadOnlyList<VelocityMetrics> recentMetrics, int minimumPositivePeriods)
    {
        if (recentMetrics.Count < 3) return false;

        var recentPositive = recentMetrics
            .Take(3)
            .Count(m => m.PriceVelocity > 0);

        return recentPositive >= minimumPositivePeriods;
    }

    /// <summary>
    /// Рассчитывает уровень сигнала, уверенность и причину на основе velocity метрик.
    /// </summary>
    private (SignalLevel? Level, decimal Confidence, string Reason) CalculateSignalLevel(
        VelocityMetrics latestMetric,
        IReadOnlyList<VelocityMetrics> recentMetrics,
        SignalRuleContext context)
    {
        var priceVelocity = latestMetric.PriceVelocity;
        var priceAcceleration = latestMetric.PriceAcceleration;
        var volumeVelocity = latestMetric.VolumeVelocity;
        
        // Получаем пороги с учетом качества токена
        var thresholds = GetThresholds(context);
        var hasVolumeConfirmation = volumeVelocity >= thresholds.MinVolumeVelocity;

        SignalLevel? level = null;
        decimal confidence = 0m;
        string reason = string.Empty;

        // Бонус за устойчивый тренд
        var trendBonus = IsTrendConfirmed(recentMetrics, thresholds.MinimumPositivePeriods) 
            ? thresholds.TrendConfirmationBonus 
            : 0m;

        if (priceVelocity >= thresholds.EntryPriceVelocity)
        {
            if (priceAcceleration >= thresholds.EntryAcceleration && hasVolumeConfirmation)
            {
                level = SignalLevel.Entry;
                confidence = Math.Min(90m, 60m + priceVelocity * 3m + priceAcceleration * 5m) + trendBonus;
                reason = $"Критический всплеск: рост {priceVelocity:F2}%/период, ускорение {priceAcceleration:F2}%/период², объём +{volumeVelocity:F2}%";
            }
            else if (hasVolumeConfirmation)
            {
                level = SignalLevel.Warning;
                confidence = Math.Min(75m, 45m + priceVelocity * 3m) + trendBonus;
                reason = $"Сильный всплеск: рост {priceVelocity:F2}%/период, объём +{volumeVelocity:F2}%";
            }
            else
            {
                level = SignalLevel.Observation;
                confidence = Math.Min(60m, 30m + priceVelocity * 3m) + trendBonus;
                reason = $"Быстрый рост: {priceVelocity:F2}%/период (без объёма)";
            }
        }
        else if (priceVelocity >= thresholds.WarningPriceVelocity)
        {
            if (hasVolumeConfirmation)
            {
                level = SignalLevel.Warning;
                confidence = Math.Min(70m, 35m + priceVelocity * 4m) + trendBonus;
                reason = $"Умеренный всплеск: рост {priceVelocity:F2}%/период, объём +{volumeVelocity:F2}%";
            }
            else
            {
                level = SignalLevel.Observation;
                confidence = Math.Min(55m, 25m + priceVelocity * 4m) + trendBonus;
                reason = $"Рост цены: {priceVelocity:F2}%/период (без объёма)";
            }
        }
        else if (priceVelocity >= thresholds.ObservationPriceVelocity && hasVolumeConfirmation)
        {
            level = SignalLevel.Observation;
            confidence = Math.Min(50m, 20m + priceVelocity * 5m) + trendBonus;
            reason = $"Начало роста: {priceVelocity:F2}%/период, объём +{volumeVelocity:F2}%";
        }

        // Добавляем пометку о применении строгих порогов
        if (HasManyPriceSpikes(context) && level.HasValue)
        {
            reason += " (строгие пороги для токена с большим количеством spikes)";
        }

        return (level, confidence, reason);
    }

    /// <summary>
    /// Получает пороги с учетом качества токена.
    /// </summary>
    private (decimal ObservationPriceVelocity, decimal WarningPriceVelocity, decimal EntryPriceVelocity, 
             decimal EntryAcceleration, decimal MinVolumeVelocity, int MinimumPositivePeriods, 
             decimal TrendConfirmationBonus) GetThresholds(SignalRuleContext context)
    {
        var config = _thresholdsOptions.PriceVelocitySpike;
        
        var observation = config.ObservationPriceVelocity > 0 
            ? config.ObservationPriceVelocity 
            : 2.0m;
        var warning = config.WarningPriceVelocity > 0 
            ? config.WarningPriceVelocity 
            : 4.0m;
        var entry = config.EntryPriceVelocity > 0 
            ? config.EntryPriceVelocity 
            : 6.0m;
        var entryAccel = config.EntryAcceleration > 0 
            ? config.EntryAcceleration 
            : 2.0m;
        var minVolume = config.MinVolumeVelocity > 0 
            ? config.MinVolumeVelocity 
            : 50.0m;
        var minPeriods = config.MinimumPositivePeriods > 0 
            ? config.MinimumPositivePeriods 
            : 2;
        var trendBonus = config.TrendConfirmationBonus > 0 
            ? config.TrendConfirmationBonus 
            : 5.0m;

        // Для токенов с большим количеством spikes увеличиваем пороги
        if (HasManyPriceSpikes(context))
        {
            observation *= HighSpikesMultiplier;
            warning *= HighSpikesMultiplier;
            entry *= HighSpikesMultiplier;
            entryAccel *= HighSpikesMultiplier;
        }

        return (observation, warning, entry, entryAccel, minVolume, minPeriods, trendBonus);
    }

    /// <summary>
    /// Проверяет, имеет ли токен большое количество резких движений (spikes).
    /// </summary>
    private bool HasManyPriceSpikes(SignalRuleContext context)
    {
        if (context.TokenQuality?.Metrics == null)
        {
            return false;
        }

        var metrics = context.TokenQuality.Metrics;
        
        // Проверяем, если PriceSpikesCount > 10% от всех свечей
        var spikesPercent = metrics.CandlesAnalyzed > 0
            ? (metrics.PriceSpikesCount * 100.0 / metrics.CandlesAnalyzed)
            : 0;
        
        return spikesPercent > 10.0;
    }

    /// <summary>
    /// Создает словарь метрик для velocity метрик.
    /// </summary>
    private Dictionary<string, object> CreateMetrics(
        VelocityMetrics latestMetric,
        IReadOnlyList<VelocityMetrics> recentMetrics,
        SignalRuleContext context)
    {
        var thresholds = GetThresholds(context);
        return new Dictionary<string, object>
        {
            ["PriceVelocity"] = latestMetric.PriceVelocity,
            ["PriceAcceleration"] = latestMetric.PriceAcceleration,
            ["VolumeVelocity"] = latestMetric.VolumeVelocity,
            ["VolumeAcceleration"] = latestMetric.VolumeAcceleration,
            ["HasVolumeConfirmation"] = latestMetric.VolumeVelocity >= thresholds.MinVolumeVelocity,
            ["TrendConfirmed"] = IsTrendConfirmed(recentMetrics, thresholds.MinimumPositivePeriods),
            ["PositivePeriodsCount"] = recentMetrics.Take(3).Count(m => m.PriceVelocity > 0),
            ["HasManySpikes"] = HasManyPriceSpikes(context)
        };
    }
}

