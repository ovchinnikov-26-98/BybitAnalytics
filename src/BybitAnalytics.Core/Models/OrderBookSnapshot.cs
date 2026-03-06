namespace BybitAnalytics.Core.Models;

public sealed class OrderBookSnapshot
{
    public Guid Id { get; set; }

    public string Symbol { get; set; } = string.Empty;

    public DateTimeOffset CapturedAt { get; set; }

    public decimal BestBidPrice { get; set; }

    public decimal BestBidQuantity { get; set; }

    public decimal BestAskPrice { get; set; }

    public decimal BestAskQuantity { get; set; }

    public decimal BidAskSpread { get; set; }

    public decimal BidVolumeUsd { get; set; }

    public decimal AskVolumeUsd { get; set; }

    public decimal Imbalance { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

