namespace BybitAnalytics.Core.Models;

/// <summary>
/// Событие истощения ликвидности в стакане.
/// </summary>
public class LiquidityDrainEvent
{
    public Guid Id { get; set; }

    /// <summary>
    /// Символ инструмента (например, BTCUSDT).
    /// </summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// Время начала события (UTC).
    /// </summary>
    public DateTimeOffset StartTimeUtc { get; set; }

    /// <summary>
    /// Время конца события (UTC).
    /// </summary>
    public DateTimeOffset EndTimeUtc { get; set; }

    /// <summary>
    /// Начальная глубина на уровне 1% (bid).
    /// </summary>
    public decimal InitialBidDepth1Percent { get; set; }

    /// <summary>
    /// Конечная глубина на уровне 1% (bid).
    /// </summary>
    public decimal FinalBidDepth1Percent { get; set; }

    /// <summary>
    /// Начальная глубина на уровне 1% (ask).
    /// </summary>
    public decimal InitialAskDepth1Percent { get; set; }

    /// <summary>
    /// Конечная глубина на уровне 1% (ask).
    /// </summary>
    public decimal FinalAskDepth1Percent { get; set; }

    /// <summary>
    /// Скорость истощения ликвидности bid (процент изменения в минуту).
    /// Отрицательное значение означает уменьшение глубины.
    /// </summary>
    public decimal BidDrainSpeedPercentPerMinute { get; set; }

    /// <summary>
    /// Скорость истощения ликвидности ask (процент изменения в минуту).
    /// Отрицательное значение означает уменьшение глубины.
    /// </summary>
    public decimal AskDrainSpeedPercentPerMinute { get; set; }

    /// <summary>
    /// Начальная стоимость сдвига цены на 1% (bid).
    /// </summary>
    public decimal InitialCostToMoveBid1Percent { get; set; }

    /// <summary>
    /// Конечная стоимость сдвига цены на 1% (bid).
    /// </summary>
    public decimal FinalCostToMoveBid1Percent { get; set; }

    /// <summary>
    /// Начальная стоимость сдвига цены на 1% (ask).
    /// </summary>
    public decimal InitialCostToMoveAsk1Percent { get; set; }

    /// <summary>
    /// Конечная стоимость сдвига цены на 1% (ask).
    /// </summary>
    public decimal FinalCostToMoveAsk1Percent { get; set; }

    /// <summary>
    /// Скорость изменения cost-to-move (bid) в процентах за минуту.
    /// Положительное значение означает увеличение стоимости (ликвидность ухудшается).
    /// </summary>
    public decimal CostToMoveBidVelocityPercentPerMinute { get; set; }

    /// <summary>
    /// Скорость изменения cost-to-move (ask) в процентах за минуту.
    /// Положительное значение означает увеличение стоимости (ликвидность ухудшается).
    /// </summary>
    public decimal CostToMoveAskVelocityPercentPerMinute { get; set; }

    /// <summary>
    /// Флаг, указывающий, является ли событие значимым (превышает пороговые значения).
    /// </summary>
    public bool IsSignificant { get; set; }

    /// <summary>
    /// Причина детекции события.
    /// </summary>
    public string TriggerReason { get; set; } = string.Empty;

    /// <summary>
    /// Время создания записи (UTC).
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; set; }
}

