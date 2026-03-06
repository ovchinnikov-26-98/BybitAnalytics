using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

/// <summary>
/// Сервис для определения разворота тренда и генерации сигналов выхода.
/// </summary>
public interface ITrendBreakdownService
{
    Task<TrendBreakdownSignal> AnalyzeTrendBreakdownAsync(string symbol, string interval, CancellationToken cancellationToken);
    Task<ExitSignal> GenerateExitSignalAsync(string symbol, string positionType, CancellationToken cancellationToken);
    Task<bool> IsTrendStillValidAsync(string symbol, string interval, TrendDirection originalDirection, CancellationToken cancellationToken);
}

