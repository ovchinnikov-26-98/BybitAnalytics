namespace BybitAnalytics.Infrastructure.Configuration;

/// <summary>
/// Настройки фонового сервиса, который регулярно подкачивает свечи и запускает анализ.
/// </summary>
public sealed class MarketDataIngestionOptions
{
    public const string SectionName = "MarketDataIngestion";

    /// <summary>
    /// Включает/выключает сервис.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Частота запуска сервиса в секундах.
    /// </summary>
    public int IntervalSeconds { get; init; } = 300;

    /// <summary>
    /// Свечной интервал, передающийся в MarketDataIngestionService.
    /// </summary>
    public string Interval { get; init; } = "15";

    /// <summary>
    /// Сколько минут назад начинать сбор данных (по умолчанию 4 часа).
    /// </summary>
    public int LookbackMinutes { get; init; } = 240;

    /// <summary>
    /// Нужно ли параллельно сохранять снимок стакана.
    /// </summary>
    public bool IncludeOrderBookSnapshot { get; init; } = false;

    /// <summary>
    /// Максимальное число токенов, обрабатываемых одновременно.
    /// </summary>
    public int MaxParallelSymbols { get; init; } = 5;

    /// <summary>
    /// Ручной список токенов. Пустой список означает использование автоподбора.
    /// </summary>
    public IReadOnlyList<string> Symbols { get; init; } = Array.Empty<string>();
}


