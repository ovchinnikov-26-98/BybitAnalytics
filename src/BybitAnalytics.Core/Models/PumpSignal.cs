namespace BybitAnalytics.Core.Models;

/// <summary>
/// Сигнал о потенциальном pump/dump событии, сгенерированный системой правил.
/// </summary>
public class PumpSignal
{
    public Guid Id { get; set; }

    /// <summary>
    /// Символ инструмента (например, BTCUSDT).
    /// </summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// Уровень сигнала (Observation, Warning, Entry).
    /// </summary>
    public SignalLevel Level { get; set; }

    /// <summary>
    /// Время обнаружения сигнала (UTC).
    /// </summary>
    public DateTimeOffset DetectedAtUtc { get; set; }

    /// <summary>
    /// Время начала периода, к которому относится сигнал (UTC).
    /// </summary>
    public DateTimeOffset StartTimeUtc { get; set; }

    /// <summary>
    /// Время окончания периода, к которому относится сигнал (UTC).
    /// </summary>
    public DateTimeOffset? EndTimeUtc { get; set; }

    /// <summary>
    /// Название правила, которое сгенерировало сигнал (например, "LiquiditySqueeze", "VolumeDivergence").
    /// </summary>
    public string RuleName { get; set; } = string.Empty;

    /// <summary>
    /// Описание причины генерации сигнала.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// Дополнительные метрики, связанные с сигналом (JSON).
    /// </summary>
    public string? MetricsJson { get; set; }

    /// <summary>
    /// Сила сигнала (0-100, где 100 - максимальная уверенность).
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Флаг, указывающий, был ли сигнал подтверждён реальным pump/dump событием.
    /// </summary>
    public bool? IsConfirmed { get; set; }

    /// <summary>
    /// Время подтверждения сигнала (если был подтверждён).
    /// </summary>
    public DateTimeOffset? ConfirmedAtUtc { get; set; }

    /// <summary>
    /// Время создания записи (UTC).
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; set; }
}

