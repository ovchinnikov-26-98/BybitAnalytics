namespace BybitAnalytics.Core.Models;

public class PumpEvent
{
    public Guid Id { get; set; }

    public string Symbol { get; set; } = string.Empty;

    public string InstrumentType { get; set; } = "futures";

    public PumpEventType EventType { get; set; }

    public DateTimeOffset StartTimeUtc { get; set; }

    public DateTimeOffset EndTimeUtc { get; set; }

    public decimal? PriceChangePercent { get; set; }

    public decimal? VolumeChangePercent { get; set; }

    public PumpEventSource Source { get; set; } = PumpEventSource.Manual;

    public string Notes { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

