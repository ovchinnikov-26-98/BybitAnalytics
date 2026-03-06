using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Infrastructure.Configuration;
using BybitAnalytics.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.HostedServices;

public sealed class OrderBookDepthIngestionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OrderBookIngestionOptions _options;
    private readonly ILogger<OrderBookDepthIngestionHostedService> _logger;

    public OrderBookDepthIngestionHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<OrderBookIngestionOptions> options,
        ILogger<OrderBookDepthIngestionHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Order book depth ingestion is disabled.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var symbols = await ResolveSymbolsAsync(stoppingToken);
                if (symbols.Count == 0)
                {
                    _logger.LogWarning("Order book depth ingestion enabled but no symbols resolved.");
                }
                else
                {
                    _logger.LogInformation("Collecting order book snapshots for {Count} symbols.", symbols.Count);
                    await CollectSnapshots(symbols, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка во время сбора стаканов.");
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

        return manualSymbols
            .Concat(autoSymbols)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task CollectSnapshots(IReadOnlyList<string> symbols, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var marketDataProvider = scope.ServiceProvider.GetRequiredService<IMarketDataProvider>();
        var repository = scope.ServiceProvider.GetRequiredService<IOrderBookDepthRepository>();

        var snapshots = new List<Core.Models.OrderBookDepthSnapshot>();

        foreach (var symbol in symbols)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                var depth = await marketDataProvider.GetOrderBookAsync(symbol, cancellationToken);
                if (depth is null)
                {
                    continue;
                }

                var bids = depth.Bids.Select(l => (l.Price, l.Quantity)).ToList();
                var asks = depth.Asks.Select(l => (l.Price, l.Quantity)).ToList();

                if (bids.Count == 0 || asks.Count == 0)
                {
                    continue;
                }

                var snapshot = OrderBookDepthMetricCalculator.Calculate(symbol, depth.Timestamp, bids, asks, _logger);
                snapshots.Add(snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось получить стакан для {Symbol}", symbol);
            }
        }

        if (snapshots.Count > 0)
        {
            await repository.StoreSnapshotsAsync(snapshots, cancellationToken);
            _logger.LogInformation("Сохранено {Count} снимков стакана.", snapshots.Count);
        }
    }
}

