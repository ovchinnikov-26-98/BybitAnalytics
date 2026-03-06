using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

/// <summary>
/// Сервис для анализа тренда.
/// </summary>
public interface ITrendAnalysisService
{
    Task<TrendLine> CalculateTrendLineAsync(string symbol, string interval, DateTimeOffset startTime, DateTimeOffset endTime, CancellationToken cancellationToken);
    Task<TrendDirection> AnalyzeTrendDirectionAsync(string symbol, string interval, DateTimeOffset startTime, DateTimeOffset endTime, CancellationToken cancellationToken);
    Task<MultiTimeframeAnalysis> AnalyzeMultipleTimeframesAsync(string symbol, DateTimeOffset endTime, CancellationToken cancellationToken);
}

