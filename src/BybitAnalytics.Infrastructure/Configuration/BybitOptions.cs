namespace BybitAnalytics.Infrastructure.Configuration;

public sealed class BybitOptions
{
    public const string SectionName = "Bybit";

    public string BaseUrl { get; init; } = "https://api.bybit.com";

    public string Category { get; init; } = "linear";

    public string DefaultInterval { get; init; } = "60";

    public int MaxKlineLimit { get; init; } = 200;

    public int OrderBookDepth { get; init; } = 50;

    public TimeSpan OrderBookStaleness { get; init; } = TimeSpan.FromMinutes(2);
}

