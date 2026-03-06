using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace BybitAnalytics.Infrastructure.Persistence;

public sealed class PumpEventRepository : IPumpEventRepository
{
    private readonly AnalyticsDbContext _context;

    public PumpEventRepository(AnalyticsDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PumpEvent>> GetAsync(
        string? symbol,
        PumpEventType? eventType,
        DateTimeOffset? start,
        DateTimeOffset? end,
        CancellationToken cancellationToken)
    {
        var query = _context.PumpEvents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(symbol))
        {
            query = query.Where(e => e.Symbol == symbol.ToUpperInvariant());
        }

        if (eventType.HasValue)
        {
            query = query.Where(e => e.EventType == eventType.Value);
        }

        if (start.HasValue)
        {
            query = query.Where(e => e.StartTimeUtc >= start.Value);
        }

        if (end.HasValue)
        {
            query = query.Where(e => e.EndTimeUtc <= end.Value);
        }

        return await query
            .OrderByDescending(e => e.StartTimeUtc)
            .ToListAsync(cancellationToken);
    }

    public Task<PumpEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _context.PumpEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task CreateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken)
    {
        _context.PumpEvents.Add(pumpEvent);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(PumpEvent pumpEvent, CancellationToken cancellationToken)
    {
        _context.PumpEvents.Update(pumpEvent);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _context.PumpEvents
            .Where(e => e.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
    }
}

