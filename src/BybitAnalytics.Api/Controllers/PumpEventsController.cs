using BybitAnalytics.Api.Contracts;
using BybitAnalytics.Application.Services;
using BybitAnalytics.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace BybitAnalytics.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PumpEventsController : ControllerBase
{
    private readonly PumpEventService _pumpEventService;

    public PumpEventsController(PumpEventService pumpEventService)
    {
        _pumpEventService = pumpEventService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PumpEventDto>>> GetList(
        [FromQuery] string? symbol,
        [FromQuery] PumpEventType? eventType,
        [FromQuery] DateTimeOffset? startTime,
        [FromQuery] DateTimeOffset? endTime,
        CancellationToken cancellationToken)
    {
        var items = await _pumpEventService.GetAsync(symbol, eventType, startTime, endTime, cancellationToken);
        var result = items.Select(MapToDto);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PumpEventDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var item = await _pumpEventService.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        return Ok(MapToDto(item));
    }

    [HttpPost]
    public async Task<ActionResult<PumpEventDto>> Create([FromBody] PumpEventRequest request, CancellationToken cancellationToken)
    {
        if (request.EndTime <= request.StartTime)
        {
            ModelState.AddModelError(nameof(request.EndTime), "EndTime must be greater than StartTime.");
            return ValidationProblem(ModelState);
        }

        var pumpEvent = new PumpEvent
        {
            Symbol = request.Symbol.Trim().ToUpperInvariant(),
            InstrumentType = request.InstrumentType,
            EventType = request.EventType,
            StartTimeUtc = request.StartTime.ToUniversalTime(),
            EndTimeUtc = request.EndTime.ToUniversalTime(),
            PriceChangePercent = request.PriceChangePercent,
            VolumeChangePercent = request.VolumeChangePercent,
            Source = request.Source,
            Notes = request.Notes ?? string.Empty
        };

        var created = await _pumpEventService.CreateAsync(pumpEvent, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, MapToDto(created));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PumpEventDto>> Update(Guid id, [FromBody] PumpEventRequest request, CancellationToken cancellationToken)
    {
        if (request.EndTime <= request.StartTime)
        {
            ModelState.AddModelError(nameof(request.EndTime), "EndTime must be greater than StartTime.");
            return ValidationProblem(ModelState);
        }

        var updated = await _pumpEventService.UpdateAsync(new PumpEvent
        {
            Id = id,
            Symbol = request.Symbol.Trim().ToUpperInvariant(),
            InstrumentType = request.InstrumentType,
            EventType = request.EventType,
            StartTimeUtc = request.StartTime.ToUniversalTime(),
            EndTimeUtc = request.EndTime.ToUniversalTime(),
            PriceChangePercent = request.PriceChangePercent,
            VolumeChangePercent = request.VolumeChangePercent,
            Source = request.Source,
            Notes = request.Notes ?? string.Empty
        }, cancellationToken);

        if (updated is null)
        {
            return NotFound();
        }

        return Ok(MapToDto(updated));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _pumpEventService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    private static PumpEventDto MapToDto(PumpEvent pumpEvent) =>
        new(
            pumpEvent.Id,
            pumpEvent.Symbol,
            pumpEvent.InstrumentType,
            pumpEvent.EventType,
            pumpEvent.StartTimeUtc,
            pumpEvent.EndTimeUtc,
            pumpEvent.PriceChangePercent,
            pumpEvent.VolumeChangePercent,
            pumpEvent.Source,
            pumpEvent.Notes,
            pumpEvent.CreatedAtUtc,
            pumpEvent.UpdatedAtUtc);
}

