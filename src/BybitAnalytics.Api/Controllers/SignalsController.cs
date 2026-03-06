using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Core.Models;
using BybitAnalytics.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;

namespace BybitAnalytics.Api.Controllers;

/// <summary>
/// Контроллер для работы со сигналами и получения статистики.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class SignalsController : ControllerBase
{
    private readonly IPumpSignalRepository _signalRepository;
    private readonly IMarketDataRepository _marketDataRepository;
    private readonly SignalGenerationOptions _signalOptions;
    private readonly SignalAnalysisService _signalAnalysisService;
    private readonly ILogger<SignalsController> _logger;

    public SignalsController(
        IPumpSignalRepository signalRepository,
        IMarketDataRepository marketDataRepository,
        IOptions<SignalGenerationOptions> signalOptions,
        SignalAnalysisService signalAnalysisService,
        ILogger<SignalsController> logger)
    {
        _signalRepository = signalRepository;
        _marketDataRepository = marketDataRepository;
        _signalOptions = signalOptions.Value;
        _signalAnalysisService = signalAnalysisService;
        _logger = logger;
    }

    /// <summary>
    /// Получает статистику по сигналам за указанный период.
    /// </summary>
    /// <param name="startTime">Начальное время (по умолчанию: 7 дней назад). Пример: 2024-01-01T00:00:00Z</param>
    /// <param name="endTime">Конечное время (по умолчанию: сейчас). Пример: 2024-01-15T00:00:00Z</param>
    /// <param name="symbol">Фильтр по символу (опционально). Пример: BTCUSDT</param>
    /// <returns>Статистика по сигналам</returns>
    [HttpGet("statistics")]
    [ProducesResponseType(typeof(SignalStatistics), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SignalStatistics>> GetStatistics(
        [FromQuery] DateTimeOffset? startTime = null,
        [FromQuery] DateTimeOffset? endTime = null,
        [FromQuery] string? symbol = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startTime ?? DateTimeOffset.UtcNow.AddDays(-7);
            var end = endTime ?? DateTimeOffset.UtcNow;

            // Получаем все сигналы за период
            var allSignals = await _signalRepository.GetAsync(
                symbol ?? string.Empty,
                start,
                end,
                level: null,
                cancellationToken);

            // Фильтруем по символу, если указан
            var signals = string.IsNullOrWhiteSpace(symbol)
                ? allSignals
                : allSignals.Where(s => s.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)).ToList();

            var statistics = new SignalStatistics
            {
                TotalSignals = signals.Count,
                StartTime = start,
                EndTime = end,
                Symbol = symbol,
                ByLevel = new Dictionary<string, int>
                {
                    ["Observation"] = signals.Count(s => s.Level == SignalLevel.Observation),
                    ["Warning"] = signals.Count(s => s.Level == SignalLevel.Warning),
                    ["Entry"] = signals.Count(s => s.Level == SignalLevel.Entry)
                },
                ByRule = signals
                    .GroupBy(s => s.RuleName)
                    .ToDictionary(g => g.Key, g => g.Count()),
                ConfirmedSignals = signals.Count(s => s.IsConfirmed == true),
                AverageConfidence = signals.Count > 0
                    ? (double)signals.Average(s => s.Confidence)
                    : 0,
                TopSymbols = signals
                    .GroupBy(s => s.Symbol)
                    .OrderByDescending(g => g.Count())
                    .Take(10)
                    .ToDictionary(g => g.Key, g => g.Count())
            };

            return Ok(statistics);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при получении статистики сигналов");
            return StatusCode(500, new { error = "Ошибка при получении статистики" });
        }
    }

    /// <summary>
    /// Получает последние сигналы.
    /// </summary>
    /// <param name="symbol">Фильтр по символу (опционально). Пример: BTCUSDT</param>
    /// <param name="count">Количество сигналов (по умолчанию: 20, максимум: 100)</param>
    /// <param name="level">Фильтр по уровню сигнала: 1=Observation, 2=Warning, 3=Entry</param>
    /// <returns>Список последних сигналов</returns>
    [HttpGet("latest")]
    [ProducesResponseType(typeof(IReadOnlyList<PumpSignal>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<PumpSignal>>> GetLatest(
        [FromQuery] string? symbol = null,
        [FromQuery, Range(1, 100)] int count = 20,
        [FromQuery] SignalLevel? level = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(symbol))
            {
                // Если символ не указан, получаем последние сигналы из всех символов
                var allSignals = await _signalRepository.GetAsync(
                    string.Empty,
                    DateTimeOffset.UtcNow.AddDays(-1),
                    DateTimeOffset.UtcNow,
                    level,
                    cancellationToken);

                var filtered = level.HasValue
                    ? allSignals.Where(s => s.Level == level.Value)
                    : allSignals;

                return Ok(filtered
                    .OrderByDescending(s => s.DetectedAtUtc)
                    .Take(count)
                    .ToList());
            }

            var signals = await _signalRepository.GetLatestAsync(symbol, count, cancellationToken);
            
            if (level.HasValue)
            {
                signals = signals.Where(s => s.Level == level.Value).ToList();
            }

            return Ok(signals);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при получении последних сигналов");
            return StatusCode(500, new { error = "Ошибка при получении сигналов" });
        }
    }

    /// <summary>
    /// Получает список активных токенов (токены с данными за последний период).
    /// </summary>
    /// <param name="hours">Период в часах для поиска токенов (по умолчанию: из конфигурации SignalGeneration.LookbackHours). Пример: 24</param>
    /// <returns>Список активных токенов со статистикой сигналов</returns>
    [HttpGet("active-tokens")]
    [ProducesResponseType(typeof(ActiveTokensResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ActiveTokensResponse>> GetActiveTokens(
        [FromQuery, Range(1, 168)] int? hours = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var lookbackHours = hours ?? _signalOptions.LookbackHours;
            var endTime = DateTimeOffset.UtcNow;
            var startTime = endTime.AddHours(-Math.Abs(lookbackHours));

            var symbols = await _marketDataRepository.GetSymbolsWithDataAsync(
                _signalOptions.Interval,
                startTime,
                endTime,
                cancellationToken);

            // Фильтруем только USDT пары
            var filteredSymbols = symbols
                .Where(s => s.EndsWith("USDT", StringComparison.OrdinalIgnoreCase))
                .Where(s => !string.Equals(s, "USDCUSDT", StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s)
                .ToList();

            // Получаем статистику по сигналам для каждого токена
            var tokensWithStats = new List<TokenInfo>();
            foreach (var symbol in filteredSymbols)
            {
                var signals = await _signalRepository.GetAsync(
                    symbol,
                    startTime,
                    endTime,
                    level: null,
                    cancellationToken);

                tokensWithStats.Add(new TokenInfo
                {
                    Symbol = symbol,
                    SignalCount = signals.Count,
                    LastSignalTime = signals.Count > 0
                        ? signals.Max(s => s.DetectedAtUtc)
                        : null,
                    SignalsByLevel = new Dictionary<string, int>
                    {
                        ["Observation"] = signals.Count(s => s.Level == SignalLevel.Observation),
                        ["Warning"] = signals.Count(s => s.Level == SignalLevel.Warning),
                        ["Entry"] = signals.Count(s => s.Level == SignalLevel.Entry)
                    }
                });
            }

            return Ok(new ActiveTokensResponse
            {
                TotalTokens = filteredSymbols.Count,
                LookbackHours = lookbackHours,
                Tokens = tokensWithStats
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при получении списка активных токенов");
            return StatusCode(500, new { error = "Ошибка при получении списка токенов" });
        }
    }

    /// <summary>
    /// Анализирует все сигналы за указанный период и рассчитывает win rate на основе реальных движений цены.
    /// </summary>
    /// <param name="startTime">Начальное время (по умолчанию: 7 дней назад). Пример: 2024-01-01T00:00:00Z</param>
    /// <param name="endTime">Конечное время (по умолчанию: сейчас). Пример: 2024-01-15T00:00:00Z</param>
    /// <returns>Результат анализа сигналов с win rate и статистикой</returns>
    [HttpGet("analyze")]
    [ProducesResponseType(typeof(SignalAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SignalAnalysisResult>> AnalyzeSignals(
        [FromQuery] DateTimeOffset? startTime = null,
        [FromQuery] DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startTime ?? DateTimeOffset.UtcNow.AddDays(-7);
            var end = endTime ?? DateTimeOffset.UtcNow;

            if (end <= start)
            {
                return BadRequest(new { error = "EndTime must be greater than StartTime" });
            }

            var result = await _signalAnalysisService.AnalyzeSignalsAsync(
                start,
                end,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при анализе сигналов");
            return StatusCode(500, new { error = "Ошибка при анализе сигналов" });
        }
    }

    /// <summary>
    /// Анализирует качество токена для выявления причин низкого win rate.
    /// </summary>
    /// <param name="symbol">Символ токена. Пример: CLOUDUSDT</param>
    /// <param name="startTime">Начальное время (по умолчанию: 7 дней назад). Пример: 2024-01-01T00:00:00Z</param>
    /// <param name="endTime">Конечное время (по умолчанию: сейчас). Пример: 2024-01-15T00:00:00Z</param>
    /// <returns>Отчет о качестве токена с выявленными проблемами</returns>
    [HttpGet("token-quality/{symbol}")]
    [ProducesResponseType(typeof(TokenQualityReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TokenQualityReport>> GetTokenQuality(
        string symbol,
        [FromQuery] DateTimeOffset? startTime = null,
        [FromQuery] DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startTime ?? DateTimeOffset.UtcNow.AddDays(-7);
            var end = endTime ?? DateTimeOffset.UtcNow;

            if (end <= start)
            {
                return BadRequest(new { error = "EndTime must be greater than StartTime" });
            }

            var analyzer = HttpContext.RequestServices.GetRequiredService<TokenQualityAnalyzer>();
            var result = await analyzer.AnalyzeTokenQualityAsync(
                symbol.ToUpperInvariant(),
                start,
                end,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при анализе качества токена {Symbol}", symbol);
            return StatusCode(500, new { error = "Ошибка при анализе качества токена" });
        }
    }

    /// <summary>
    /// Получает список токенов с низким win rate и причины проблем.
    /// </summary>
    /// <param name="startTime">Начальное время (по умолчанию: 7 дней назад). Пример: 2024-01-01T00:00:00Z</param>
    /// <param name="endTime">Конечное время (по умолчанию: сейчас). Пример: 2024-01-15T00:00:00Z</param>
    /// <param name="minWinRate">Минимальный порог win rate (по умолчанию: 30%). Токены с win rate ниже будут проанализированы</param>
    /// <returns>Список токенов с низким win rate</returns>
    [HttpGet("low-win-rate-tokens")]
    [ProducesResponseType(typeof(LowWinRateAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LowWinRateAnalysisResult>> GetLowWinRateTokens(
        [FromQuery] DateTimeOffset? startTime = null,
        [FromQuery] DateTimeOffset? endTime = null,
        [FromQuery] double minWinRate = 30.0,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startTime ?? DateTimeOffset.UtcNow.AddDays(-7);
            var end = endTime ?? DateTimeOffset.UtcNow;

            if (end <= start)
            {
                return BadRequest(new { error = "EndTime must be greater than StartTime" });
            }

            var result = await _signalAnalysisService.AnalyzeLowWinRateTokensAsync(
                start,
                end,
                minWinRate,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при получении токенов с низким win rate");
            return StatusCode(500, new { error = "Ошибка при получении токенов с низким win rate" });
        }
    }
}

/// <summary>
/// Информация о токене.
/// </summary>
public sealed class TokenInfo
{
    public string Symbol { get; set; } = string.Empty;
    public int SignalCount { get; set; }
    public DateTimeOffset? LastSignalTime { get; set; }
    public Dictionary<string, int> SignalsByLevel { get; set; } = new();
}

/// <summary>
/// Ответ со списком активных токенов.
/// </summary>
public sealed class ActiveTokensResponse
{
    public int TotalTokens { get; set; }
    public int LookbackHours { get; set; }
    public List<TokenInfo> Tokens { get; set; } = new();
}

/// <summary>
/// Статистика по сигналам.
/// </summary>
public sealed class SignalStatistics
{
    public int TotalSignals { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public string? Symbol { get; set; }
    public Dictionary<string, int> ByLevel { get; set; } = new();
    public Dictionary<string, int> ByRule { get; set; } = new();
    public int ConfirmedSignals { get; set; }
    public double AverageConfidence { get; set; }
    public Dictionary<string, int> TopSymbols { get; set; } = new();
}

