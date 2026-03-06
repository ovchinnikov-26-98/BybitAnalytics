namespace BybitAnalytics.Application.Backtesting;

/// <summary>
/// Запрос на запуск backtesting для оценки эффективности правил сигналов.
/// </summary>
/// <param name="Symbol">Символ инструмента для тестирования.</param>
/// <param name="Interval">Интервал свечей (например, "60" для 1 часа).</param>
/// <param name="StartTimeUtc">Начальное время периода для backtesting (UTC).</param>
/// <param name="EndTimeUtc">Конечное время периода для backtesting (UTC).</param>
/// <param name="RuleNames">Список правил для тестирования (если пусто, тестируются все правила).</param>
/// <param name="MinSignalLevel">Минимальный уровень сигнала для учета (1=Observation, 2=Warning, 3=Entry).</param>
public sealed record BacktestRequest(
    string Symbol,
    string Interval,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<string>? RuleNames = null,
    Core.Models.SignalLevel MinSignalLevel = Core.Models.SignalLevel.Warning);

