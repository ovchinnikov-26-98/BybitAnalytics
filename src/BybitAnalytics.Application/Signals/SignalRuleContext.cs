using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Signals;

/// <summary>
/// Контекст для оценки правил сигналов, содержащий все необходимые данные для анализа.
/// </summary>
public sealed class SignalRuleContext
{
    /// <summary>
    /// Символ инструмента.
    /// </summary>
    public string Symbol { get; init; } = string.Empty;

    /// <summary>
    /// Интервал свечей.
    /// </summary>
    public string Interval { get; init; } = string.Empty;

    /// <summary>
    /// Время анализа (UTC).
    /// </summary>
    public DateTimeOffset AnalysisTimeUtc { get; init; }

    /// <summary>
    /// Последние velocity метрики (отсортированы по времени, последняя - самая свежая).
    /// </summary>
    public IReadOnlyList<VelocityMetrics> VelocityMetrics { get; init; } = Array.Empty<VelocityMetrics>();

    /// <summary>
    /// Последние события истощения ликвидности.
    /// </summary>
    public IReadOnlyList<LiquidityDrainEvent> LiquidityDrainEvents { get; init; } = Array.Empty<LiquidityDrainEvent>();

    /// <summary>
    /// Последние аномалии объёма.
    /// </summary>
    public IReadOnlyList<VolumeAnomaly> VolumeAnomalies { get; init; } = Array.Empty<VolumeAnomaly>();

    /// <summary>
    /// Последние snapshots стакана (отсортированы по времени, последний - самый свежий).
    /// </summary>
    public IReadOnlyList<OrderBookDepthSnapshot> OrderBookSnapshots { get; init; } = Array.Empty<OrderBookDepthSnapshot>();

    /// <summary>
    /// Отчет о качестве токена (опционально, используется для применения адаптивных порогов).
    /// </summary>
    public TokenQualityReport? TokenQuality { get; init; }

    /// <summary>
    /// Линия тренда, рассчитанная методом линейной регрессии.
    /// </summary>
    public TrendLine? TrendLine { get; set; }

    /// <summary>
    /// Направление тренда.
    /// </summary>
    public TrendDirection TrendDirection { get; set; }

    /// <summary>
    /// Анализ тренда на нескольких таймфреймах.
    /// </summary>
    public MultiTimeframeAnalysis? MultiTimeframeAnalysis { get; set; }
}

