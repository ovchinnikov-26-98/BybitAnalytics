namespace BybitAnalytics.Core.Models;

/// <summary>
/// Сигнал разворота тренда.
/// </summary>
public sealed record TrendBreakdownSignal
{
    public TrendBreakdownStrength Strength { get; init; }
    public TrendDirection PreviousTrend { get; init; }
    public TrendDirection NewTrend { get; init; }
    public DateTimeOffset BreakdownTime { get; init; }
    public decimal BreakdownPrice { get; init; }
    public string BreakdownLevel { get; init; } = string.Empty;
    public IReadOnlyList<string> ConfirmingIndicators { get; init; } = [];
    public decimal Confidence { get; init; }

    public static TrendBreakdownSignal None => new() { Strength = TrendBreakdownStrength.None };
    public bool IsBreakdown => Strength >= TrendBreakdownStrength.Weak;
}

