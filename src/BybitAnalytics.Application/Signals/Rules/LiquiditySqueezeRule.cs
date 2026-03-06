using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Signals.Rules;

/// <summary>
/// Правило для детекции сжатия ликвидности (Liquidity Squeeze).
/// Срабатывает при быстром уменьшении depth и росте cost-to-move.
/// </summary>
public sealed class LiquiditySqueezeRule : ISignalRule
{
    private readonly ILogger<LiquiditySqueezeRule> _logger;

    /// <summary>
    /// Порог скорости истощения ликвидности для уровня Observation (в % за минуту).
    /// </summary>
    private const decimal ObservationThresholdPercentPerMinute = -3m;

    /// <summary>
    /// Порог скорости истощения ликвидности для уровня Warning (в % за минуту).
    /// </summary>
    private const decimal WarningThresholdPercentPerMinute = -5m;

    /// <summary>
    /// Порог скорости истощения ликвидности для уровня Entry (в % за минуту).
    /// </summary>
    private const decimal EntryThresholdPercentPerMinute = -8m;

    /// <summary>
    /// Порог скорости изменения cost-to-move для уровня Entry (в % за минуту).
    /// </summary>
    private const decimal EntryCostToMoveVelocityThresholdPercentPerMinute = 10m;

    /// <summary>
    /// Минимальная длительность события для учета (в минутах).
    /// </summary>
    private const decimal MinimumEventDurationMinutes = 2m;

    /// <summary>
    /// Минимальная начальная depth для анализа (в %).
    /// </summary>
    private const decimal MinimumInitialDepth = 0.1m;

    /// <summary>
    /// Бонус к confidence при двустороннем сжатии.
    /// </summary>
    private const decimal BidirectionalSqueezeBonus = 10m;

    public string RuleName => "LiquiditySqueeze";

    public LiquiditySqueezeRule(ILogger<LiquiditySqueezeRule> logger)
    {
        _logger = logger;
    }

    public Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken = default)
    {
        // Проверяем наличие событий истощения ликвидности
        var recentDrainEvents = context.LiquidityDrainEvents
            .Where(e => e.IsSignificant && e.StartTimeUtc >= context.AnalysisTimeUtc.AddHours(-1))
            .OrderByDescending(e => e.StartTimeUtc)
            .ToList();

        if (recentDrainEvents.Count == 0)
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Берём самое последнее значимое событие
        var latestEvent = recentDrainEvents.First();

        // Дополнительные проверки качества данных
        if (!IsValidLiquidityEvent(latestEvent))
        {
            return Task.FromResult(SignalRuleResult.NotTriggered());
        }

        // Основная логика определения уровня
        var (level, confidence, reason) = CalculateSignalLevel(latestEvent);

        if (level.HasValue)
        {
            var metrics = CreateMetrics(latestEvent);

            _logger.LogDebug(
                "LiquiditySqueeze правило сработало для {Symbol}: уровень {Level}, уверенность {Confidence}%, {Reason}",
                context.Symbol,
                level.Value,
                confidence,
                reason);

            return Task.FromResult(SignalRuleResult.Triggered(
                level.Value,
                reason,
                confidence,
                latestEvent.StartTimeUtc,
                latestEvent.EndTimeUtc,
                metrics));
        }

        return Task.FromResult(SignalRuleResult.NotTriggered());
    }

    /// <summary>
    /// Проверяет валидность события истощения ликвидности.
    /// </summary>
    private bool IsValidLiquidityEvent(LiquidityDrainEvent drainEvent)
    {
        // Проверка длительности
        var duration = (decimal)(drainEvent.EndTimeUtc - drainEvent.StartTimeUtc).TotalMinutes;
        if (duration < MinimumEventDurationMinutes)
        {
            _logger.LogDebug("Слишком кратковременное событие: {Duration} мин", duration);
            return false;
        }

        // Проверка начальной depth
        if (drainEvent.InitialBidDepth1Percent < MinimumInitialDepth)
        {
            _logger.LogDebug("Слишком малая начальная depth: {Depth}%", 
                drainEvent.InitialBidDepth1Percent);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Рассчитывает уровень сигнала, уверенность и причину на основе события истощения ликвидности.
    /// </summary>
    private (SignalLevel? Level, decimal Confidence, string Reason) CalculateSignalLevel(LiquidityDrainEvent drainEvent)
    {
        var bidDrainSpeed = drainEvent.BidDrainSpeedPercentPerMinute;
        var costToMoveVelocity = drainEvent.CostToMoveBidVelocityPercentPerMinute;

        SignalLevel? level = null;
        decimal confidence = 0m;
        string reason = string.Empty;

        // Проверка на двустороннее сжатие
        var isBidirectional = drainEvent.BidDrainSpeedPercentPerMinute <= ObservationThresholdPercentPerMinute &&
                             drainEvent.AskDrainSpeedPercentPerMinute <= ObservationThresholdPercentPerMinute;

        var bidirectionalBonus = isBidirectional ? BidirectionalSqueezeBonus : 0m;

        if (bidDrainSpeed <= EntryThresholdPercentPerMinute)
        {
            if (costToMoveVelocity >= EntryCostToMoveVelocityThresholdPercentPerMinute)
            {
                level = SignalLevel.Entry;
                confidence = Math.Min(90m, 60m + Math.Abs(bidDrainSpeed) * 2m) + bidirectionalBonus;
                reason = $"Критическое сжатие ликвидности: bid -{Math.Abs(bidDrainSpeed):F2}%/мин, cost +{costToMoveVelocity:F2}%/мин";
            }
            else
            {
                level = SignalLevel.Warning;
                confidence = Math.Min(75m, 50m + Math.Abs(bidDrainSpeed) * 2m) + bidirectionalBonus;
                reason = $"Сильное истощение ликвидности: bid -{Math.Abs(bidDrainSpeed):F2}%/мин";
            }
        }
        else if (bidDrainSpeed <= WarningThresholdPercentPerMinute)
        {
            level = SignalLevel.Warning;
            confidence = Math.Min(70m, 40m + Math.Abs(bidDrainSpeed) * 3m) + bidirectionalBonus;
            reason = $"Умеренное истощение: bid -{Math.Abs(bidDrainSpeed):F2}%/мин";
        }
        else if (bidDrainSpeed <= ObservationThresholdPercentPerMinute)
        {
            level = SignalLevel.Observation;
            confidence = Math.Min(50m, 20m + Math.Abs(bidDrainSpeed) * 5m) + bidirectionalBonus;
            reason = $"Начальное истощение: bid -{Math.Abs(bidDrainSpeed):F2}%/мин";
        }

        if (isBidirectional && level.HasValue)
        {
            reason += " (двустороннее)";
        }

        return (level, confidence, reason);
    }

    /// <summary>
    /// Создает словарь метрик для события истощения ликвидности.
    /// </summary>
    private Dictionary<string, object> CreateMetrics(LiquidityDrainEvent drainEvent)
    {
        return new Dictionary<string, object>
        {
            ["BidDrainSpeedPercentPerMinute"] = drainEvent.BidDrainSpeedPercentPerMinute,
            ["AskDrainSpeedPercentPerMinute"] = drainEvent.AskDrainSpeedPercentPerMinute,
            ["CostToMoveBidVelocityPercentPerMinute"] = drainEvent.CostToMoveBidVelocityPercentPerMinute,
            ["CostToMoveAskVelocityPercentPerMinute"] = drainEvent.CostToMoveAskVelocityPercentPerMinute,
            ["InitialBidDepth1Percent"] = drainEvent.InitialBidDepth1Percent,
            ["FinalBidDepth1Percent"] = drainEvent.FinalBidDepth1Percent,
            ["EventDurationMinutes"] = (drainEvent.EndTimeUtc - drainEvent.StartTimeUtc).TotalMinutes
        };
    }
}

