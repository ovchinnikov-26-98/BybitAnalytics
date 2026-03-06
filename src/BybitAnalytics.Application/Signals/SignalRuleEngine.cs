using BybitAnalytics.Application.Metrics;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Signals;

/// <summary>
/// Движок для оценки правил детекции pump/dump сигналов.
/// </summary>
public sealed class SignalRuleEngine
{
    private readonly IReadOnlyList<ISignalRule> _rules;
    private readonly ILogger<SignalRuleEngine> _logger;
    private readonly PerformanceMetrics? _performanceMetrics;

    public SignalRuleEngine(
        IEnumerable<ISignalRule> rules,
        ILogger<SignalRuleEngine> logger,
        PerformanceMetrics? performanceMetrics = null)
    {
        _rules = rules.ToList();
        _logger = logger;
        _performanceMetrics = performanceMetrics;
    }

    /// <summary>
    /// Оценивает все правила на основе предоставленного контекста и возвращает все сработавшие сигналы.
    /// </summary>
    /// <param name="context">Контекст с данными для анализа.</param>
    /// <param name="excludedRuleNames">Список названий правил, которые нужно исключить из оценки.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список сгенерированных сигналов.</returns>
    public async Task<IReadOnlyList<PumpSignal>> EvaluateAllRulesAsync(
        SignalRuleContext context,
        IReadOnlySet<string>? excludedRuleNames = null,
        CancellationToken cancellationToken = default)
    {
        var signals = new List<PumpSignal>();

        // Фильтруем правила, исключая указанные
        var rulesToEvaluate = excludedRuleNames != null && excludedRuleNames.Count > 0
            ? _rules.Where(r => !excludedRuleNames.Contains(r.RuleName, StringComparer.OrdinalIgnoreCase)).ToList()
            : _rules.ToList();

        if (rulesToEvaluate.Count == 0)
        {
            _logger.LogDebug("Все правила исключены для {Symbol}, сигналы не генерируются", context.Symbol);
            return signals;
        }

        if (rulesToEvaluate.Count < _rules.Count)
        {
            var excluded = _rules.Where(r => !rulesToEvaluate.Contains(r)).Select(r => r.RuleName).ToList();
            _logger.LogDebug("Исключены правила для {Symbol}: {ExcludedRules}", context.Symbol, string.Join(", ", excluded));
        }

        // Оцениваем все правила параллельно
        var tasks = rulesToEvaluate.Select(rule => EvaluateRuleAsync(rule, context, cancellationToken));
        var results = await Task.WhenAll(tasks);

        // Создаём сигналы из сработавших правил и записываем метрики
        foreach (var (rule, result) in rulesToEvaluate.Zip(results))
        {
            // Записываем метрики производительности для правила
            _performanceMetrics?.RecordRuleTrigger(
                rule.RuleName,
                result.Level ?? Core.Models.SignalLevel.Observation,
                result.IsTriggered);

            if (result.IsTriggered && result.Level.HasValue)
            {
                var signal = new PumpSignal
                {
                    Id = Guid.NewGuid(),
                    Symbol = context.Symbol,
                    Level = result.Level.Value,
                    DetectedAtUtc = context.AnalysisTimeUtc,
                    StartTimeUtc = result.StartTimeUtc,
                    EndTimeUtc = result.EndTimeUtc,
                    RuleName = rule.RuleName,
                    Reason = result.Reason,
                    Confidence = result.Confidence,
                    MetricsJson = result.Metrics != null
                        ? System.Text.Json.JsonSerializer.Serialize(result.Metrics)
                        : null,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                };

                signals.Add(signal);
            }
        }

        _logger.LogInformation(
            "Оценено {RuleCount} правил для {Symbol}, обнаружено {SignalCount} сигналов",
            rulesToEvaluate.Count,
            context.Symbol,
            signals.Count);

        return signals;
    }

    private async Task<SignalRuleResult> EvaluateRuleAsync(
        ISignalRule rule,
        SignalRuleContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            return await rule.EvaluateAsync(context, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Ошибка при оценке правила {RuleName} для {Symbol}",
                rule.RuleName,
                context.Symbol);
            return SignalRuleResult.NotTriggered();
        }
    }
}

