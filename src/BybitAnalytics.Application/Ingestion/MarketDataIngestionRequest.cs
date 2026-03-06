namespace BybitAnalytics.Application.Ingestion;

public sealed record MarketDataIngestionRequest(
    string Symbol,
    string Interval,
    DateTimeOffset StartTime,
    DateTimeOffset? EndTime,
    bool IncludeOrderBookSnapshot = true);

