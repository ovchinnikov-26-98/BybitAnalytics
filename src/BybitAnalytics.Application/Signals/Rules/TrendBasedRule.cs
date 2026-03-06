using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Signals.Rules;

/// <summary>
/// Правило генерации сигналов на основе анализа тренда.
/// </summary>
public sealed class TrendBasedRule : ISignalRule
{
    public string RuleName => "TrendMomentum";

    public async Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        
        if (context.TrendLine == null || context.MultiTimeframeAnalysis == null)
            return SignalRuleResult.NotTriggered();

        var trend = context.TrendLine;
        var multi = context.MultiTimeframeAnalysis;

        // Сигнал только при сильном тренде
        if (trend.Strength < TrendStrength.Moderate)
            return SignalRuleResult.NotTriggered();

        // Сигнал только при совпадении трендов на разных таймфреймах
        if (!multi.IsAligned)
            return SignalRuleResult.NotTriggered();

        var confidence = CalculateConfidence(trend, multi);

        if (confidence < 60)
            return SignalRuleResult.NotTriggered();

        var direction = trend.IsUpTrend ? "LONG" : "SHORT";

        return SignalRuleResult.Triggered(
            level: trend.Strength >= TrendStrength.Strong ? SignalLevel.Entry : SignalLevel.Warning,
            reason: $"Сильный {direction} тренд. Сила: {trend.Strength}, Угол: {trend.AngleDegrees:F1}°, R²: {trend.RSquared:F3}",
            confidence: (decimal)confidence,
            startTimeUtc: context.AnalysisTimeUtc.AddHours(-1),
            endTimeUtc: context.AnalysisTimeUtc,
            metrics: new Dictionary<string, object>
            {
                ["TrendStrength"] = trend.Strength.ToString(),
                ["TrendAngle"] = trend.AngleDegrees,
                ["RSquared"] = trend.RSquared,
                ["Direction"] = direction
            });
    }

    private double CalculateConfidence(TrendLine trend, MultiTimeframeAnalysis multi)
    {
        var baseConfidence = trend.Strength switch
        {
            TrendStrength.VeryStrong => 85,
            TrendStrength.Strong => 75,
            TrendStrength.Moderate => 65,
            _ => 50
        };

        // Увеличиваем уверенность при совпадении трендов
        if (multi.IsAligned)
            baseConfidence += 10;

        return Math.Min(baseConfidence, 95);
    }
}

