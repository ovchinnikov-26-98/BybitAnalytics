using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.ML.Models;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers.FastTree;

namespace BybitAnalytics.Application.ML;

/// <summary>
/// Сервис для предсказания успешности сигналов с использованием ML.NET.
/// </summary>
public sealed class SignalPredictionService : ISignalPredictionService
{
    private readonly IMarketDataRepository _repository;
    private readonly ITrendAnalysisService _trendAnalysisService;
    private readonly ILogger<SignalPredictionService> _logger;
    private MLContext? _mlContext;
    private ITransformer? _model;
    private PredictionEngine<SignalPredictionInput, SignalPredictionOutput>? _predictionEngine;

    public bool IsModelLoaded => _model != null && _predictionEngine != null;

    public SignalPredictionService(
        IMarketDataRepository repository,
        ITrendAnalysisService trendAnalysisService,
        ILogger<SignalPredictionService> logger)
    {
        _repository = repository;
        _trendAnalysisService = trendAnalysisService;
        _logger = logger;
        _mlContext = new MLContext(seed: 0);
    }

    public async Task<SignalPredictionOutput> PredictAsync(
        PumpSignal signal,
        SignalRuleContext context,
        CancellationToken cancellationToken = default)
    {
        if (!IsModelLoaded)
        {
            _logger.LogWarning("Модель не загружена. Возвращаю предсказание по умолчанию.");
            return new SignalPredictionOutput
            {
                IsSuccessful = false,
                Probability = 0.5f,
                Score = 0.5f
            };
        }

        try
        {
            var input = await ExtractFeaturesAsync(signal, context, cancellationToken);
            var prediction = _predictionEngine!.Predict(input);

            _logger.LogDebug(
                "Предсказание для сигнала {SignalId}: Успешность={IsSuccessful}, Вероятность={Probability:P2}",
                signal.Id,
                prediction.IsSuccessful,
                prediction.Probability);

            return prediction;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при предсказании для сигнала {SignalId}", signal.Id);
            return new SignalPredictionOutput
            {
                IsSuccessful = false,
                Probability = 0.5f,
                Score = 0.5f
            };
        }
    }

    public async Task TrainModelAsync(
        IEnumerable<(PumpSignal Signal, SignalRuleContext Context, bool IsSuccessful)> trainingData,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Начало обучения ML модели на {Count} примерах", trainingData.Count());

        var trainingInputs = new List<SignalPredictionInput>();

        foreach (var (signal, context, isSuccessful) in trainingData)
        {
            try
            {
                var input = await ExtractFeaturesAsync(signal, context, cancellationToken);
                input.Label = isSuccessful ? 1f : 0f;
                trainingInputs.Add(input);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось извлечь признаки для сигнала {SignalId}, пропускаю", signal.Id);
            }
        }

        if (trainingInputs.Count < 10)
        {
            _logger.LogWarning("Недостаточно данных для обучения модели. Требуется минимум 10 примеров, получено {Count}", trainingInputs.Count);
            return;
        }

        var dataView = _mlContext!.Data.LoadFromEnumerable(trainingInputs);

        // Разделяем на обучающую и тестовую выборки (80/20)
        var trainTestSplit = _mlContext.Data.TrainTestSplit(dataView, testFraction: 0.2);

        // Определяем pipeline
        var pipeline = _mlContext.Transforms.Concatenate(
                "Features",
                nameof(SignalPredictionInput.TrendSlope),
                nameof(SignalPredictionInput.TrendRSquared),
                nameof(SignalPredictionInput.TrendAngleDegrees),
                nameof(SignalPredictionInput.TrendStrength),
                nameof(SignalPredictionInput.TrendDirection),
                nameof(SignalPredictionInput.ShortTermTrend),
                nameof(SignalPredictionInput.MediumTermTrend),
                nameof(SignalPredictionInput.LongTermTrend),
                nameof(SignalPredictionInput.Confidence),
                nameof(SignalPredictionInput.SignalLevel),
                nameof(SignalPredictionInput.PriceChangePercent),
                nameof(SignalPredictionInput.VolumeChangePercent),
                nameof(SignalPredictionInput.AverageVolume),
                nameof(SignalPredictionInput.VolumeVolatility),
                nameof(SignalPredictionInput.PriceVolatility),
                nameof(SignalPredictionInput.VelocityBuy),
                nameof(SignalPredictionInput.VelocitySell),
                nameof(SignalPredictionInput.VelocityNet),
                nameof(SignalPredictionInput.LiquidityDrainCount),
                nameof(SignalPredictionInput.VolumeAnomalyCount),
                nameof(SignalPredictionInput.SMA20),
                nameof(SignalPredictionInput.SMA50),
                nameof(SignalPredictionInput.RSI),
                nameof(SignalPredictionInput.PricePosition))
            .Append(_mlContext.BinaryClassification.Trainers.FastTree(
                labelColumnName: nameof(SignalPredictionInput.Label),
                numberOfLeaves: 20,
                numberOfTrees: 100,
                minimumExampleCountPerLeaf: 10));

        // Обучаем модель
        _logger.LogInformation("Обучение модели...");
        _model = pipeline.Fit(trainTestSplit.TrainSet);

        // Оцениваем модель
        var predictions = _model.Transform(trainTestSplit.TestSet);
        var metrics = _mlContext.BinaryClassification.Evaluate(predictions, labelColumnName: nameof(SignalPredictionInput.Label));

        _logger.LogInformation(
            "Обучение завершено. Метрики: Accuracy={Accuracy:P2}, AUC={Auc:P2}, F1={F1Score:P2}",
            metrics.Accuracy,
            metrics.AreaUnderRocCurve,
            metrics.F1Score);

        // Создаем prediction engine
        _predictionEngine = _mlContext.Model.CreatePredictionEngine<SignalPredictionInput, SignalPredictionOutput>(_model);

        _logger.LogInformation("Модель успешно обучена и готова к использованию");
    }

    public Task LoadModelAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(modelPath))
        {
            _logger.LogWarning("Файл модели {ModelPath} не найден", modelPath);
            return Task.CompletedTask;
        }

        try
        {
            _mlContext ??= new MLContext(seed: 0);
            _model = _mlContext.Model.Load(modelPath, out var modelInputSchema);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<SignalPredictionInput, SignalPredictionOutput>(_model);

            _logger.LogInformation("Модель успешно загружена из {ModelPath}", modelPath);
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке модели из {ModelPath}", modelPath);
            throw;
        }
    }

    public Task SaveModelAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        if (_model == null)
        {
            _logger.LogWarning("Модель не обучена, нечего сохранять");
            return Task.CompletedTask;
        }

        try
        {
            var directory = Path.GetDirectoryName(modelPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _mlContext!.Model.Save(_model, null, modelPath);
            _logger.LogInformation("Модель успешно сохранена в {ModelPath}", modelPath);
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при сохранении модели в {ModelPath}", modelPath);
            throw;
        }
    }

    private async Task<SignalPredictionInput> ExtractFeaturesAsync(
        PumpSignal signal,
        SignalRuleContext context,
        CancellationToken cancellationToken)
    {
        var input = new SignalPredictionInput();

        // Признаки тренда
        if (context.TrendLine != null)
        {
            input.TrendSlope = (float)context.TrendLine.Slope;
            input.TrendRSquared = (float)context.TrendLine.RSquared;
            input.TrendAngleDegrees = (float)context.TrendLine.AngleDegrees;
            input.TrendStrength = (float)context.TrendLine.Strength;
        }

        input.TrendDirection = (float)context.TrendDirection;

        // Мультитаймфрейм анализ
        if (context.MultiTimeframeAnalysis != null)
        {
            input.ShortTermTrend = (float)context.MultiTimeframeAnalysis.ShortTerm;
            input.MediumTermTrend = (float)context.MultiTimeframeAnalysis.MediumTerm;
            input.LongTermTrend = (float)context.MultiTimeframeAnalysis.LongTerm;
        }

        // Признаки сигнала
        input.Confidence = (float)signal.Confidence;
        input.SignalLevel = (float)signal.Level;

        // Загружаем свечи для расчета технических индикаторов
        var candles = await _repository.GetCandlesAsync(
            signal.Symbol,
            context.Interval,
            signal.StartTimeUtc.AddHours(-24),
            signal.DetectedAtUtc,
            cancellationToken);

        if (candles.Count > 0)
        {
            var recentCandles = candles.OrderBy(c => c.OpenTime).ToList();
            var latestCandle = recentCandles.Last();

            // Изменение цены и объема
            if (recentCandles.Count > 1)
            {
                var previousCandle = recentCandles[recentCandles.Count - 2];
                input.PriceChangePercent = previousCandle.Close != 0
                    ? (float)((latestCandle.Close - previousCandle.Close) / previousCandle.Close * 100)
                    : 0f;
                input.VolumeChangePercent = previousCandle.Volume != 0
                    ? (float)((latestCandle.Volume - previousCandle.Volume) / previousCandle.Volume * 100)
                    : 0f;
            }

            // Средние объемы
            input.AverageVolume = (float)recentCandles.Average(c => (double)c.Volume);

            // Волатильность объема
            if (recentCandles.Count > 1)
            {
                var volumes = recentCandles.Select(c => (double)c.Volume).ToList();
                var avgVolume = volumes.Average();
                var variance = volumes.Sum(v => Math.Pow(v - avgVolume, 2)) / volumes.Count;
                input.VolumeVolatility = (float)Math.Sqrt(variance);
            }

            // Волатильность цены
            if (recentCandles.Count > 1)
            {
                var priceChanges = recentCandles
                    .Skip(1)
                    .Select((c, i) => Math.Abs((double)((c.Close - recentCandles[i].Close) / recentCandles[i].Close * 100)))
                    .ToList();
                input.PriceVolatility = (float)priceChanges.Average();
            }

            // SMA
            input.SMA20 = (float)CalculateSMA(recentCandles, 20);
            input.SMA50 = (float)CalculateSMA(recentCandles, 50);

            // RSI
            input.RSI = (float)CalculateRSI(recentCandles, 14);

            // Позиция цены в диапазоне
            if (recentCandles.Count >= 20)
            {
                var last20 = recentCandles.TakeLast(20).ToList();
                var minPrice = last20.Min(c => c.Low);
                var maxPrice = last20.Max(c => c.High);
                var range = maxPrice - minPrice;
                input.PricePosition = range != 0
                    ? (float)((latestCandle.Close - minPrice) / range)
                    : 0.5f;
            }
        }

        // Velocity метрики
        if (context.VelocityMetrics.Count > 0)
        {
            var latestVelocity = context.VelocityMetrics.Last();
            // Используем PriceVelocity как основной индикатор
            input.VelocityBuy = latestVelocity.PriceVelocity > 0 ? (float)latestVelocity.PriceVelocity : 0f;
            input.VelocitySell = latestVelocity.PriceVelocity < 0 ? (float)Math.Abs(latestVelocity.PriceVelocity) : 0f;
            input.VelocityNet = (float)latestVelocity.PriceVelocity;
        }

        // События ликвидности и аномалии
        input.LiquidityDrainCount = context.LiquidityDrainEvents.Count;
        input.VolumeAnomalyCount = context.VolumeAnomalies.Count;

        return input;
    }

    private static decimal CalculateSMA(IReadOnlyList<Candle> candles, int period)
    {
        if (candles.Count < period)
            return candles.Last().Close;

        return candles.TakeLast(period).Average(c => c.Close);
    }

    private static double CalculateRSI(IReadOnlyList<Candle> candles, int period)
    {
        if (candles.Count < period + 1)
            return 50.0; // Нейтральное значение

        var changes = new List<decimal>();
        for (int i = 1; i < candles.Count; i++)
        {
            changes.Add(candles[i].Close - candles[i - 1].Close);
        }

        var recentChanges = changes.TakeLast(period).ToList();
        var gains = recentChanges.Where(c => c > 0).Sum(c => (double)c);
        var losses = Math.Abs(recentChanges.Where(c => c < 0).Sum(c => (double)c));

        if (losses == 0)
            return 100.0;

        var rs = gains / losses;
        return 100.0 - (100.0 / (1.0 + rs));
    }
}

