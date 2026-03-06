namespace BybitAnalytics.Core.Models;

/// <summary>
/// Уровень поддержки/сопротивления.
/// </summary>
public sealed record SupportLevel
{
    public decimal Price { get; init; }
    public decimal Strength { get; init; } // 0-1
    public int TouchCount { get; init; }
    public DateTimeOffset LastTouchTime { get; init; }
}

