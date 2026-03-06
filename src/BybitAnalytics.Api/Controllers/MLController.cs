using BybitAnalytics.Application.ML;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// Контроллер для управления ML моделью предсказания успешности сигналов.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class MLController : ControllerBase
{
    private readonly ISignalPredictionService _predictionService;
    private readonly MLModelTrainingService _trainingService;
    private readonly ILogger<MLController> _logger;

    public MLController(
        ISignalPredictionService predictionService,
        MLModelTrainingService trainingService,
        ILogger<MLController> logger)
    {
        _predictionService = predictionService;
        _trainingService = trainingService;
        _logger = logger;
    }

    /// <summary>
    /// Обучает модель на исторических данных для указанного символа.
    /// </summary>
    [HttpPost("train")]
    [ProducesResponseType(typeof(TrainingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TrainingResult>> TrainModel(
        [FromBody] TrainModelRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation(
                "Запрос на обучение модели для {Symbol} с {StartTime} по {EndTime}",
                request.Symbol,
                request.StartTime,
                request.EndTime);

            var result = await _trainingService.TrainOnHistoricalDataAsync(
                request.Symbol,
                request.StartTime,
                request.EndTime,
                request.Interval ?? "15",
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обучении модели");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Загружает предобученную модель из файла.
    /// </summary>
    [HttpPost("load")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> LoadModel(
        [FromBody] LoadModelRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _predictionService.LoadModelAsync(request.ModelPath, cancellationToken);
            return Ok(new { message = "Модель успешно загружена", path = request.ModelPath });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке модели");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Сохраняет текущую модель в файл.
    /// </summary>
    [HttpPost("save")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> SaveModel(
        [FromBody] SaveModelRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!_predictionService.IsModelLoaded)
            {
                return BadRequest(new { error = "Модель не загружена. Сначала обучите или загрузите модель." });
            }

            await _predictionService.SaveModelAsync(request.ModelPath, cancellationToken);
            return Ok(new { message = "Модель успешно сохранена", path = request.ModelPath });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при сохранении модели");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Получает статус ML модели.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(MLModelStatus), StatusCodes.Status200OK)]
    public ActionResult<MLModelStatus> GetStatus()
    {
        return Ok(new MLModelStatus
        {
            IsModelLoaded = _predictionService.IsModelLoaded
        });
    }
}

/// <summary>
/// Запрос на обучение модели.
/// </summary>
public sealed class TrainModelRequest
{
    [Required]
    public string Symbol { get; set; } = string.Empty;

    [Required]
    public DateTimeOffset StartTime { get; set; }

    [Required]
    public DateTimeOffset EndTime { get; set; }

    public string? Interval { get; set; }
}

/// <summary>
/// Запрос на загрузку модели.
/// </summary>
public sealed class LoadModelRequest
{
    [Required]
    public string ModelPath { get; set; } = string.Empty;
}

/// <summary>
/// Запрос на сохранение модели.
/// </summary>
public sealed class SaveModelRequest
{
    [Required]
    public string ModelPath { get; set; } = string.Empty;
}

/// <summary>
/// Статус ML модели.
/// </summary>
public sealed class MLModelStatus
{
    public bool IsModelLoaded { get; set; }
}

