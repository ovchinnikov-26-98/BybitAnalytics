using System.ComponentModel.DataAnnotations;
using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Api.Contracts;

public sealed class PumpEventRequest
{
    [Required]
    [StringLength(64)]
    public string Symbol { get; set; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string InstrumentType { get; set; } = "futures";

    [Required]
    public PumpEventType EventType { get; set; }

    [Required]
    public DateTimeOffset StartTime { get; set; }

    [Required]
    public DateTimeOffset EndTime { get; set; }

    [Range(-1000, 1000)]
    public decimal? PriceChangePercent { get; set; }

    [Range(-1000, 1000)]
    public decimal? VolumeChangePercent { get; set; }

    public PumpEventSource Source { get; set; } = PumpEventSource.Manual;

    [StringLength(2000)]
    public string? Notes { get; set; }
}

