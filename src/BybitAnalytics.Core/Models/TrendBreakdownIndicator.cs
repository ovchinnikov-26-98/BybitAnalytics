namespace BybitAnalytics.Core.Models;

/// <summary>
/// Индикатор разворота тренда.
/// </summary>
public sealed record TrendBreakdownIndicator
{
    public string Name { get; init; } = string.Empty;
    public bool IsBroken { get; init; }
    public decimal Strength { get; init; } // 0-100
    public string Description { get; init; } = string.Empty;
    public decimal TriggerPrice { get; init; }
}

