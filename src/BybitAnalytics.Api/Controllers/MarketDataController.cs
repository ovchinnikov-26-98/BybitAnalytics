using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Ingestion;
using Microsoft.AspNetCore.Mvc;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// REST endpoint для ручного запуска пайплайна сбора данных.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class MarketDataController : ControllerBase
{
    private readonly MarketDataIngestionService _ingestionService;
    private readonly ILogger<MarketDataController> _logger;

    public MarketDataController(MarketDataIngestionService ingestionService, ILogger<MarketDataController> logger)
    {
        _ingestionService = ingestionService;
        _logger = logger;
    }

    /// <summary>
    /// Триггерит загрузку свечей/ордебука и немедленный анализ.
    /// </summary>
    [HttpPost("ingest")]
    public async Task<ActionResult<MarketDataIngestionResult>> Ingest([FromBody] MarketDataIngestionDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Symbol))
        {
            return BadRequest("Symbol is required.");
        }

        var start = request.StartTime.HasValue
            ? MoscowTime.Convert(request.StartTime.Value)
            : MoscowTime.Now.AddHours(-4);

        var end = request.EndTime.HasValue
            ? MoscowTime.Convert(request.EndTime.Value)
            : (DateTimeOffset?)null;

        if (end.HasValue && end <= start)
        {
            return BadRequest("EndTime must be greater than StartTime.");
        }

        var ingestionRequest = new MarketDataIngestionRequest(
            request.Symbol.Trim().ToUpperInvariant(),
            request.Interval ?? "60",
            start,
            end,
            request.IncludeOrderBookSnapshot);

        try
        {
            var result = await _ingestionService.IngestAsync(ingestionRequest, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при сборе данных для {Symbol}", request.Symbol);
            return Problem("Не удалось собрать данные. Подробности в логах.");
        }
    }
}

public sealed class MarketDataIngestionDto
{
    /// <summary> Биржевой тикер, например BTCUSDT. </summary>
    public string Symbol { get; init; } = string.Empty;

    public string? Interval { get; init; }

    public DateTimeOffset? StartTime { get; init; }

    public DateTimeOffset? EndTime { get; init; }

    public bool IncludeOrderBookSnapshot { get; init; } = true;
}

