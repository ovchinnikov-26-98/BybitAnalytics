namespace BybitAnalytics.Application.Configuration;

public sealed class TokenSelectionOptions
{
    public const string SectionName = "TokenSelection";

    public bool Enabled { get; init; } = false;

    /// <summary>
    /// Category для Bybit API (linear/perp/spot).
    /// </summary>
    public string Category { get; init; } = "linear";

    /// <summary>
    /// Сколько топ растущих токенов брать в выборку (сортировка по price24hPcnt по убыванию).
    /// </summary>
    public int TopCount { get; init; } = 10;

    /// <summary>
    /// Минимальный рост в процентах за 24 часа для включения токена в выборку.
    /// По умолчанию 0 (включает все растущие токены).
    /// </summary>
    public decimal MinPriceChangePercent { get; init; } = 0m;

    /// <summary>
    /// Префиксы/тикеры, которые нужно исключить (например, USDC, мемы).
    /// </summary>
    public IReadOnlyList<string> IgnoreSymbols { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Работаем только с фьючами, содержащими этот суффикс (например, USDT).
    /// </summary>
    public string SymbolSuffixFilter { get; init; } = "USDT";
}

