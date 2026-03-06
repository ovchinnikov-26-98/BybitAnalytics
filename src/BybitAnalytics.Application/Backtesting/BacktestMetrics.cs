using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Backtesting;

/// <summary>
/// Метрики оценки эффективности правил сигналов после backtesting.
/// </summary>
public sealed class BacktestMetrics
{
    public string Symbol { get; init; } = string.Empty;
    public string RuleName { get; init; } = string.Empty;

    public int TotalSignals { get; init; }
    public int TruePositives { get; init; }
    public int FalsePositives { get; init; }
    public int FalseNegatives { get; init; }
    public int TrueNegatives { get; init; }

    public decimal TotalProfitPercent { get; init; }
    public decimal TotalLossPercent { get; init; }

    public int Trades { get; init; }
    public int Wins { get; init; }
    public int Losses { get; init; }

    public decimal PrecisionPercent { get; init; }
    public decimal RecallPercent { get; init; }
    public decimal F1ScorePercent { get; init; }
    public decimal? AverageLeadTimeMinutes { get; init; }
    public decimal ProfitFactor { get; init; }
    public decimal TotalReturnPercent { get; init; }

    public AdvancedMetrics? Advanced { get; init; }
}

/// <summary>
/// Продвинутые метрики для оценки торговой стратегии.
/// </summary>
public sealed record AdvancedMetrics(
    decimal WinRate,
    decimal AverageProfitPerTrade,
    decimal AverageLossPerTrade,
    decimal ProfitLossRatio,
    decimal MaxDrawdown,
    decimal? SharpeRatio,
    decimal Expectancy);
