using BybitAnalytics.Application.ML.Models;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.ML;

/// <summary>
/// Сервис для предсказания успешности сигналов с использованием ML.NET.
/// </summary>
public interface ISignalPredictionService
{
    /// <summary>
    /// Предсказывает вероятность успешности сигнала на основе контекста.
    /// </summary>
    Task<SignalPredictionOutput> PredictAsync(
        PumpSignal signal,
        SignalRuleContext context,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Обучает модель на исторических данных.
    /// </summary>
    Task TrainModelAsync(
        IEnumerable<(PumpSignal Signal, SignalRuleContext Context, bool IsSuccessful)> trainingData,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Загружает предобученную модель из файла.
    /// </summary>
    Task LoadModelAsync(string modelPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Сохраняет модель в файл.
    /// </summary>
    Task SaveModelAsync(string modelPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Проверяет, загружена ли модель.
    /// </summary>
    bool IsModelLoaded { get; }
}

