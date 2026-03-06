namespace BybitAnalytics.Core.Models;

public sealed class Candle
{
    public Guid Id { get; set; }

    public string Symbol { get; set; } = string.Empty;

    public string Interval { get; set; } = string.Empty;

    public DateTimeOffset OpenTime { get; set; }

    public DateTimeOffset CloseTime { get; set; }

    public decimal Open { get; set; }

    public decimal High { get; set; }

    public decimal Low { get; set; }

    public decimal Close { get; set; }

    public decimal Volume { get; set; }

    public decimal Turnover { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public ICollection<VolumeAnomaly> VolumeAnomalies { get; set; } = new List<VolumeAnomaly>();
}

