using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Core.Models;

/// <summary>
/// Анализ тренда на нескольких таймфреймах.
/// </summary>
public sealed record MultiTimeframeAnalysis
{
    public TrendDirection ShortTerm { get; init; }    // 15m-1h
    public TrendDirection MediumTerm { get; init; }   // 4h-1d
    public TrendDirection LongTerm { get; init; }     // 1d-1w

    public TrendDirection Overall => (TrendDirection)Math.Clamp(
        (int)ShortTerm + (int)MediumTerm + (int)LongTerm, -2, 2);

    public bool IsAligned => ShortTerm == MediumTerm && MediumTerm == LongTerm;
    public bool HasReversal => (ShortTerm > 0 && LongTerm < 0) || (ShortTerm < 0 && LongTerm > 0);
}

