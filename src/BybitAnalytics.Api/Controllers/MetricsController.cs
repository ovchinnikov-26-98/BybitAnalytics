using BybitAnalytics.Application.Metrics;
using Microsoft.AspNetCore.Mvc;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// Контроллер для получения метрик производительности системы.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class MetricsController : ControllerBase
{
    private readonly PerformanceMetrics _performanceMetrics;
    private readonly ILogger<MetricsController> _logger;

    public MetricsController(
        PerformanceMetrics performanceMetrics,
        ILogger<MetricsController> logger)
    {
        _performanceMetrics = performanceMetrics;
        _logger = logger;
    }

    /// <summary>
    /// Получает статистику обработки символов.
    /// </summary>
    /// <returns>Статистика обработки символов: среднее время, минимум, максимум, количество сигналов</returns>
    [HttpGet("symbol-processing")]
    [ProducesResponseType(typeof(SymbolProcessingStatistics), StatusCodes.Status200OK)]
    public ActionResult<SymbolProcessingStatistics> GetSymbolProcessingStatistics()
    {
        var stats = _performanceMetrics.GetSymbolProcessingStatistics();
        return Ok(stats);
    }

    /// <summary>
    /// Получает статистику по правилам детекции сигналов.
    /// </summary>
    /// <returns>Статистика по каждому правилу: количество оценок, срабатываний, процент срабатываний (trigger rate)</returns>
    [HttpGet("rules")]
    [ProducesResponseType(typeof(Dictionary<string, RuleMetrics>), StatusCodes.Status200OK)]
    public ActionResult<Dictionary<string, RuleMetrics>> GetRuleMetrics()
    {
        var metrics = _performanceMetrics.GetRuleMetrics();
        return Ok(metrics);
    }

    /// <summary>
    /// Сбрасывает все метрики производительности.
    /// </summary>
    /// <remarks>
    /// Внимание: это действие удалит всю накопленную статистику. Используйте для сброса метрик после изменения конфигурации порогов правил.
    /// </remarks>
    /// <returns>Подтверждение сброса метрик</returns>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult ResetMetrics()
    {
        _performanceMetrics.Reset();
        _logger.LogInformation("Метрики производительности сброшены");
        return Ok(new { message = "Metrics reset successfully", resetTime = DateTimeOffset.UtcNow });
    }
}

