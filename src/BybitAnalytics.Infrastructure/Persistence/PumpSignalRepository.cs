using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Infrastructure.Persistence;

/// <summary>
/// Репозиторий для управления сигналами о pump/dump событиях.
/// </summary>
public sealed class PumpSignalRepository : IPumpSignalRepository
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PumpSignalRepository> _logger;

    public PumpSignalRepository(
        IServiceScopeFactory scopeFactory,
        ILogger<PumpSignalRepository> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task CreateAsync(IReadOnlyList<PumpSignal> signals, CancellationToken cancellationToken = default)
    {
        if (signals.Count == 0)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        // Устанавливаем CreatedAtUtc для всех сигналов
        var now = DateTimeOffset.UtcNow;
        foreach (var signal in signals)
        {
            if (signal.CreatedAtUtc == default)
            {
                signal.CreatedAtUtc = now;
            }
        }

        await dbContext.PumpSignals.AddRangeAsync(signals, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Сохранено {Count} сигналов для {Symbol}",
            signals.Count,
            signals.FirstOrDefault()?.Symbol ?? "unknown");
    }

    public async Task<IReadOnlyList<PumpSignal>> GetAsync(
        string symbol,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        SignalLevel? level = null,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = dbContext.PumpSignals
            .Where(s => s.Symbol == symbol);

        if (startTime.HasValue)
        {
            query = query.Where(s => s.DetectedAtUtc >= startTime.Value);
        }

        if (endTime.HasValue)
        {
            query = query.Where(s => s.DetectedAtUtc <= endTime.Value);
        }

        if (level.HasValue)
        {
            query = query.Where(s => s.Level == level.Value);
        }

        var signals = await query
            .OrderByDescending(s => s.DetectedAtUtc)
            .ToListAsync(cancellationToken);

        return signals;
    }

    public async Task<IReadOnlyList<PumpSignal>> GetLatestAsync(
        string symbol,
        int count = 10,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var signals = await dbContext.PumpSignals
            .Where(s => s.Symbol == symbol)
            .OrderByDescending(s => s.DetectedAtUtc)
            .Take(count)
            .ToListAsync(cancellationToken);

        return signals;
    }

    public async Task ConfirmAsync(Guid signalId, CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var signal = await dbContext.PumpSignals.FindAsync([signalId], cancellationToken);
        if (signal != null)
        {
            signal.IsConfirmed = true;
            signal.ConfirmedAtUtc = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Сигнал {SignalId} подтверждён", signalId);
        }
    }

    public async Task<IReadOnlyList<PumpSignal>> GetAllAsync(
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        SignalLevel? level = null,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = dbContext.PumpSignals.AsQueryable();

        if (startTime.HasValue)
        {
            query = query.Where(s => s.DetectedAtUtc >= startTime.Value);
        }

        if (endTime.HasValue)
        {
            query = query.Where(s => s.DetectedAtUtc <= endTime.Value);
        }

        if (level.HasValue)
        {
            query = query.Where(s => s.Level == level.Value);
        }

        var signals = await query
            .OrderByDescending(s => s.DetectedAtUtc)
            .ToListAsync(cancellationToken);

        return signals;
    }

    public async Task<IReadOnlyList<PumpSignal>> GetRecentSignalsAsync(
        string symbol,
        TimeSpan timeWindow,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var cutoffTime = DateTimeOffset.UtcNow - timeWindow;

        var signals = await dbContext.PumpSignals
            .Where(s => s.Symbol == symbol && s.DetectedAtUtc >= cutoffTime)
            .OrderByDescending(s => s.DetectedAtUtc)
            .ToListAsync(cancellationToken);

        return signals;
    }
}

