namespace BybitAnalytics.Application.Signals;

/// <summary>
/// Интерфейс для правил детекции pump/dump сигналов.
/// </summary>
public interface ISignalRule
{
    /// <summary>
    /// Название правила (например, "LiquiditySqueeze", "VolumeDivergence").
    /// </summary>
    string RuleName { get; }

    /// <summary>
    /// Оценивает правило на основе предоставленного контекста.
    /// </summary>
    /// <param name="context">Контекст с данными для анализа.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Результат оценки правила.</returns>
    Task<SignalRuleResult> EvaluateAsync(SignalRuleContext context, CancellationToken cancellationToken = default);
}

