using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BybitAnalytics.Infrastructure.Persistence;

public sealed class OrderBookDepthRepository : IOrderBookDepthRepository
{
    private readonly IServiceScopeFactory _scopeFactory;

    public OrderBookDepthRepository(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task StoreSnapshotsAsync(IEnumerable<OrderBookDepthSnapshot> snapshots, CancellationToken cancellationToken)
    {
        if (!snapshots.Any())
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        await context.OrderBookDepthSnapshots.AddRangeAsync(snapshots, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrderBookDepthSnapshot>> GetSnapshotsAsync(
        string symbol,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var query = context.OrderBookDepthSnapshots
            .AsNoTracking()
            .Where(s => s.Symbol == symbol);

        var startUtc = startTime?.ToUniversalTime();
        if (startUtc.HasValue)
        {
            query = query.Where(s => s.CapturedAtUtc >= startUtc.Value);
        }

        var endUtc = endTime?.ToUniversalTime();
        if (endUtc.HasValue)
        {
            query = query.Where(s => s.CapturedAtUtc <= endUtc.Value);
        }

        return await query
            .OrderBy(s => s.CapturedAtUtc)
            .ToListAsync(cancellationToken);
    }
}

