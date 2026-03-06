namespace BybitAnalytics.Infrastructure.Configuration;

/// <summary>
/// Настройки фильтрации токенов по качеству для исключения проблемных токенов из торговли.
/// </summary>
public sealed class TokenQualityFilterOptions
{
    public const string SectionName = "TokenQualityFilter";

    /// <summary>
    /// Включить фильтрацию токенов по качеству.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Минимальный средний объем торговли (USDT/день) для включения токена.
    /// По умолчанию: 50,000 USDT/день.
    /// </summary>
    public double MinAverageVolume { get; set; } = 50000.0;

    /// <summary>
    /// Минимальный средний объем торговли (USDT/день) для ликвидности.
    /// Токены с объемом ниже этого порога считаются низколиквидными и исключаются из торговли.
    /// По умолчанию: 100,000 USDT/день.
    /// </summary>
    public double MinLiquidityVolume { get; set; } = 100000.0;

    /// <summary>
    /// Максимальная волатильность цены (%) для включения токена.
    /// По умолчанию: 5.0%.
    /// </summary>
    public double MaxPriceVolatility { get; set; } = 5.0;

    /// <summary>
    /// Минимальная стабильность объема (%) для включения токена.
    /// По умолчанию: 20.0%.
    /// </summary>
    public double MinVolumeStability { get; set; } = 20.0;

    /// <summary>
    /// Максимальный процент свечей с резкими движениями (spikes) для включения токена.
    /// По умолчанию: 10.0% (если > 10% свечей имеют резкие движения, токен исключается).
    /// </summary>
    public double MaxPriceSpikesPercent { get; set; } = 10.0;

    /// <summary>
    /// Максимальная волатильность объема (стандартное отклонение / средний объем) для включения токена.
    /// По умолчанию: 2.0 (если волатильность объема > 2x среднего, токен исключается).
    /// </summary>
    public double MaxVolumeVolatilityRatio { get; set; } = 2.0;

    /// <summary>
    /// Минимальный Quality Score (0-100) для включения токена.
    /// По умолчанию: 40.0.
    /// </summary>
    public double MinQualityScore { get; set; } = 40.0;

    /// <summary>
    /// Ручной список токенов для исключения из торговли (черный список).
    /// </summary>
    public List<string> ExcludedSymbols { get; set; } = new();

    /// <summary>
    /// Отключать правила на основе объема (VolumeDivergenceRule) для токенов с нестабильным объемом.
    /// По умолчанию: true.
    /// </summary>
    public bool DisableVolumeRulesForUnstableTokens { get; set; } = true;

    /// <summary>
    /// Период для анализа качества токена (в днях).
    /// По умолчанию: 7 дней.
    /// </summary>
    public int AnalysisPeriodDays { get; set; } = 7;

    /// <summary>
    /// Кэшировать результаты анализа качества токенов (в часах).
    /// По умолчанию: 24 часа.
    /// </summary>
    public int CacheHours { get; set; } = 24;
}

