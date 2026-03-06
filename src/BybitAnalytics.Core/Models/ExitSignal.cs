namespace BybitAnalytics.Core.Models;

/// <summary>
/// Сигнал выхода из позиции.
/// </summary>
public sealed record ExitSignal
{
    public string Symbol { get; init; } = string.Empty;
    public string PositionType { get; init; } = string.Empty; // "LONG" or "SHORT"
    public ExitReason Reason { get; init; }
    public decimal ExitPrice { get; init; }
    public decimal SuggestedStop { get; init; }
    public decimal SuggestedTarget { get; init; }
    public DateTimeOffset SignalTime { get; init; }
    public string Description { get; init; } = string.Empty;
    public TrendBreakdownSignal? BreakdownSignal { get; init; }
    public decimal Confidence { get; init; }

    public bool ShouldExit => Confidence >= 60;
}

