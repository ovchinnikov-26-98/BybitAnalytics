namespace BybitAnalytics.Core.Models;

public class OrderBookDepthSnapshot
{
    public Guid Id { get; set; }

    public string Symbol { get; set; } = string.Empty;

    public DateTimeOffset CapturedAtUtc { get; set; }

    public decimal BestBidPrice { get; set; }

    public decimal BestAskPrice { get; set; }

    public decimal SpreadAbsolute { get; set; }

    public decimal SpreadPercent { get; set; }

    public decimal TotalBidVolume { get; set; }

    public decimal TotalAskVolume { get; set; }

    public decimal BidAskRatio { get; set; }

    public decimal BidDepth01Percent { get; set; }

    public decimal AskDepth01Percent { get; set; }

    public decimal BidDepth05Percent { get; set; }

    public decimal AskDepth05Percent { get; set; }

    public decimal BidDepth1Percent { get; set; }

    public decimal AskDepth1Percent { get; set; }

    public decimal CostToMoveBid1Percent { get; set; }

    public decimal CostToMoveAsk1Percent { get; set; }

    public string BidsJson { get; set; } = string.Empty;

    public string AsksJson { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }
}

