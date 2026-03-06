namespace BybitAnalytics.Application.Configuration;

/// <summary>
/// Настройки порогов для правил детекции сигналов.
/// Позволяет настраивать пороги без изменения кода.
/// </summary>
public sealed class SignalRuleThresholdsOptions
{
    public const string SectionName = "SignalRuleThresholds";

    /// <summary>
    /// Пороги для PriceVelocitySpikeRule.
    /// </summary>
    public PriceVelocitySpikeThresholds PriceVelocitySpike { get; set; } = new();

    /// <summary>
    /// Пороги для LiquiditySqueezeRule.
    /// </summary>
    public LiquiditySqueezeThresholds LiquiditySqueeze { get; set; } = new();

    /// <summary>
    /// Пороги для VolumeDivergenceRule.
    /// </summary>
    public VolumeDivergenceThresholds VolumeDivergence { get; set; } = new();

    /// <summary>
    /// Пороги для WhaleAccumulationRule.
    /// </summary>
    public WhaleAccumulationThresholds WhaleAccumulation { get; set; } = new();
}

/// <summary>
/// Пороги для PriceVelocitySpikeRule.
/// </summary>
public sealed class PriceVelocitySpikeThresholds
{
    /// <summary>
    /// Минимальная скорость изменения цены для уровня Observation (в % за период).
    /// По умолчанию: 2.0
    /// </summary>
    public decimal ObservationPriceVelocity { get; set; } = 2.0m;

    /// <summary>
    /// Минимальная скорость изменения цены для уровня Warning (в % за период).
    /// По умолчанию: 4.0
    /// </summary>
    public decimal WarningPriceVelocity { get; set; } = 4.0m;

    /// <summary>
    /// Минимальная скорость изменения цены для уровня Entry (в % за период).
    /// По умолчанию: 6.0
    /// </summary>
    public decimal EntryPriceVelocity { get; set; } = 6.0m;

    /// <summary>
    /// Минимальное ускорение для уровня Entry.
    /// По умолчанию: 2.0
    /// </summary>
    public decimal EntryAcceleration { get; set; } = 2.0m;

    /// <summary>
    /// Минимальная скорость изменения объема для подтверждения (в %).
    /// По умолчанию: 50.0
    /// </summary>
    public decimal MinVolumeVelocity { get; set; } = 50.0m;

    /// <summary>
    /// Максимальная разумная скорость изменения цены (фильтр аномалий).
    /// По умолчанию: 50.0
    /// </summary>
    public decimal MaxReasonablePriceVelocity { get; set; } = 50.0m;

    /// <summary>
    /// Минимальное количество положительных периодов для подтверждения тренда.
    /// По умолчанию: 2
    /// </summary>
    public int MinimumPositivePeriods { get; set; } = 2;

    /// <summary>
    /// Бонус к confidence при подтверждении тренда.
    /// По умолчанию: 5.0
    /// </summary>
    public decimal TrendConfirmationBonus { get; set; } = 5.0m;
}

/// <summary>
/// Пороги для LiquiditySqueezeRule.
/// </summary>
public sealed class LiquiditySqueezeThresholds
{
    /// <summary>
    /// Порог истощения bid для уровня Observation (в %/мин, отрицательное значение).
    /// По умолчанию: -3.0
    /// </summary>
    public decimal ObservationBidDrain { get; set; } = -3.0m;

    /// <summary>
    /// Порог истощения bid для уровня Warning (в %/мин, отрицательное значение).
    /// По умолчанию: -5.0
    /// </summary>
    public decimal WarningBidDrain { get; set; } = -5.0m;

    /// <summary>
    /// Порог истощения bid для уровня Entry (в %/мин, отрицательное значение).
    /// По умолчанию: -8.0
    /// </summary>
    public decimal EntryBidDrain { get; set; } = -8.0m;

    /// <summary>
    /// Порог скорости изменения cost-to-move для уровня Entry (в %/мин).
    /// По умолчанию: 10.0
    /// </summary>
    public decimal EntryCostVelocity { get; set; } = 10.0m;

    /// <summary>
    /// Минимальная длительность события (в минутах).
    /// По умолчанию: 2.0
    /// </summary>
    public decimal MinimumEventDurationMinutes { get; set; } = 2.0m;

    /// <summary>
    /// Минимальная начальная глубина (в %).
    /// По умолчанию: 0.1
    /// </summary>
    public decimal MinimumInitialDepth { get; set; } = 0.1m;

    /// <summary>
    /// Бонус к confidence при двустороннем сжатии.
    /// По умолчанию: 10.0
    /// </summary>
    public decimal BidirectionalSqueezeBonus { get; set; } = 10.0m;
}

/// <summary>
/// Пороги для VolumeDivergenceRule.
/// </summary>
public sealed class VolumeDivergenceThresholds
{
    /// <summary>
    /// Минимальный Z-score для аномалии объема.
    /// По умолчанию: 2.5
    /// </summary>
    public decimal MinZScore { get; set; } = 2.5m;

    /// <summary>
    /// Максимальное изменение цены для расхождения (в %).
    /// По умолчанию: 2.0
    /// </summary>
    public decimal MaxPriceChange { get; set; } = 2.0m;

    /// <summary>
    /// Минимальный абсолютный объем.
    /// По умолчанию: 1000.0
    /// </summary>
    public decimal MinimumAbsoluteVolume { get; set; } = 1000.0m;

    /// <summary>
    /// Окно сопоставления временных меток (в минутах).
    /// По умолчанию: 2.0
    /// </summary>
    public decimal VelocityMatchingWindowMinutes { get; set; } = 2.0m;
}

/// <summary>
/// Пороги для WhaleAccumulationRule.
/// </summary>
public sealed class WhaleAccumulationThresholds
{
    /// <summary>
    /// Минимальный размер крупного ордера для уровня Observation (в % от объема).
    /// По умолчанию: 1.0
    /// </summary>
    public decimal ObservationLargeOrderSize { get; set; } = 1.0m;

    /// <summary>
    /// Минимальный размер крупного ордера для уровня Warning (в % от объема).
    /// По умолчанию: 2.0
    /// </summary>
    public decimal WarningLargeOrderSize { get; set; } = 2.0m;

    /// <summary>
    /// Минимальный размер крупного ордера для уровня Entry (в % от объема).
    /// По умолчанию: 3.0
    /// </summary>
    public decimal EntryLargeOrderSize { get; set; } = 3.0m;

    /// <summary>
    /// Минимальная асимметрия bid/ask для уровня Entry.
    /// По умолчанию: 2.5
    /// </summary>
    public decimal EntryBidAskAsymmetry { get; set; } = 2.5m;
}

