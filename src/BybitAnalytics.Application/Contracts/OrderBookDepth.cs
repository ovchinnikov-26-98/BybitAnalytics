namespace BybitAnalytics.Application.Contracts;

public sealed record OrderBookDepth(
    string Symbol,
    DateTimeOffset Timestamp,
    IReadOnlyList<OrderBookLevel> Bids,
    IReadOnlyList<OrderBookLevel> Asks)
{
    public decimal BestBidPrice => Bids.FirstOrDefault()?.Price ?? 0m;
    public decimal BestBidQuantity => Bids.FirstOrDefault()?.Quantity ?? 0m;
    public decimal BestAskPrice => Asks.FirstOrDefault()?.Price ?? 0m;
    public decimal BestAskQuantity => Asks.FirstOrDefault()?.Quantity ?? 0m;
}

public sealed record OrderBookLevel(decimal Price, decimal Quantity);

