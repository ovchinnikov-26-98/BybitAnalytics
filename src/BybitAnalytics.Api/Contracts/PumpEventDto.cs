using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Api.Contracts;

public sealed record PumpEventDto(
    Guid Id,
    string Symbol,
    string InstrumentType,
    PumpEventType EventType,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    decimal? PriceChangePercent,
    decimal? VolumeChangePercent,
    PumpEventSource Source,
    string Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

