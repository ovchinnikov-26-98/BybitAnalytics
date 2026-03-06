using System.Threading;
using System.Threading.Tasks;
using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Ingestion;
using BybitAnalytics.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.HostedServices;

/// <summary>
/// Фоновый сервис, который регулярно подкачивает свечи и запускает анализ.
/// </summary>
public sealed class MarketDataIngestionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MarketDataIngestionOptions _options;
    private readonly ILogger<MarketDataIngestionHostedService> _logger;

    public MarketDataIngestionHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<MarketDataIngestionOptions> options,
        ILogger<MarketDataIngestionHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Market data ingestion is disabled.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.IntervalSeconds));

        // Небольшая пауза после запуска приложения
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var symbols = await ResolveSymbolsAsync(stoppingToken);
                if (symbols.Count == 0)
                {
                    _logger.LogWarning("Market data ingestion enabled but no symbols resolved.");
                }
                else
                {
                    _logger.LogInformation("📥 Запускаем сбор свечей для {Count} токенов.", symbols.Count);
                    await IngestSymbolsAsync(symbols, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка во время фонового сбора свечей.");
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
        var manualSymbols = _options.Symbols
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .ToList();

        using var scope = _scopeFactory.CreateScope();
        var tokenSelectionService = scope.ServiceProvider.GetRequiredService<ITokenSelectionService>();
        var autoSymbols = await tokenSelectionService.GetTopSymbolsAsync(cancellationToken);

        return manualSymbols
            .Concat(autoSymbols)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task IngestSymbolsAsync(IReadOnlyList<string> symbols, CancellationToken cancellationToken)
    {
        var lookbackMinutes = Math.Max(1, _options.LookbackMinutes);
        var endTime = MoscowTime.Now;
        var startTime = endTime.AddMinutes(-lookbackMinutes);
        var intervalName = string.IsNullOrWhiteSpace(_options.Interval) ? "15" : _options.Interval;
        var includeOrderBook = _options.IncludeOrderBookSnapshot;

        var maxParallel = Math.Max(1, _options.MaxParallelSymbols);
        using var semaphore = new SemaphoreSlim(maxParallel, maxParallel);

        var tasks = symbols.Select(symbol => IngestSymbolWithSemaphoreAsync(
            symbol,
            intervalName,
            startTime,
            endTime,
            includeOrderBook,
            semaphore,
            cancellationToken));

        await Task.WhenAll(tasks);
    }

    private async Task IngestSymbolWithSemaphoreAsync(
        string symbol,
        string interval,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        bool includeOrderBookSnapshot,
        SemaphoreSlim semaphore,
        CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var ingestionService = scope.ServiceProvider.GetRequiredService<MarketDataIngestionService>();

            var request = new MarketDataIngestionRequest(
                symbol,
                interval,
                startTime,
                endTime,
                includeOrderBookSnapshot);

            var result = await ingestionService.IngestAsync(request, cancellationToken);

            _logger.LogInformation(
                "✅ Сбор данных {Symbol}: свечей {Candles}, стаканов {OrderBooks}, аномалий {Anomalies}",
                symbol,
                result.CandlesStored,
                result.OrderBookSnapshotsStored,
                result.VolumeAnomaliesDetected);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // игнорируем отмену при остановке приложения
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось собрать данные для {Symbol}", symbol);
        }
        finally
        {
            semaphore.Release();
        }
    }
}


