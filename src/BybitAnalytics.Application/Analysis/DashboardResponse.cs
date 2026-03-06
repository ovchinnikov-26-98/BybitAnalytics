namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Ответ дашборда, содержащий все данные для визуализации и анализа.
/// </summary>
/// <param name="Symbol">Символ инструмента (например, BTCUSDT).</param>
/// <param name="Interval">Интервал свечей (например, "60" для 1 часа).</param>
/// <param name="Candles">Список свечей (OHLCV данные).</param>
/// <param name="VolumeAnomalies">Обнаруженные аномалии объёма.</param>
/// <param name="OrderBookSnapshots">Базовые snapshot'ы стакана.</param>
/// <param name="VelocityMetrics">Velocity метрики (скорость и ускорение изменения цены и объёма).</param>
/// <param name="LiquidityDrainEvents">События истощения ликвидности в стакане.</param>
/// <param name="PumpSignals">Сигналы о потенциальных pump/dump событиях, сгенерированные системой правил.</param>
/// <param name="Statistics">Агрегированная статистика по всем метрикам.</param>
public sealed record DashboardResponse(
    string Symbol,
    string Interval,
    IReadOnlyList<CandlePoint> Candles,
    IReadOnlyList<VolumeAnomalyPoint> VolumeAnomalies,
    IReadOnlyList<OrderBookPoint> OrderBookSnapshots,
    IReadOnlyList<VelocityMetricsPoint> VelocityMetrics,
    IReadOnlyList<LiquidityDrainEventPoint> LiquidityDrainEvents,
    IReadOnlyList<PumpSignalPoint> PumpSignals,
    DashboardStatistics Statistics);

/// <summary>
/// Точка данных свечи (OHLCV).
/// </summary>
/// <param name="OpenTime">Время открытия свечи (московское время).</param>
/// <param name="CloseTime">Время закрытия свечи (московское время).</param>
/// <param name="Open">Цена открытия.</param>
/// <param name="High">Максимальная цена за период.</param>
/// <param name="Low">Минимальная цена за период.</param>
/// <param name="Close">Цена закрытия.</param>
/// <param name="Volume">Объём торговли за период.</param>
public sealed record CandlePoint(
    DateTimeOffset OpenTime,
    DateTimeOffset CloseTime,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume);

/// <summary>
/// Обнаруженная аномалия объёма.
/// Аномалия определяется на основе Z-score анализа объёма относительно скользящего среднего.
/// </summary>
/// <param name="OpenTime">Время открытия свечи, в которой обнаружена аномалия (московское время).</param>
/// <param name="Volume">Объём торговли в этой свече.</param>
/// <param name="ZScore">Z-score значения объёма. Значения выше 2-3 обычно считаются аномальными.</param>
/// <param name="RollingAverage">Скользящее среднее объёма за период окна (по умолчанию 15 свечей).</param>
/// <param name="RollingStandardDeviation">Стандартное отклонение объёма за период окна.</param>
/// <param name="TriggerReason">Причина детекции аномалии (например, "Volume spike: Z-Score = 3.5").</param>
public sealed record VolumeAnomalyPoint(
    DateTimeOffset OpenTime,
    decimal Volume,
    decimal ZScore,
    decimal RollingAverage,
    decimal RollingStandardDeviation,
    string TriggerReason);

/// <summary>
/// Snapshot стакана заказов.
/// Содержит базовую информацию о стакане: лучшие bid/ask цены, спред и дисбаланс.
/// </summary>
/// <param name="CapturedAt">Время захвата snapshot'а (московское время).</param>
/// <param name="BestBidPrice">Лучшая цена покупки (bid).</param>
/// <param name="BestAskPrice">Лучшая цена продажи (ask).</param>
/// <param name="BidAskSpread">Спред между лучшей bid и ask ценой.</param>
/// <param name="BidVolumeUsd">Объём bid в USD.</param>
/// <param name="AskVolumeUsd">Объём ask в USD.</param>
/// <param name="Imbalance">Дисбаланс стакана (BidVolume/AskVolume). Значения > 1 = больше покупок, &lt; 1 = больше продаж.</param>
public sealed record OrderBookPoint(
    DateTimeOffset CapturedAt,
    decimal BestBidPrice,
    decimal BestAskPrice,
    decimal BidAskSpread,
    decimal BidVolumeUsd,
    decimal AskVolumeUsd,
    decimal Imbalance);

/// <summary>
/// Velocity метрики для одной свечи.
/// Показывают скорость и ускорение изменения цены и объёма.
/// </summary>
/// <param name="OpenTime">Время открытия свечи (московское время).</param>
/// <param name="PriceVelocity">Скорость изменения цены в процентах за период свечи. Положительное значение = рост, отрицательное = падение.</param>
/// <param name="PriceAcceleration">Ускорение изменения цены. Показывает, ускоряется или замедляется рост/падение цены. Положительное = ускорение роста, отрицательное = замедление/ускорение падения.</param>
/// <param name="VolumeVelocity">Скорость изменения объёма в процентах относительно предыдущей свечи. Положительное значение = рост объёма, отрицательное = уменьшение.</param>
/// <param name="VolumeAcceleration">Ускорение изменения объёма. Показывает, ускоряется или замедляется рост/падение объёма.</param>
public sealed record VelocityMetricsPoint(
    DateTimeOffset OpenTime,
    decimal PriceVelocity,
    decimal PriceAcceleration,
    decimal VolumeVelocity,
    decimal VolumeAcceleration);

/// <summary>
/// Событие истощения ликвидности в стакане.
/// Обнаруживается, когда depth или cost-to-move изменяются значимо быстро.
/// </summary>
/// <param name="StartTime">Время начала события (московское время).</param>
/// <param name="EndTime">Время окончания события (московское время).</param>
/// <param name="BidDrainSpeedPercentPerMinute">Скорость истощения ликвидности bid (в процентах за минуту). Отрицательное значение = уменьшение depth.</param>
/// <param name="AskDrainSpeedPercentPerMinute">Скорость истощения ликвидности ask (в процентах за минуту). Отрицательное значение = уменьшение depth.</param>
/// <param name="CostToMoveBidVelocityPercentPerMinute">Скорость изменения cost-to-move для bid (в процентах за минуту). Положительное значение = увеличение стоимости (ухудшение ликвидности).</param>
/// <param name="CostToMoveAskVelocityPercentPerMinute">Скорость изменения cost-to-move для ask (в процентах за минуту). Положительное значение = увеличение стоимости (ухудшение ликвидности).</param>
/// <param name="IsSignificant">Флаг, указывающий, является ли событие значимым (превышает пороговые значения).</param>
/// <param name="TriggerReason">Причина детекции события (описание, какие пороги были превышены).</param>
public sealed record LiquidityDrainEventPoint(
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    decimal BidDrainSpeedPercentPerMinute,
    decimal AskDrainSpeedPercentPerMinute,
    decimal CostToMoveBidVelocityPercentPerMinute,
    decimal CostToMoveAskVelocityPercentPerMinute,
    bool IsSignificant,
    string TriggerReason);

/// <summary>
/// Агрегированная статистика по всем метрикам за выбранный период.
/// </summary>
/// <param name="AverageVolume">Средний объём торговли.</param>
/// <param name="VolumeStdDev">Стандартное отклонение объёма.</param>
/// <param name="AverageSpread">Средний спред между bid и ask.</param>
/// <param name="AverageImbalance">Средний дисбаланс стакана (BidVolume/AskVolume).</param>
/// <param name="AverageReturn">Средняя доходность (процентное изменение цены за период).</param>
/// <param name="AveragePriceVelocity">Средняя скорость изменения цены (в процентах).</param>
/// <param name="AveragePriceAcceleration">Среднее ускорение изменения цены.</param>
/// <param name="AverageVolumeVelocity">Средняя скорость изменения объёма (в процентах).</param>
/// <param name="AverageVolumeAcceleration">Среднее ускорение изменения объёма.</param>
public sealed record DashboardStatistics(
    decimal AverageVolume,
    decimal VolumeStdDev,
    decimal AverageSpread,
    decimal AverageImbalance,
    decimal AverageReturn,
    decimal AveragePriceVelocity,
    decimal AveragePriceAcceleration,
    decimal AverageVolumeVelocity,
    decimal AverageVolumeAcceleration);

/// <summary>
/// Сигнал о потенциальном pump/dump событии.
/// Генерируется системой правил на основе анализа метрик.
/// </summary>
/// <param name="Id">Уникальный идентификатор сигнала.</param>
/// <param name="DetectedAt">Время обнаружения сигнала (московское время).</param>
/// <param name="StartTime">Время начала периода, к которому относится сигнал (московское время).</param>
/// <param name="EndTime">Время окончания периода, к которому относится сигнал (московское время, опционально).</param>
/// <param name="Level">Уровень сигнала (Observation, Warning, Entry).</param>
/// <param name="RuleName">Название правила, которое сгенерировало сигнал.</param>
/// <param name="Reason">Описание причины генерации сигнала.</param>
/// <param name="Confidence">Сила сигнала (0-100, где 100 - максимальная уверенность).</param>
/// <param name="IsConfirmed">Флаг, указывающий, был ли сигнал подтверждён реальным pump/dump событием.</param>
public sealed record PumpSignalPoint(
    Guid Id,
    DateTimeOffset DetectedAt,
    DateTimeOffset StartTime,
    DateTimeOffset? EndTime,
    Core.Models.SignalLevel Level,
    string RuleName,
    string Reason,
    decimal Confidence,
    bool? IsConfirmed);

