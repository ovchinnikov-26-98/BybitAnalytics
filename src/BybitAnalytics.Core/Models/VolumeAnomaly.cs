namespace BybitAnalytics.Core.Models;

public sealed class VolumeAnomaly
{
    public Guid Id { get; set; }

    public Guid CandleId { get; set; }

    public string Symbol { get; set; } = string.Empty;

    public string Interval { get; set; } = string.Empty;

    public DateTimeOffset OpenTime { get; set; }

    public decimal Volume { get; set; }

    public decimal ZScore { get; set; }

    public decimal RollingAverage { get; set; }

    public decimal RollingStandardDeviation { get; set; }

    public string TriggerReason { get; set; } = string.Empty;

    public DateTimeOffset DetectedAtUtc { get; set; }

    public Candle? Candle { get; set; }
}

