using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.ML;

/// <summary>
/// Сервис для обучения ML модели на исторических данных.
/// </summary>
public sealed class MLModelTrainingService
{
    private readonly IPumpSignalRepository _signalRepository;
    private readonly IPumpEventRepository _pumpEventRepository;
    private readonly IMarketDataRepository _marketDataRepository;
    private readonly IOrderBookDepthRepository _orderBookDepthRepository;
    private readonly ISignalPredictionService _predictionService;
    private readonly SignalRuleEngine _signalRuleEngine;
    private readonly VelocityMetricsCalculator _velocityCalculator;
    private readonly LiquidityDrainAnalyzer _liquidityDrainAnalyzer;
    private readonly ITrendAnalysisService _trendAnalysisService;
    private readonly ILogger<MLModelTrainingService> _logger;

    public MLModelTrainingService(
        IPumpSignalRepository signalRepository,
        IPumpEventRepository pumpEventRepository,
        IMarketDataRepository marketDataRepository,
        IOrderBookDepthRepository orderBookDepthRepository,
        ISignalPredictionService predictionService,
        SignalRuleEngine signalRuleEngine,
        VelocityMetricsCalculator velocityCalculator,
        LiquidityDrainAnalyzer liquidityDrainAnalyzer,
        ITrendAnalysisService trendAnalysisService,
        ILogger<MLModelTrainingService> logger)
    {
        _signalRepository = signalRepository;
        _pumpEventRepository = pumpEventRepository;
        _marketDataRepository = marketDataRepository;
        _orderBookDepthRepository = orderBookDepthRepository;
        _predictionService = predictionService;
        _signalRuleEngine = signalRuleEngine;
        _velocityCalculator = velocityCalculator;
        _liquidityDrainAnalyzer = liquidityDrainAnalyzer;
        _trendAnalysisService = trendAnalysisService;
        _logger = logger;
    }

    /// <summary>
    /// Обучает модель на исторических данных за указанный период.
    /// </summary>
    public async Task<TrainingResult> TrainOnHistoricalDataAsync(
        string symbol,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        string interval = "15",
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Начало обучения модели на исторических данных для {Symbol} с {StartTime} по {EndTime}",
            symbol,
            startTime,
            endTime);

        // Загружаем исторические сигналы
        var signals = await _signalRepository.GetAsync(
            symbol,
            startTime,
            endTime,
            null,
            cancellationToken);

        _logger.LogInformation("Найдено {Count} сигналов для обучения", signals.Count);

        if (signals.Count < 10)
        {
            _logger.LogWarning("Недостаточно сигналов для обучения. Требуется минимум 10, найдено {Count}", signals.Count);
            return new TrainingResult
            {
                Success = false,
                Message = $"Недостаточно сигналов для обучения. Найдено: {signals.Count}, требуется: 10"
            };
        }

        // Загружаем pump события для определения успешности сигналов
        var pumpEvents = await _pumpEventRepository.GetAsync(
            symbol,
            PumpEventType.Pump,
            startTime,
            endTime.AddHours(2), // Добавляем 2 часа для учета задержки
            cancellationToken);

        _logger.LogInformation("Найдено {Count} pump событий", pumpEvents.Count);

        // Создаем обучающую выборку
        var trainingData = new List<(PumpSignal Signal, SignalRuleContext Context, bool IsSuccessful)>();

        foreach (var signal in signals)
        {
            try
            {
                // Определяем, был ли сигнал успешным
                var isSuccessful = IsSignalSuccessful(signal, pumpEvents);

                // Восстанавливаем контекст для сигнала
                var context = await ReconstructContextAsync(signal, interval, cancellationToken);

                trainingData.Add((signal, context, isSuccessful));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось обработать сигнал {SignalId}, пропускаю", signal.Id);
            }
        }

        if (trainingData.Count < 10)
        {
            _logger.LogWarning("Недостаточно данных для обучения после обработки. Получено {Count}", trainingData.Count);
            return new TrainingResult
            {
                Success = false,
                Message = $"Недостаточно данных для обучения. Получено: {trainingData.Count}, требуется: 10"
            };
        }

        var successfulCount = trainingData.Count(t => t.IsSuccessful);
        var failedCount = trainingData.Count - successfulCount;

        _logger.LogInformation(
            "Подготовлено {Total} примеров для обучения: успешных={Successful}, неуспешных={Failed}",
            trainingData.Count,
            successfulCount,
            failedCount);

        // Обучаем модель
        await _predictionService.TrainModelAsync(trainingData, cancellationToken);

        return new TrainingResult
        {
            Success = true,
            Message = $"Модель успешно обучена на {trainingData.Count} примерах",
            TrainingExamplesCount = trainingData.Count,
            SuccessfulExamplesCount = successfulCount,
            FailedExamplesCount = failedCount
        };
    }

    private bool IsSignalSuccessful(PumpSignal signal, IReadOnlyList<PumpEvent> pumpEvents)
    {
        // Сигнал считается успешным, если в течение 60 минут после него произошло pump событие
        var signalTime = signal.DetectedAtUtc;
        var maxLeadTime = TimeSpan.FromMinutes(60);

        return pumpEvents.Any(e =>
        {
            var timeDiff = e.StartTimeUtc - signalTime;
            return timeDiff >= TimeSpan.Zero && timeDiff <= maxLeadTime;
        });
    }

    private async Task<SignalRuleContext> ReconstructContextAsync(
        PumpSignal signal,
        string interval,
        CancellationToken cancellationToken)
    {
        // Загружаем свечи
        var startTime = signal.StartTimeUtc.AddHours(-24);
        var endTime = signal.DetectedAtUtc;
        var candles = await _marketDataRepository.GetCandlesAsync(
            signal.Symbol,
            interval,
            startTime,
            endTime,
            cancellationToken);

        // Вычисляем velocity метрики
        var velocityMetrics = await _velocityCalculator.CalculateAsync(
            signal.Symbol,
            interval,
            startTime,
            endTime,
            cancellationToken);

        // Вычисляем события истощения ликвидности
        var liquidityDrainEvents = await _liquidityDrainAnalyzer.AnalyzeAsync(
            signal.Symbol,
            startTime,
            endTime,
            cancellationToken);

        // Загружаем аномалии объема
        var volumeAnomalies = await _marketDataRepository.GetVolumeAnomaliesAsync(
            signal.Symbol,
            interval,
            startTime,
            endTime,
            cancellationToken);

        // Загружаем snapshots стакана
        var orderBookSnapshots = await _orderBookDepthRepository.GetSnapshotsAsync(
            signal.Symbol,
            startTime,
            endTime,
            cancellationToken);

        // Вычисляем тренд
        TrendLine? trendLine = null;
        TrendDirection trendDirection = TrendDirection.Sideways;
        MultiTimeframeAnalysis? multiTimeframeAnalysis = null;

        try
        {
            if (candles.Count >= 10)
            {
                trendLine = await _trendAnalysisService.CalculateTrendLineAsync(
                    signal.Symbol,
                    interval,
                    startTime,
                    endTime,
                    cancellationToken);

                trendDirection = await _trendAnalysisService.AnalyzeTrendDirectionAsync(
                    signal.Symbol,
                    interval,
                    startTime,
                    endTime,
                    cancellationToken);

                multiTimeframeAnalysis = await _trendAnalysisService.AnalyzeMultipleTimeframesAsync(
                    signal.Symbol,
                    endTime,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось вычислить тренд для сигнала {SignalId}", signal.Id);
        }

        return new SignalRuleContext
        {
            Symbol = signal.Symbol,
            Interval = interval,
            AnalysisTimeUtc = signal.DetectedAtUtc,
            VelocityMetrics = velocityMetrics,
            LiquidityDrainEvents = liquidityDrainEvents,
            VolumeAnomalies = volumeAnomalies,
            OrderBookSnapshots = orderBookSnapshots.OrderBy(s => s.CapturedAtUtc).ToList(),
            TrendLine = trendLine,
            TrendDirection = trendDirection,
            MultiTimeframeAnalysis = multiTimeframeAnalysis
        };
    }
}

/// <summary>
/// Результат обучения модели.
/// </summary>
public sealed class TrainingResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int TrainingExamplesCount { get; set; }
    public int SuccessfulExamplesCount { get; set; }
    public int FailedExamplesCount { get; set; }
}

