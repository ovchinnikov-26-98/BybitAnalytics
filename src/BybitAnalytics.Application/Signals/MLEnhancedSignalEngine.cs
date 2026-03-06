using BybitAnalytics.Application.ML;
using BybitAnalytics.Application.ML.Models;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Signals;

/// <summary>
/// Обертка над SignalRuleEngine с интеграцией ML для фильтрации и ранжирования сигналов.
/// </summary>
public sealed class MLEnhancedSignalEngine
{
    private readonly SignalRuleEngine _signalRuleEngine;
    private readonly ISignalPredictionService _predictionService;
    private readonly ILogger<MLEnhancedSignalEngine> _logger;
    private readonly float _minMLConfidenceThreshold;

    public MLEnhancedSignalEngine(
        SignalRuleEngine signalRuleEngine,
        ISignalPredictionService predictionService,
        ILogger<MLEnhancedSignalEngine> logger,
        float minMLConfidenceThreshold = 0.6f)
    {
        _signalRuleEngine = signalRuleEngine;
        _predictionService = predictionService;
        _logger = logger;
        _minMLConfidenceThreshold = minMLConfidenceThreshold;
    }

    /// <summary>
    /// Оценивает все правила и фильтрует сигналы с помощью ML модели.
    /// </summary>
    public async Task<IReadOnlyList<MLEnhancedSignal>> EvaluateWithMLAsync(
        SignalRuleContext context,
        IReadOnlySet<string>? excludedRuleNames = null,
        bool useMLFiltering = true,
        CancellationToken cancellationToken = default)
    {
        // Получаем сигналы от обычного движка
        var signals = await _signalRuleEngine.EvaluateAllRulesAsync(
            context,
            excludedRuleNames,
            cancellationToken);

        if (!signals.Any())
        {
            return Array.Empty<MLEnhancedSignal>();
        }

        // Если ML модель не загружена или фильтрация отключена, возвращаем сигналы без ML
        if (!_predictionService.IsModelLoaded || !useMLFiltering)
        {
            _logger.LogDebug("ML модель не используется. Возвращаю {Count} сигналов без фильтрации", signals.Count);
            return signals.Select(s => new MLEnhancedSignal
            {
                Signal = s,
                MLPrediction = null,
                MLConfidence = 0.5f,
                IsMLApproved = true // Разрешаем все сигналы, если ML не используется
            }).ToList();
        }

        // Получаем ML предсказания для каждого сигнала
        var enhancedSignals = new List<MLEnhancedSignal>();

        foreach (var signal in signals)
        {
            try
            {
                var prediction = await _predictionService.PredictAsync(signal, context, cancellationToken);
                var isApproved = prediction.IsSuccessful && prediction.Probability >= _minMLConfidenceThreshold;

                enhancedSignals.Add(new MLEnhancedSignal
                {
                    Signal = signal,
                    MLPrediction = prediction,
                    MLConfidence = prediction.Probability,
                    IsMLApproved = isApproved
                });

                _logger.LogDebug(
                    "ML предсказание для сигнала {SignalId} ({RuleName}): Успешность={IsSuccessful}, Вероятность={Probability:P2}, Одобрен={IsApproved}",
                    signal.Id,
                    signal.RuleName,
                    prediction.IsSuccessful,
                    prediction.Probability,
                    isApproved);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ошибка при получении ML предсказания для сигнала {SignalId}, разрешаю сигнал", signal.Id);
                // В случае ошибки разрешаем сигнал
                enhancedSignals.Add(new MLEnhancedSignal
                {
                    Signal = signal,
                    MLPrediction = null,
                    MLConfidence = 0.5f,
                    IsMLApproved = true
                });
            }
        }

        var approvedCount = enhancedSignals.Count(s => s.IsMLApproved);
        var rejectedCount = enhancedSignals.Count - approvedCount;

        _logger.LogInformation(
            "ML фильтрация завершена: всего сигналов={Total}, одобрено={Approved}, отклонено={Rejected}",
            enhancedSignals.Count,
            approvedCount,
            rejectedCount);

        return enhancedSignals;
    }

    /// <summary>
    /// Получает только одобренные ML сигналы.
    /// </summary>
    public async Task<IReadOnlyList<PumpSignal>> GetApprovedSignalsAsync(
        SignalRuleContext context,
        IReadOnlySet<string>? excludedRuleNames = null,
        bool useMLFiltering = true,
        CancellationToken cancellationToken = default)
    {
        var enhancedSignals = await EvaluateWithMLAsync(context, excludedRuleNames, useMLFiltering, cancellationToken);
        return enhancedSignals
            .Where(s => s.IsMLApproved)
            .Select(s => s.Signal)
            .ToList();
    }
}

/// <summary>
/// Сигнал с ML предсказанием.
/// </summary>
public sealed class MLEnhancedSignal
{
    public PumpSignal Signal { get; set; } = null!;
    public SignalPredictionOutput? MLPrediction { get; set; }
    public float MLConfidence { get; set; }
    public bool IsMLApproved { get; set; }
}

