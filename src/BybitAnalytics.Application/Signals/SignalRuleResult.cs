using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Signals;

/// <summary>
/// Результат оценки правила сигнала.
/// </summary>
public sealed class SignalRuleResult
{
    /// <summary>
    /// Указывает, сработало ли правило (true - сигнал обнаружен).
    /// </summary>
    public bool IsTriggered { get; init; }

    /// <summary>
    /// Уровень сигнала (если IsTriggered = true).
    /// </summary>
    public SignalLevel? Level { get; init; }

    /// <summary>
    /// Описание причины срабатывания правила.
    /// </summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    /// Сила сигнала (0-100, где 100 - максимальная уверенность).
    /// </summary>
    public decimal Confidence { get; init; }

    /// <summary>
    /// Время начала периода, к которому относится сигнал (UTC).
    /// </summary>
    public DateTimeOffset StartTimeUtc { get; init; }

    /// <summary>
    /// Время окончания периода, к которому относится сигнал (UTC, опционально).
    /// </summary>
    public DateTimeOffset? EndTimeUtc { get; init; }

    /// <summary>
    /// Дополнительные метрики, связанные с сигналом (опционально).
    /// </summary>
    public Dictionary<string, object>? Metrics { get; init; }

    /// <summary>
    /// Создаёт результат без срабатывания правила.
    /// </summary>
    public static SignalRuleResult NotTriggered() => new()
    {
        IsTriggered = false
    };

    /// <summary>
    /// Создаёт результат со срабатыванием правила.
    /// </summary>
    public static SignalRuleResult Triggered(
        SignalLevel level,
        string reason,
        decimal confidence,
        DateTimeOffset startTimeUtc,
        DateTimeOffset? endTimeUtc = null,
        Dictionary<string, object>? metrics = null) => new()
    {
        IsTriggered = true,
        Level = level,
        Reason = reason,
        Confidence = confidence,
        StartTimeUtc = startTimeUtc,
        EndTimeUtc = endTimeUtc,
        Metrics = metrics
    };
}

