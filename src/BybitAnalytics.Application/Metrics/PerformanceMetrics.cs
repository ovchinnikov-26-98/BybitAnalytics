namespace BybitAnalytics.Application.Metrics;

/// <summary>
/// Метрики производительности для мониторинга работы системы.
/// </summary>
public sealed class PerformanceMetrics
{
    private readonly object _lock = new();
    private readonly Dictionary<string, RuleMetrics> _ruleMetrics = new();
    private readonly List<SymbolProcessingTime> _symbolProcessingTimes = new();
    private DateTimeOffset _lastResetTime = DateTimeOffset.UtcNow;

    /// <summary>
    /// Регистрирует время обработки символа.
    /// </summary>
    public void RecordSymbolProcessing(string symbol, TimeSpan processingTime, int signalsGenerated)
    {
        lock (_lock)
        {
            _symbolProcessingTimes.Add(new SymbolProcessingTime(symbol, processingTime, signalsGenerated));
            
            // Храним только последние 1000 записей
            if (_symbolProcessingTimes.Count > 1000)
            {
                _symbolProcessingTimes.RemoveAt(0);
            }
        }
    }

    /// <summary>
    /// Регистрирует срабатывание правила.
    /// </summary>
    public void RecordRuleTrigger(string ruleName, Core.Models.SignalLevel level, bool isTriggered)
    {
        lock (_lock)
        {
            if (!_ruleMetrics.TryGetValue(ruleName, out var metrics))
            {
                metrics = new RuleMetrics(ruleName);
                _ruleMetrics[ruleName] = metrics;
            }

            metrics.TotalEvaluations++;
            if (isTriggered)
            {
                metrics.TotalTriggers++;
                metrics.TriggersByLevel[level] = metrics.TriggersByLevel.GetValueOrDefault(level, 0) + 1;
            }
        }
    }

    /// <summary>
    /// Получает статистику по правилам.
    /// </summary>
    public IReadOnlyDictionary<string, RuleMetrics> GetRuleMetrics()
    {
        lock (_lock)
        {
            return new Dictionary<string, RuleMetrics>(_ruleMetrics);
        }
    }

    /// <summary>
    /// Получает статистику по обработке символов.
    /// </summary>
    public SymbolProcessingStatistics GetSymbolProcessingStatistics()
    {
        lock (_lock)
        {
            if (_symbolProcessingTimes.Count == 0)
            {
                return new SymbolProcessingStatistics(0, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, 0, 0);
            }

            var totalTime = _symbolProcessingTimes.Sum(s => s.ProcessingTime.TotalMilliseconds);
            var avgTime = TimeSpan.FromMilliseconds(totalTime / _symbolProcessingTimes.Count);
            var minTime = _symbolProcessingTimes.Min(s => s.ProcessingTime);
            var maxTime = _symbolProcessingTimes.Max(s => s.ProcessingTime);
            var totalSignals = _symbolProcessingTimes.Sum(s => s.SignalsGenerated);
            var symbolsWithSignals = _symbolProcessingTimes.Count(s => s.SignalsGenerated > 0);

            return new SymbolProcessingStatistics(
                _symbolProcessingTimes.Count,
                avgTime,
                minTime,
                maxTime,
                totalSignals,
                symbolsWithSignals);
        }
    }

    /// <summary>
    /// Сбрасывает метрики.
    /// </summary>
    public void Reset()
    {
        lock (_lock)
        {
            _ruleMetrics.Clear();
            _symbolProcessingTimes.Clear();
            _lastResetTime = DateTimeOffset.UtcNow;
        }
    }

    /// <summary>
    /// Время последнего сброса метрик.
    /// </summary>
    public DateTimeOffset LastResetTime
    {
        get
        {
            lock (_lock)
            {
                return _lastResetTime;
            }
        }
    }
}

/// <summary>
/// Метрики для конкретного правила.
/// </summary>
public sealed class RuleMetrics
{
    public string RuleName { get; }
    public int TotalEvaluations { get; set; }
    public int TotalTriggers { get; set; }
    public Dictionary<Core.Models.SignalLevel, int> TriggersByLevel { get; } = new();

    public RuleMetrics(string ruleName)
    {
        RuleName = ruleName;
    }

    /// <summary>
    /// Процент срабатываний (trigger rate).
    /// </summary>
    public double TriggerRate => TotalEvaluations > 0 ? (double)TotalTriggers / TotalEvaluations * 100 : 0;
}

/// <summary>
/// Время обработки символа.
/// </summary>
internal sealed record SymbolProcessingTime(string Symbol, TimeSpan ProcessingTime, int SignalsGenerated);

/// <summary>
/// Статистика обработки символов.
/// </summary>
public sealed record SymbolProcessingStatistics(
    int TotalProcessed,
    TimeSpan AverageTime,
    TimeSpan MinTime,
    TimeSpan MaxTime,
    int TotalSignalsGenerated,
    int SymbolsWithSignals);

