namespace BybitAnalytics.Application.Ingestion;

public sealed record MarketDataIngestionResult(
    int CandlesStored,
    int OrderBookSnapshotsStored,
    int VolumeAnomaliesDetected);

