namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Результат анализа сигналов за период.
/// </summary>
public sealed class SignalAnalysisResult
{
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public int TotalSignals { get; set; }
    public int SuccessfulSignals { get; set; }
    public double WinRate { get; set; }
    public double AveragePriceChange { get; set; }
    public double AverageConfidence { get; set; }
    public Dictionary<string, LevelStatistics> ByLevel { get; set; } = new();
    public Dictionary<string, RuleStatistics> ByRule { get; set; } = new();
    public Dictionary<string, SymbolStatistics> BySymbol { get; set; } = new();
    public Dictionary<string, DirectionStatistics> ByDirection { get; set; } = new();
    public List<SignalDetail> TopSuccessfulSignals { get; set; } = new();
    public List<SignalDetail> TopFailedSignals { get; set; } = new();
}

/// <summary>
/// Результат анализа токенов с низким win rate.
/// </summary>
public sealed class LowWinRateAnalysisResult
{
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public double MinWinRateThreshold { get; set; }
    public List<TokenWinRateInfo> LowWinRateTokens { get; set; } = new();
}

/// <summary>
/// Информация о win rate токена.
/// </summary>
public sealed class TokenWinRateInfo
{
    public string Symbol { get; set; } = string.Empty;
    public double WinRate { get; set; }
    public int TotalSignals { get; set; }
    public int SuccessfulSignals { get; set; }
    public double AveragePriceChange { get; set; }
}

/// <summary>
/// Статистика по уровням сигналов.
/// </summary>
public sealed class LevelStatistics
{
    public int Total { get; set; }
    public int Successful { get; set; }
    public double WinRate { get; set; }
    public double AveragePriceChange { get; set; }
    public double AverageConfidence { get; set; }
}

/// <summary>
/// Статистика по правилам.
/// </summary>
public sealed class RuleStatistics
{
    public int Total { get; set; }
    public int Successful { get; set; }
    public double WinRate { get; set; }
    public double AveragePriceChange { get; set; }
    public double AverageConfidence { get; set; }
}

/// <summary>
/// Статистика по символам.
/// </summary>
public sealed class SymbolStatistics
{
    public int Total { get; set; }
    public int Successful { get; set; }
    public double WinRate { get; set; }
    public double AveragePriceChange { get; set; }
}

/// <summary>
/// Статистика по направлениям.
/// </summary>
public sealed class DirectionStatistics
{
    public int Total { get; set; }
    public int Successful { get; set; }
    public double WinRate { get; set; }
    public double AveragePriceChange { get; set; }
}

/// <summary>
/// Детали сигнала для топ-списков.
/// </summary>
public sealed class SignalDetail
{
    public Guid SignalId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public string RuleName { get; set; } = string.Empty;
    public DateTimeOffset DetectedAt { get; set; }
    public decimal Confidence { get; set; }
    public decimal PriceChangePercent { get; set; }
    public string Direction { get; set; } = string.Empty;
}

