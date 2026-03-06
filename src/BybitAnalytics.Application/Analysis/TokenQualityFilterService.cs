using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Сервис для фильтрации токенов по качеству, исключающий проблемные токены из торговли.
/// </summary>
public sealed class TokenQualityFilterService
{
    private readonly TokenQualityAnalyzer _qualityAnalyzer;
    private readonly TokenQualityFilterOptions _options;
    private readonly ILogger<TokenQualityFilterService> _logger;
    
    // Кэш для результатов анализа (символ -> (результат, время кэширования))
    private readonly Dictionary<string, (TokenQualityReport Report, DateTimeOffset CachedAt)> _cache = new();
    private readonly object _cacheLock = new();

    public TokenQualityFilterService(
        TokenQualityAnalyzer qualityAnalyzer,
        IOptions<TokenQualityFilterOptions> options,
        ILogger<TokenQualityFilterService> logger)
    {
        _qualityAnalyzer = qualityAnalyzer;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Фильтрует список токенов, исключая проблемные.
    /// </summary>
    public async Task<FilteredTokensResult> FilterTokensAsync(
        IReadOnlyList<string> symbols,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Фильтрация токенов по качеству отключена");
            return new FilteredTokensResult
            {
                AllowedSymbols = symbols.ToList(),
                ExcludedSymbols = new(),
                ExcludedReasons = new()
            };
        }

        var allowedSymbols = new List<string>();
        var excludedSymbols = new List<string>();
        var excludedReasons = new Dictionary<string, string>();

        // Сначала проверяем черный список
        foreach (var symbol in symbols)
        {
            if (_options.ExcludedSymbols.Contains(symbol, StringComparer.OrdinalIgnoreCase))
            {
                excludedSymbols.Add(symbol);
                excludedReasons[symbol] = "В черном списке (ExcludedSymbols)";
                _logger.LogDebug("Токен {Symbol} исключен: в черном списке", symbol);
            }
        }

        // Анализируем оставшиеся токены
        var symbolsToAnalyze = symbols
            .Where(s => !excludedSymbols.Contains(s, StringComparer.OrdinalIgnoreCase))
            .ToList();

        _logger.LogInformation(
            "Анализ качества {Count} токенов (исключено по черному списку: {ExcludedCount})",
            symbolsToAnalyze.Count,
            excludedSymbols.Count);

        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddDays(-_options.AnalysisPeriodDays);

        foreach (var symbol in symbolsToAnalyze)
        {
            try
            {
                var report = await GetQualityReportAsync(symbol, startTime, endTime, cancellationToken);

                if (!report.HasData)
                {
                    excludedSymbols.Add(symbol);
                    excludedReasons[symbol] = report.Reason;
                    _logger.LogDebug("Токен {Symbol} исключен: {Reason}", symbol, report.Reason);
                    continue;
                }

                var shouldExclude = ShouldExcludeToken(report, out var reason);
                if (shouldExclude)
                {
                    excludedSymbols.Add(symbol);
                    excludedReasons[symbol] = reason;
                    _logger.LogDebug("Токен {Symbol} исключен: {Reason} (Quality Score: {Score:F1})", symbol, reason, report.QualityScore);
                }
                else
                {
                    allowedSymbols.Add(symbol);
                    _logger.LogDebug("Токен {Symbol} допущен (Quality Score: {Score:F1})", symbol, report.QualityScore);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ошибка при анализе качества токена {Symbol}, исключаем из торговли", symbol);
                excludedSymbols.Add(symbol);
                excludedReasons[symbol] = $"Ошибка анализа: {ex.Message}";
            }
        }

        _logger.LogInformation(
            "Фильтрация завершена: допущено {AllowedCount}, исключено {ExcludedCount} из {TotalCount} токенов",
            allowedSymbols.Count,
            excludedSymbols.Count,
            symbols.Count);

        return new FilteredTokensResult
        {
            AllowedSymbols = allowedSymbols,
            ExcludedSymbols = excludedSymbols,
            ExcludedReasons = excludedReasons
        };
    }

    /// <summary>
    /// Определяет, нужно ли исключить токен на основе отчета о качестве.
    /// </summary>
    private bool ShouldExcludeToken(TokenQualityReport report, out string reason)
    {
        if (report.Metrics == null)
        {
            reason = "Нет метрик для анализа";
            return true;
        }

        var metrics = report.Metrics;

        // Проверка ликвидности (исключить токены с низкой ликвидностью - минимальный порог объема > 100,000 USDT/день)
        if (metrics.AverageVolume < _options.MinLiquidityVolume)
        {
            reason = $"Низкая ликвидность: средний объем {metrics.AverageVolume:F0} < {_options.MinLiquidityVolume:F0} USDT/день";
            return true;
        }

        // Проверка минимального объема (исключить токены с низким объемом - минимальный порог > 50,000 USDT/день)
        // Примечание: эта проверка выполняется после проверки ликвидности, но MinLiquidityVolume >= MinAverageVolume,
        // поэтому она может не сработать, если MinLiquidityVolume установлен выше MinAverageVolume
        if (metrics.AverageVolume < _options.MinAverageVolume)
        {
            reason = $"Низкий средний объем: {metrics.AverageVolume:F0} < {_options.MinAverageVolume:F0} USDT/день";
            return true;
        }

        // Проверка максимальной волатильности цены
        if (metrics.PriceVolatility > _options.MaxPriceVolatility)
        {
            reason = $"Высокая волатильность цены: {metrics.PriceVolatility:F2}% > {_options.MaxPriceVolatility:F2}%";
            return true;
        }

        // Проверка минимальной стабильности объема
        if (metrics.VolumeStability < _options.MinVolumeStability)
        {
            reason = $"Нестабильный объем: {metrics.VolumeStability:F1}% < {_options.MinVolumeStability:F1}%";
            return true;
        }

        // Проверка максимального процента spikes
        var spikesPercent = metrics.CandlesAnalyzed > 0
            ? (metrics.PriceSpikesCount * 100.0 / metrics.CandlesAnalyzed)
            : 0;
        if (spikesPercent > _options.MaxPriceSpikesPercent)
        {
            reason = $"Слишком много резких движений: {spikesPercent:F1}% > {_options.MaxPriceSpikesPercent:F1}%";
            return true;
        }

        // Проверка максимальной волатильности объема
        var volumeVolatilityRatio = metrics.AverageVolume > 0
            ? (metrics.VolumeVolatility / metrics.AverageVolume)
            : 0;
        if (volumeVolatilityRatio > _options.MaxVolumeVolatilityRatio)
        {
            reason = $"Высокая волатильность объема: {volumeVolatilityRatio:F2} > {_options.MaxVolumeVolatilityRatio:F2}";
            return true;
        }

        // Проверка минимального Quality Score
        if (report.QualityScore < _options.MinQualityScore)
        {
            reason = $"Низкий Quality Score: {report.QualityScore:F1} < {_options.MinQualityScore:F1}";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    /// <summary>
    /// Получает отчет о качестве токена с кэшированием.
    /// </summary>
    private async Task<TokenQualityReport> GetQualityReportAsync(
        string symbol,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        CancellationToken cancellationToken)
    {
        lock (_cacheLock)
        {
            if (_cache.TryGetValue(symbol, out var cached))
            {
                var cacheExpiry = cached.CachedAt.AddHours(_options.CacheHours);
                if (DateTimeOffset.UtcNow < cacheExpiry)
                {
                    _logger.LogDebug("Используем кэшированный отчет для {Symbol}", symbol);
                    return cached.Report;
                }
                else
                {
                    _cache.Remove(symbol);
                }
            }
        }

        var report = await _qualityAnalyzer.AnalyzeTokenQualityAsync(symbol, startTime, endTime, cancellationToken);

        lock (_cacheLock)
        {
            _cache[symbol] = (report, DateTimeOffset.UtcNow);
            
            // Очищаем старые записи из кэша
            var expiredKeys = _cache
                .Where(kvp => DateTimeOffset.UtcNow >= kvp.Value.CachedAt.AddHours(_options.CacheHours))
                .Select(kvp => kvp.Key)
                .ToList();
            
            foreach (var key in expiredKeys)
            {
                _cache.Remove(key);
            }
        }

        return report;
    }

    /// <summary>
    /// Определяет, нужно ли отключить правила на основе объема для токена.
    /// </summary>
    public async Task<bool> ShouldDisableVolumeRulesAsync(
        string symbol,
        CancellationToken cancellationToken = default)
    {
        if (!_options.DisableVolumeRulesForUnstableTokens)
        {
            return false;
        }

        var endTime = DateTimeOffset.UtcNow;
        var startTime = endTime.AddDays(-_options.AnalysisPeriodDays);

        try
        {
            var report = await GetQualityReportAsync(symbol, startTime, endTime, cancellationToken);
            
            if (report.Metrics == null || !report.HasData)
            {
                return false;
            }

            // Отключаем правила на основе объема, если:
            // 1. Нестабильный объем (VolumeStability < 20%)
            // 2. Высокая волатильность объема
            var volumeVolatilityRatio = report.Metrics.AverageVolume > 0
                ? (report.Metrics.VolumeVolatility / report.Metrics.AverageVolume)
                : 0;

            var shouldDisable = report.Metrics.VolumeStability < _options.MinVolumeStability ||
                               volumeVolatilityRatio > _options.MaxVolumeVolatilityRatio;

            if (shouldDisable)
            {
                _logger.LogInformation(
                    "Правила на основе объема отключены для {Symbol} (VolumeStability: {Stability:F1}%, VolumeVolatilityRatio: {Ratio:F2})",
                    symbol,
                    report.Metrics.VolumeStability,
                    volumeVolatilityRatio);
            }

            return shouldDisable;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при проверке необходимости отключения правил на основе объема для {Symbol}", symbol);
            return false;
        }
    }
}

/// <summary>
/// Результат фильтрации токенов.
/// </summary>
public sealed class FilteredTokensResult
{
    public List<string> AllowedSymbols { get; set; } = new();
    public List<string> ExcludedSymbols { get; set; } = new();
    public Dictionary<string, string> ExcludedReasons { get; set; } = new();
}

