namespace BybitAnalytics.Infrastructure.Configuration;

public sealed class OrderBookIngestionOptions
{
    public const string SectionName = "OrderBookIngestion";

    public bool Enabled { get; init; } = false;

    public int IntervalSeconds { get; init; } = 3;

    public IReadOnlyList<string> Symbols { get; init; } = Array.Empty<string>();
}

