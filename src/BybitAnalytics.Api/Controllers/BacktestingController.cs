using System.ComponentModel.DataAnnotations;
using BybitAnalytics.Application.Backtesting;
using BybitAnalytics.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// Контроллер для запуска backtesting правил детекции pump/dump сигналов на исторических данных.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class BacktestingController : ControllerBase
{
    private readonly BacktestEngine _backtestEngine;
    private readonly ILogger<BacktestingController> _logger;

    public BacktestingController(
        BacktestEngine backtestEngine,
        ILogger<BacktestingController> logger)
    {
        _backtestEngine = backtestEngine;
        _logger = logger;
    }

    /// <summary>
    /// Запускает backtesting для указанного периода и правил.
    /// </summary>
    /// <param name="symbol">Символ инструмента (например, BTCUSDT).</param>
    /// <param name="interval">Интервал свечей в минутах. Возможные значения: 1, 3, 5, 15, 30, 60, 120, 240, 720, D, W, M.</param>
    /// <param name="startTime">Начальное время периода backtesting (в формате ISO 8601, московское время).</param>
    /// <param name="endTime">Конечное время периода backtesting (в формате ISO 8601, московское время).</param>
    /// <param name="ruleNames">Список правил для тестирования (опционально, если пусто - тестируются все правила).</param>
    /// <param name="minSignalLevel">Минимальный уровень сигнала для учета (1=Observation, 2=Warning, 3=Entry).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// Результаты backtesting для каждого правила, включая метрики эффективности:
    /// - Precision (точность)
    /// - Recall (полнота)
    /// - F1-Score
    /// - Average Lead Time (среднее время опережения)
    /// - Profit Factor
    /// - Total Return
    /// </returns>
    /// <response code="200">Backtesting успешно выполнен.</response>
    /// <response code="400">Некорректные параметры запроса.</response>
    [HttpPost("run")]
    [ProducesResponseType(typeof(IReadOnlyList<BacktestResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<BacktestResult>>> RunBacktest(
        [FromQuery, Required] string symbol,
        [FromQuery] string interval = "60",
        [FromQuery, Required] DateTimeOffset? startTime = null,
        [FromQuery, Required] DateTimeOffset? endTime = null,
        [FromQuery] string[]? ruleNames = null,
        [FromQuery] Core.Models.SignalLevel minSignalLevel = Core.Models.SignalLevel.Warning,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return BadRequest("Symbol is required.");
        }

        if (!startTime.HasValue || !endTime.HasValue)
        {
            return BadRequest("StartTime and EndTime must be specified.");
        }

        var startUtc = MoscowTime.ToUtc(MoscowTime.Convert(startTime.Value));
        var endUtc = MoscowTime.ToUtc(MoscowTime.Convert(endTime.Value));

        if (endUtc <= startUtc)
        {
            return BadRequest("EndTime must be greater than StartTime.");
        }

        try
        {
            var request = new BacktestRequest(
                symbol.Trim().ToUpperInvariant(),
                interval,
                startUtc,
                endUtc,
                ruleNames?.ToList(),
                minSignalLevel);

            var results = await _backtestEngine.RunBacktestAsync(request, cancellationToken);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при выполнении backtesting для {Symbol}", symbol);
            return Problem("Не удалось выполнить backtesting. Подробности в логах.");
        }
    }

    /// <summary>
    /// Получает сводку результатов backtesting для быстрого анализа.
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public ActionResult GetSummary()
    {
        // В будущем можно добавить кэширование результатов или агрегированную статистику
        return Ok(new { message = "Используйте POST /api/backtesting/run для запуска backtesting" });
    }
}
