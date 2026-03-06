using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.Metrics;
using BybitAnalytics.Application.Notifications;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Core.Models;
using BybitAnalytics.Infrastructure.Configuration;
using BybitAnalytics.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.HostedServices;

/// <summary>
/// Фоновый сервис для автоматической генерации сигналов для отслеживаемых токенов.
/// </summary>
public sealed class SignalGenerationHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SignalGenerationOptions _options;
    private readonly ILogger<SignalGenerationHostedService> _logger;

    public SignalGenerationHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<SignalGenerationOptions> options,
        ILogger<SignalGenerationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Автоматическая генерация сигналов отключена.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.IntervalSeconds));

        // Небольшая задержка при запуске, чтобы дать время другим сервисам инициализироваться
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var symbols = await ResolveSymbolsAsync(stoppingToken);
                if (symbols.Count == 0)
                {
                    _logger.LogWarning("Генерация сигналов включена, но не найдено токенов для анализа.");
                }
                else
                {
                    _logger.LogInformation("Начинаем генерацию сигналов для {Count} токенов.", symbols.Count);
                    await GenerateSignalsForSymbolsAsync(symbols, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка во время автоматической генерации сигналов.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    private async Task<IReadOnlyList<string>> ResolveSymbolsAsync(CancellationToken cancellationToken)
    {
        var manualSymbols = _options.Symbols?
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .ToList() ?? [];

        using var scope = _scopeFactory.CreateScope();
        var tokenSelectionService = scope.ServiceProvider.GetRequiredService<ITokenSelectionService>();
        var autoSymbols = await tokenSelectionService.GetTopSymbolsAsync(cancellationToken);

        // Также получаем все токены, по которым есть данные в БД за последний период
        // Это гарантирует, что сигналы будут генерироваться для всех токенов с данными,
        // а не только для тех, кто попал в топ-45 на момент проверки
        var repository = scope.ServiceProvider.GetRequiredService<IMarketDataRepository>();
        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddHours(-Math.Abs(_options.LookbackHours));
        var symbolsWithData = await repository.GetSymbolsWithDataAsync(_options.Interval, startTime, endTime, cancellationToken);

        // Фильтруем только USDT пары (как в TokenSelection)
        var filteredSymbolsWithData = symbolsWithData
            .Where(s => s.EndsWith("USDT", StringComparison.OrdinalIgnoreCase))
            .Where(s => !string.Equals(s, "USDCUSDT", StringComparison.OrdinalIgnoreCase))
            .ToList();

        _logger.LogDebug(
            "Найдено {Count} токенов с данными в БД за последние {Hours} часов для интервала {Interval}",
            filteredSymbolsWithData.Count,
            _options.LookbackHours,
            _options.Interval);

        var allSymbols = manualSymbols
            .Concat(autoSymbols)
            .Concat(filteredSymbolsWithData)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _logger.LogInformation(
            "Всего токенов для анализа: {TotalCount} (ручных: {ManualCount}, топ-100: {TopCount}, с данными в БД: {DataCount})",
            allSymbols.Count,
            manualSymbols.Count,
            autoSymbols.Count,
            filteredSymbolsWithData.Count);

        // Фильтруем токены по качеству
        var qualityFilterService = scope.ServiceProvider.GetService<Infrastructure.Services.TokenQualityFilterService>();
        if (qualityFilterService != null)
        {
            var filteredResult = await qualityFilterService.FilterTokensAsync(allSymbols, cancellationToken);
            
            if (filteredResult.ExcludedSymbols.Count > 0)
            {
                _logger.LogInformation(
                    "Фильтрация по качеству: исключено {ExcludedCount} токенов, допущено {AllowedCount}",
                    filteredResult.ExcludedSymbols.Count,
                    filteredResult.AllowedSymbols.Count);
                
                foreach (var excluded in filteredResult.ExcludedSymbols.Take(10)) // Логируем первые 10
                {
                    var reason = filteredResult.ExcludedReasons.GetValueOrDefault(excluded, "Неизвестная причина");
                    _logger.LogDebug("Исключен токен {Symbol}: {Reason}", excluded, reason);
                }
            }

            return filteredResult.AllowedSymbols;
        }

        return allSymbols;
    }

    private async Task GenerateSignalsForSymbolsAsync(IReadOnlyList<string> symbols, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IMarketDataRepository>();
        var orderBookDepthRepository = scope.ServiceProvider.GetRequiredService<IOrderBookDepthRepository>();
        var velocityCalculator = scope.ServiceProvider.GetRequiredService<VelocityMetricsCalculator>();
        var liquidityDrainAnalyzer = scope.ServiceProvider.GetRequiredService<LiquidityDrainAnalyzer>();
        var signalRuleEngine = scope.ServiceProvider.GetRequiredService<SignalRuleEngine>();
        var mlEngine = scope.ServiceProvider.GetService<Application.Signals.MLEnhancedSignalEngine>();
        var mlOptions = scope.ServiceProvider.GetService<IOptions<MLOptions>>()?.Value ?? new MLOptions();
        var signalRepository = scope.ServiceProvider.GetRequiredService<IPumpSignalRepository>();
        var telegramNotifier = scope.ServiceProvider.GetService<ITelegramNotifier>();
        var performanceMetrics = scope.ServiceProvider.GetService<PerformanceMetrics>();

        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddHours(-Math.Abs(_options.LookbackHours));

        var totalSignalsGenerated = 0;
        var symbolsWithSignals = 0;
        var symbolsProcessed = 0;
        var totalProcessingTime = TimeSpan.Zero;
        var startTimeProcessing = DateTimeOffset.UtcNow;

        _logger.LogInformation("🔄 Начинаем обработку {Count} токенов", symbols.Count);

        // Очищаем старые записи из кэша TelegramNotifier перед новой генерацией
        if (telegramNotifier is Telegram.TelegramNotifier customNotifier)
        {
            customNotifier.CleanupOldEntries();
        }

        // Параллельная обработка токенов для улучшения производительности
        var semaphore = new SemaphoreSlim(initialCount: 10, maxCount: 10); // Максимум 10 параллельных обработок
        var tasks = new List<Task<SymbolProcessingResult>>();

        foreach (var symbol in symbols)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var task = ProcessSymbolAsync(
                symbol,
                symbols.Count,
                semaphore,
                _options.Interval,
                startTime,
                endTime,
                repository,
                orderBookDepthRepository,
                velocityCalculator,
                liquidityDrainAnalyzer,
                signalRuleEngine,
                mlEngine,
                mlOptions,
                signalRepository,
                telegramNotifier,
                scope.ServiceProvider,
                cancellationToken);
            
            tasks.Add(task);
        }

        // Ждем завершения всех задач
        var results = await Task.WhenAll(tasks);
        
        // Собираем статистику
        foreach (var result in results)
        {
            symbolsProcessed++;
            if (result.SignalsGenerated > 0)
            {
                symbolsWithSignals++;
                totalSignalsGenerated += result.SignalsGenerated;
            }
            totalProcessingTime = totalProcessingTime.Add(result.ProcessingTime);
        }

        var totalTime = DateTimeOffset.UtcNow - startTimeProcessing;
        var avgTimePerSymbol = symbolsProcessed > 0 ? totalTime.TotalMilliseconds / symbolsProcessed : 0;

        // Логируем метрики производительности
        if (performanceMetrics != null)
        {
            var symbolStats = performanceMetrics.GetSymbolProcessingStatistics();
            var ruleMetrics = performanceMetrics.GetRuleMetrics();
            
            _logger.LogInformation(
                "📊 Метрики производительности: " +
                "обработано {ProcessedCount} токенов, " +
                "среднее время: {AvgTime:F1}мс (мин: {MinTime:F1}мс, макс: {MaxTime:F1}мс), " +
                "сигналов: {SignalCount} для {SymbolsWithSignalsCount} токенов",
                symbolStats.TotalProcessed,
                symbolStats.AverageTime.TotalMilliseconds,
                symbolStats.MinTime.TotalMilliseconds,
                symbolStats.MaxTime.TotalMilliseconds,
                symbolStats.TotalSignalsGenerated,
                symbolStats.SymbolsWithSignals);

            // Логируем статистику по правилам
            if (ruleMetrics.Count > 0)
            {
                var rulesSummary = string.Join(", ", ruleMetrics.Values.Select(r => 
                    $"{r.RuleName}: {r.TotalTriggers}/{r.TotalEvaluations} ({r.TriggerRate:F1}%)"));
                _logger.LogInformation("📈 Статистика правил: {RulesSummary}", rulesSummary);
            }
        }

        if (totalSignalsGenerated > 0)
        {
            _logger.LogInformation(
                "✅ Завершена генерация сигналов: обработано {ProcessedCount} токенов, сигналы найдены для {SymbolsWithSignalsCount} токенов, всего сгенерировано {SignalCount} сигналов. " +
                "Время обработки: {TotalTime:F1}с (среднее: {AvgTime:F1}мс/токен, параллельно: {ParallelCount})",
                symbolsProcessed,
                symbolsWithSignals,
                totalSignalsGenerated,
                totalTime.TotalSeconds,
                avgTimePerSymbol,
                10);
        }
        else
        {
            _logger.LogDebug(
                "Для {ProcessedCount} токенов сигналы не обнаружены. Время обработки: {TotalTime:F1}с (среднее: {AvgTime:F1}мс/токен)",
                symbolsProcessed,
                totalTime.TotalSeconds,
                avgTimePerSymbol);
        }
    }

    /// <summary>
    /// Результат обработки символа.
    /// </summary>
    private sealed record SymbolProcessingResult(int SignalsGenerated, TimeSpan ProcessingTime);

    /// <summary>
    /// Обрабатывает один символ параллельно с ограничением через семафор.
    /// </summary>
    private async Task<SymbolProcessingResult> ProcessSymbolAsync(
        string symbol,
        int totalSymbols,
        SemaphoreSlim semaphore,
        string interval,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IMarketDataRepository repository,
        IOrderBookDepthRepository orderBookDepthRepository,
        VelocityMetricsCalculator velocityCalculator,
        LiquidityDrainAnalyzer liquidityDrainAnalyzer,
        SignalRuleEngine signalRuleEngine,
        Application.Signals.MLEnhancedSignalEngine? mlEngine,
        MLOptions mlOptions,
        IPumpSignalRepository signalRepository,
        ITelegramNotifier? telegramNotifier,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            var signalsGenerated = await GenerateSignalsForSymbolAsync(
                symbol,
                interval,
                startTime,
                endTime,
                repository,
                orderBookDepthRepository,
                velocityCalculator,
                liquidityDrainAnalyzer,
                signalRuleEngine,
                mlEngine,
                mlOptions,
                signalRepository,
                telegramNotifier,
                serviceProvider,
                cancellationToken);

            stopwatch.Stop();
            
            if (signalsGenerated > 0)
            {
                _logger.LogDebug(
                    "✅ {Symbol}: {Count} сигналов за {Time:F0}мс",
                    symbol,
                    signalsGenerated,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogTrace(
                    "{Symbol}: сигналы не найдены за {Time:F0}мс",
                    symbol,
                    stopwatch.ElapsedMilliseconds);
            }

            var result = new SymbolProcessingResult(signalsGenerated, stopwatch.Elapsed);
            
            // Записываем метрики производительности
            var metrics = serviceProvider.GetService<PerformanceMetrics>();
            metrics?.RecordSymbolProcessing(symbol, stopwatch.Elapsed, signalsGenerated);
            
            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(
                ex,
                "❌ Ошибка при обработке {Symbol} (время: {Time:F0}мс)",
                symbol,
                stopwatch.ElapsedMilliseconds);
            return new SymbolProcessingResult(0, stopwatch.Elapsed);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private async Task<int> GenerateSignalsForSymbolAsync(
        string symbol,
        string interval,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IMarketDataRepository repository,
        IOrderBookDepthRepository orderBookDepthRepository,
        VelocityMetricsCalculator velocityCalculator,
        LiquidityDrainAnalyzer liquidityDrainAnalyzer,
        SignalRuleEngine signalRuleEngine,
        Application.Signals.MLEnhancedSignalEngine? mlEngine,
        MLOptions mlOptions,
        IPumpSignalRepository signalRepository,
        ITelegramNotifier? telegramNotifier,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        // Загружаем данные для анализа
        var candlesTask = repository.GetCandlesAsync(symbol, interval, startTime, endTime, cancellationToken);
        var anomaliesTask = repository.GetVolumeAnomaliesAsync(symbol, interval, startTime, endTime, cancellationToken);

        await Task.WhenAll(candlesTask, anomaliesTask);

        var candles = candlesTask.Result;
        var anomalies = anomaliesTask.Result;

        // Если нет свечей, пропускаем токен
        if (candles.Count == 0)
        {
            _logger.LogDebug("Нет свечей для токена {Symbol} за период {StartTime} - {EndTime}.", symbol, startTime, endTime);
            return 0;
        }

        // ФИЛЬТР: Проверяем, не генерировали ли мы недавно сигналы для этого токена
        try
        {
            var recentSignals = await signalRepository.GetRecentSignalsAsync(
                symbol,
                TimeSpan.FromHours(1), // За последний час
                cancellationToken);

            if (recentSignals.Count > 0)
            {
                _logger.LogDebug(
                    "Пропускаем {Symbol} - недавно уже генерировали {Count} сигналов (последний: {LastSignalTime})",
                    symbol,
                    recentSignals.Count,
                    recentSignals.First().DetectedAtUtc);
                return 0;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при проверке недавних сигналов для {Symbol}, продолжаем обработку", symbol);
        }

        // Вычисляем velocity метрики
        var velocityMetrics = await velocityCalculator.CalculateAsync(
            symbol,
            interval,
            startTime,
            endTime,
            cancellationToken);

        // Сохраняем velocity метрики в базу данных
        if (velocityMetrics.Count > 0)
        {
            try
            {
                await repository.UpsertVelocityMetricsAsync(velocityMetrics, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось сохранить velocity метрики для {Symbol}.", symbol);
            }
        }

        // Анализируем истощение ликвидности
        var liquidityDrainEvents = await liquidityDrainAnalyzer.AnalyzeAsync(
            symbol,
            startTime,
            endTime,
            cancellationToken);

        // Сохраняем события истощения ликвидности в базу данных
        if (liquidityDrainEvents.Count > 0)
        {
            try
            {
                await repository.UpsertLiquidityDrainEventsAsync(liquidityDrainEvents, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось сохранить события истощения ликвидности для {Symbol}.", symbol);
            }
        }

        // Загружаем OrderBookDepthSnapshots для контекста правил
        var orderBookDepthSnapshots = await orderBookDepthRepository.GetSnapshotsAsync(
            symbol,
            startTime,
            endTime,
            cancellationToken);

        // Получаем отчет о качестве токена для применения адаптивных порогов
        TokenQualityReport? tokenQuality = null;
        var qualityFilterService = serviceProvider.GetService<Infrastructure.Services.TokenQualityFilterService>();
        if (qualityFilterService != null)
        {
            try
            {
                var qualityAnalyzer = serviceProvider.GetService<Application.Analysis.TokenQualityAnalyzer>();
                if (qualityAnalyzer != null)
                {
                    var qualityStartTime = endTime.AddDays(-7); // Анализируем за последние 7 дней
                    tokenQuality = await qualityAnalyzer.AnalyzeTokenQualityAsync(
                        symbol,
                        qualityStartTime,
                        endTime,
                        cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось получить отчет о качестве токена {Symbol}, правила будут использовать стандартные пороги", symbol);
            }
        }

        // АНАЛИЗ ТРЕНДА
        TrendLine? trendLine = null;
        TrendDirection trendDirection = TrendDirection.Sideways;
        MultiTimeframeAnalysis? multiTimeframe = null;
        
        var trendAnalysis = serviceProvider.GetService<Application.Abstractions.ITrendAnalysisService>();
        if (trendAnalysis != null)
        {
            try
            {
                trendLine = await trendAnalysis.CalculateTrendLineAsync(symbol, interval, startTime, endTime, cancellationToken);
                trendDirection = await trendAnalysis.AnalyzeTrendDirectionAsync(symbol, interval, startTime, endTime, cancellationToken);
                multiTimeframe = await trendAnalysis.AnalyzeMultipleTimeframesAsync(symbol, endTime, cancellationToken);
                
                _logger.LogDebug(
                    "Анализ тренда для {Symbol}: направление={Direction}, сила={Strength}, R²={RSquared:F3}",
                    symbol, trendDirection, trendLine.Strength, trendLine.RSquared);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось выполнить анализ тренда для {Symbol}, продолжаем без анализа тренда", symbol);
            }
        }

        // Создаём контекст для правил
        var ruleContext = new SignalRuleContext
        {
            Symbol = symbol,
            Interval = interval,
            AnalysisTimeUtc = endTime,
            VelocityMetrics = velocityMetrics,
            LiquidityDrainEvents = liquidityDrainEvents,
            VolumeAnomalies = anomalies,
            OrderBookSnapshots = orderBookDepthSnapshots,
            TokenQuality = tokenQuality,
            TrendLine = trendLine,
            TrendDirection = trendDirection,
            MultiTimeframeAnalysis = multiTimeframe
        };

        // Проверяем, нужно ли отключать правила на основе объема
        var excludedRules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (qualityFilterService != null)
        {
            var shouldDisableVolumeRules = await qualityFilterService.ShouldDisableVolumeRulesAsync(symbol, cancellationToken);
            if (shouldDisableVolumeRules)
            {
                excludedRules.Add("VolumeDivergence");
                _logger.LogDebug("Правило VolumeDivergence отключено для {Symbol} из-за нестабильного объема", symbol);
            }
        }

        // Оцениваем все правила (исключая указанные) с ML фильтрацией, если включена
        IReadOnlyList<PumpSignal> generatedSignals;
        if (mlOptions.Enabled && mlOptions.UseMLFiltering && mlEngine != null)
        {
            var enhancedSignals = await mlEngine.EvaluateWithMLAsync(
                ruleContext,
                excludedRules.Count > 0 ? excludedRules : null,
                useMLFiltering: true,
                cancellationToken);
            
            // Берем только одобренные ML сигналы
            generatedSignals = enhancedSignals
                .Where(s => s.IsMLApproved)
                .Select(s => s.Signal)
                .ToList();
            
            var totalSignals = enhancedSignals.Count;
            var approvedSignals = generatedSignals.Count;
            var rejectedSignals = totalSignals - approvedSignals;
            
            if (rejectedSignals > 0)
            {
                _logger.LogDebug(
                    "ML фильтрация для {Symbol}: одобрено {Approved}/{Total} сигналов (отклонено {Rejected})",
                    symbol,
                    approvedSignals,
                    totalSignals,
                    rejectedSignals);
            }
        }
        else
        {
            // Используем обычный движок без ML фильтрации
            generatedSignals = await signalRuleEngine.EvaluateAllRulesAsync(
                ruleContext,
                excludedRules.Count > 0 ? excludedRules : null,
                cancellationToken);
        }

        if (generatedSignals.Count == 0)
        {
            return 0;
        }

        // Фильтруем сигналы по минимальному уровню для сохранения
        var filteredSignals = generatedSignals
            .Where(s => s.Level >= _options.MinSignalLevel)
            .ToList();

        if (filteredSignals.Count == 0)
        {
            return 0;
        }

        // ДОПОЛНИТЕЛЬНЫЙ ФИЛЬТР: Исключаем слабые сигналы и дубликаты
        // Загружаем недавние сигналы для проверки дубликатов
        var recentSignalsForDeduplication = await signalRepository.GetRecentSignalsAsync(
            symbol,
            TimeSpan.FromMinutes(30), // За последние 30 минут
            cancellationToken);

        var signalsToSave = filteredSignals
            .Where(s => s.Confidence >= 60) // Минимум 60% уверенности
            .Where(s => !IsDuplicateSignal(s, recentSignalsForDeduplication)) // Не дубликат
            .ToList();

        if (signalsToSave.Count == 0)
        {
            _logger.LogDebug(
                "Нет сильных сигналов для {Symbol} после фильтрации (было {TotalCount}, отфильтровано: слабые/дубликаты)",
                symbol,
                filteredSignals.Count);
            return 0;
        }

        if (signalsToSave.Count < filteredSignals.Count)
        {
            _logger.LogDebug(
                "Отфильтровано {FilteredCount} слабых/дублирующихся сигналов для {Symbol} (осталось {RemainingCount})",
                filteredSignals.Count - signalsToSave.Count,
                symbol,
                signalsToSave.Count);
        }

        // Сохраняем сигналы в базу данных
        await signalRepository.CreateAsync(signalsToSave, cancellationToken);
        _logger.LogInformation(
            "Сгенерировано и сохранено {Count} сигналов для {Symbol}",
            signalsToSave.Count,
            symbol);

        // Отправляем уведомления в Telegram (если настроено)
        if (telegramNotifier != null)
        {
            try
            {
                _logger.LogDebug(
                    "Начинаем отправку {Count} Telegram уведомлений для {Symbol}",
                    signalsToSave.Count,
                    symbol);

                var sentCount = await telegramNotifier.SendSignalNotificationsAsync(signalsToSave, cancellationToken);
                
                if (sentCount > 0)
                {
                    _logger.LogInformation(
                        "✅ Отправлено {SentCount} из {TotalCount} Telegram уведомлений для {Symbol}",
                        sentCount,
                        signalsToSave.Count,
                        symbol);
                }
                else
                {
                    _logger.LogDebug(
                        "Не отправлено ни одного Telegram уведомления для {Symbol} (возможно, все сигналы ниже минимального уровня)",
                        symbol);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "❌ Не удалось отправить уведомления в Telegram для {Symbol}", symbol);
            }
        }
        else
        {
            _logger.LogDebug("TelegramNotifier не настроен, уведомления не отправляются для {Symbol}", symbol);
        }

        return signalsToSave.Count;
    }

    /// <summary>
    /// Проверяет, является ли новый сигнал дубликатом недавних сигналов.
    /// </summary>
    private bool IsDuplicateSignal(PumpSignal newSignal, IReadOnlyList<PumpSignal> recentSignals)
    {
        if (recentSignals.Count == 0)
        {
            return false;
        }

        // Проверяем дубликаты по комбинации: Symbol + RuleName + время (в пределах 30 минут)
        return recentSignals.Any(existing =>
            existing.Symbol == newSignal.Symbol &&
            existing.RuleName == newSignal.RuleName &&
            Math.Abs((existing.DetectedAtUtc - newSignal.DetectedAtUtc).TotalMinutes) < 30 &&
            // Дополнительная проверка: похожий Reason (первые 50 символов)
            (string.IsNullOrEmpty(existing.Reason) || string.IsNullOrEmpty(newSignal.Reason) ||
             existing.Reason.Substring(0, Math.Min(50, existing.Reason.Length)) ==
             newSignal.Reason.Substring(0, Math.Min(50, newSignal.Reason.Length))));
    }
}

