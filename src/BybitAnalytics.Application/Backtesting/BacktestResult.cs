namespace BybitAnalytics.Application.Backtesting;

/// <summary>
/// Результат backtesting для одного правила или всех правил.
/// </summary>
/// <param name="RuleName">Название правила (или "AllRules" для всех правил вместе).</param>
/// <param name="Symbol">Символ инструмента.</param>
/// <param name="Interval">Интервал свечей.</param>
/// <param name="StartTimeUtc">Начальное время периода backtesting.</param>
/// <param name="EndTimeUtc">Конечное время периода backtesting.</param>
/// <param name="Metrics">Метрики эффективности правила.</param>
/// <param name="SignalDetails">Детализация по каждому сигналу (опционально, для детального анализа).</param>
public sealed record BacktestResult(
    string RuleName,
    string Symbol,
    string Interval,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    BacktestMetrics Metrics,
    IReadOnlyList<BacktestSignalDetail>? SignalDetails = null);

/// <summary>
/// Детализация по одному сигналу для анализа эффективности.
/// </summary>
/// <param name="SignalId">ID сигнала.</param>
/// <param name="DetectedAtUtc">Время обнаружения сигнала.</param>
/// <param name="Level">Уровень сигнала.</param>
/// <param name="Confidence">Уверенность сигнала (0-100).</param>
/// <param name="WasCorrect">Было ли предсказание правильным (true positive или false positive).</param>
/// <param name="ActualPumpEventId">ID реального pump события, если сигнал был правильным.</param>
/// <param name="LeadTimeMinutes">Время опережения в минутах (если было событие).</param>
/// <param name="PriceChangePercent">Изменение цены после сигнала (в процентах).</param>
public sealed record BacktestSignalDetail(
    Guid SignalId,
    DateTimeOffset DetectedAtUtc,
    Core.Models.SignalLevel Level,
    decimal Confidence,
    bool WasCorrect,
    Guid? ActualPumpEventId,
    decimal? LeadTimeMinutes,
    decimal PriceChangePercent);

