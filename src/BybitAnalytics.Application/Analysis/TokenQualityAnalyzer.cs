using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Анализатор качества токенов для выявления причин низкого win rate.
/// </summary>
public sealed class TokenQualityAnalyzer
{
    private readonly IMarketDataRepository _marketDataRepository;
    private readonly ILogger<TokenQualityAnalyzer> _logger;

    public TokenQualityAnalyzer(
        IMarketDataRepository marketDataRepository,
        ILogger<TokenQualityAnalyzer> logger)
    {
        _marketDataRepository = marketDataRepository;
        _logger = logger;
    }

    /// <summary>
    /// Анализирует характеристики токена для выявления причин низкого win rate.
    /// </summary>
    public async Task<TokenQualityReport> AnalyzeTokenQualityAsync(
        string symbol,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Анализ качества токена {Symbol} с {StartTime} по {EndTime}", symbol, startTime, endTime);

        // Загружаем свечи за период
        var candles = await _marketDataRepository.GetCandlesAsync(
            symbol,
            "15", // Используем 15-минутные свечи
            startTime.AddDays(-7), // Загружаем немного раньше для контекста
            endTime,
            cancellationToken);

        if (candles.Count == 0)
        {
            return new TokenQualityReport
            {
                Symbol = symbol,
                HasData = false,
                Reason = "Нет данных о свечах"
            };
        }

        // Рассчитываем метрики
        var metrics = CalculateMetrics(candles, startTime, endTime);

        // Определяем проблемы
        var issues = IdentifyIssues(metrics);

        return new TokenQualityReport
        {
            Symbol = symbol,
            HasData = true,
            Metrics = metrics,
            Issues = issues,
            QualityScore = CalculateQualityScore(metrics, issues),
            Recommendation = GenerateRecommendation(metrics, issues)
        };
    }

    /// <summary>
    /// Рассчитывает метрики качества токена.
    /// </summary>
    private TokenMetrics CalculateMetrics(IReadOnlyList<Candle> candles, DateTimeOffset startTime, DateTimeOffset endTime)
    {
        var relevantCandles = candles
            .Where(c => c.OpenTime >= startTime && c.OpenTime <= endTime)
            .ToList();

        if (relevantCandles.Count == 0)
        {
            relevantCandles = candles.TakeLast(100).ToList(); // Используем последние 100 свечей
        }

        // Средний объем
        var avgVolume = relevantCandles.Average(c => (double)c.Volume);
        var maxVolume = relevantCandles.Max(c => (double)c.Volume);
        var minVolume = relevantCandles.Min(c => (double)c.Volume);
        var volumeVolatility = CalculateVolatility(relevantCandles.Select(c => (double)c.Volume).ToList());

        // Волатильность цены
        var priceChanges = new List<double>();
        for (int i = 1; i < relevantCandles.Count; i++)
        {
            var change = ((double)relevantCandles[i].Close - (double)relevantCandles[i - 1].Close) / (double)relevantCandles[i - 1].Close * 100;
            priceChanges.Add(change);
        }
        var priceVolatility = priceChanges.Count > 0 ? CalculateVolatility(priceChanges) : 0;
        var avgPriceChange = priceChanges.Count > 0 ? Math.Abs(priceChanges.Average()) : 0;
        var maxPriceChange = priceChanges.Count > 0 ? Math.Abs(priceChanges.Max()) : 0;

        // Ликвидность (на основе объема)
        var liquidityScore = CalculateLiquidityScore(avgVolume, maxVolume, minVolume);

        // Стабильность объема
        var volumeStability = minVolume > 0 ? (minVolume / maxVolume) * 100 : 0;

        // Тренд
        var firstPrice = (double)relevantCandles.First().Close;
        var lastPrice = (double)relevantCandles.Last().Close;
        var totalPriceChange = ((lastPrice - firstPrice) / firstPrice) * 100;

        // Количество резких движений (spikes)
        var priceSpikes = priceChanges.Count(p => Math.Abs(p) > 5.0); // Движения > 5%
        var volumeSpikes = relevantCandles.Count(c => (double)c.Volume > avgVolume * 3); // Объем > 3x среднего

        return new TokenMetrics
        {
            AverageVolume = avgVolume,
            MaxVolume = maxVolume,
            MinVolume = minVolume,
            VolumeVolatility = volumeVolatility,
            PriceVolatility = priceVolatility,
            AveragePriceChange = avgPriceChange,
            MaxPriceChange = maxPriceChange,
            LiquidityScore = liquidityScore,
            VolumeStability = volumeStability,
            TotalPriceChange = totalPriceChange,
            PriceSpikesCount = priceSpikes,
            VolumeSpikesCount = volumeSpikes,
            CandlesAnalyzed = relevantCandles.Count
        };
    }

    /// <summary>
    /// Рассчитывает волатильность (стандартное отклонение).
    /// </summary>
    private double CalculateVolatility(List<double> values)
    {
        if (values.Count == 0) return 0;
        var avg = values.Average();
        var sumSquaredDiffs = values.Sum(v => Math.Pow(v - avg, 2));
        return Math.Sqrt(sumSquaredDiffs / values.Count);
    }

    /// <summary>
    /// Рассчитывает оценку ликвидности.
    /// </summary>
    private double CalculateLiquidityScore(double avgVolume, double maxVolume, double minVolume)
    {
        // Нормализуем объем (чем больше, тем лучше)
        var normalizedVolume = Math.Log10(avgVolume + 1) * 10; // Логарифмическая шкала
        
        // Учитываем стабильность (разница между max и min)
        var stability = minVolume > 0 ? (minVolume / maxVolume) : 0;
        
        // Комбинируем
        return normalizedVolume * (0.7 + stability * 0.3); // 70% объема, 30% стабильности
    }

    /// <summary>
    /// Выявляет проблемы токена.
    /// </summary>
    private List<TokenIssue> IdentifyIssues(TokenMetrics metrics)
    {
        var issues = new List<TokenIssue>();

        // Низкая ликвидность
        if (metrics.LiquidityScore < 20)
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.LowLiquidity,
                Severity = metrics.LiquidityScore < 10 ? IssueSeverity.Critical : IssueSeverity.High,
                Description = $"Низкая ликвидность (оценка: {metrics.LiquidityScore:F1}). Средний объем: {metrics.AverageVolume:F0}",
                Impact = "Высокий риск манипуляций, большие спреды, ложные сигналы"
            });
        }

        // Высокая волатильность
        if (metrics.PriceVolatility > 3.0)
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.HighVolatility,
                Severity = metrics.PriceVolatility > 5.0 ? IssueSeverity.Critical : IssueSeverity.High,
                Description = $"Высокая волатильность цены ({metrics.PriceVolatility:F2}%). Максимальное изменение: {metrics.MaxPriceChange:F2}%",
                Impact = "Много ложных сигналов, сложно определить реальные движения"
            });
        }

        // Нестабильный объем
        if (metrics.VolumeStability < 20)
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.UnstableVolume,
                Severity = IssueSeverity.Medium,
                Description = $"Нестабильный объем торговли (стабильность: {metrics.VolumeStability:F1}%). Разброс: {metrics.MinVolume:F0} - {metrics.MaxVolume:F0}",
                Impact = "Сигналы на основе объема могут быть ненадежными"
            });
        }

        // Слишком много резких движений
        if (metrics.PriceSpikesCount > metrics.CandlesAnalyzed * 0.1) // Более 10% свечей с резкими движениями
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.TooManySpikes,
                Severity = IssueSeverity.High,
                Description = $"Слишком много резких движений цены ({metrics.PriceSpikesCount} из {metrics.CandlesAnalyzed}, {metrics.PriceSpikesCount * 100.0 / metrics.CandlesAnalyzed:F1}%)",
                Impact = "Токен подвержен манипуляциям или имеет нестабильную торговлю"
            });
        }

        // Низкий средний объем
        if (metrics.AverageVolume < 10000) // Порог можно настроить
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.LowVolume,
                Severity = IssueSeverity.Medium,
                Description = $"Низкий средний объем торговли: {metrics.AverageVolume:F0}",
                Impact = "Недостаточно данных для надежного анализа, высокий шум"
            });
        }

        // Высокая волатильность объема
        if (metrics.VolumeVolatility > metrics.AverageVolume * 2)
        {
            issues.Add(new TokenIssue
            {
                Type = IssueType.HighVolumeVolatility,
                Severity = IssueSeverity.Medium,
                Description = $"Высокая волатильность объема (стандартное отклонение: {metrics.VolumeVolatility:F0})",
                Impact = "Сигналы на основе объема могут быть ненадежными"
            });
        }

        return issues;
    }

    /// <summary>
    /// Рассчитывает общую оценку качества токена (0-100).
    /// </summary>
    private double CalculateQualityScore(TokenMetrics metrics, List<TokenIssue> issues)
    {
        var score = 100.0;

        // Штрафы за проблемы
        foreach (var issue in issues)
        {
            var penalty = issue.Severity switch
            {
                IssueSeverity.Critical => 30.0,
                IssueSeverity.High => 15.0,
                IssueSeverity.Medium => 8.0,
                IssueSeverity.Low => 3.0,
                _ => 0.0
            };
            score -= penalty;
        }

        // Бонусы за хорошие показатели
        if (metrics.LiquidityScore > 50) score += 10;
        if (metrics.PriceVolatility < 2.0) score += 10;
        if (metrics.VolumeStability > 50) score += 5;

        return Math.Max(0, Math.Min(100, score));
    }

    /// <summary>
    /// Генерирует рекомендацию на основе анализа.
    /// </summary>
    private string GenerateRecommendation(TokenMetrics metrics, List<TokenIssue> issues)
    {
        if (issues.Count == 0)
        {
            return "Токен имеет хорошие характеристики для торговли. Система должна работать надежно.";
        }

        var criticalIssues = issues.Where(i => i.Severity == IssueSeverity.Critical).ToList();
        if (criticalIssues.Count > 0)
        {
            return $"⚠️ КРИТИЧЕСКИЕ ПРОБЛЕМЫ: {string.Join(", ", criticalIssues.Select(i => i.Type.ToString()))}. " +
                   $"Рекомендуется ИСКЛЮЧИТЬ этот токен из торговли или использовать с крайней осторожностью.";
        }

        var highIssues = issues.Where(i => i.Severity == IssueSeverity.High).ToList();
        if (highIssues.Count > 0)
        {
            return $"⚠️ СЕРЬЕЗНЫЕ ПРОБЛЕМЫ: {string.Join(", ", highIssues.Select(i => i.Type.ToString()))}. " +
                   $"Рекомендуется использовать более строгие фильтры или снизить размер позиции.";
        }

        return $"⚠️ Обнаружены проблемы: {string.Join(", ", issues.Select(i => i.Type.ToString()))}. " +
               $"Можно торговать, но с осторожностью.";
    }
}

/// <summary>
/// Отчет о качестве токена.
/// </summary>
public sealed class TokenQualityReport
{
    public string Symbol { get; set; } = string.Empty;
    public bool HasData { get; set; }
    public string Reason { get; set; } = string.Empty;
    public TokenMetrics? Metrics { get; set; }
    public List<TokenIssue> Issues { get; set; } = new();
    public double QualityScore { get; set; }
    public string Recommendation { get; set; } = string.Empty;
}

/// <summary>
/// Метрики токена.
/// </summary>
public sealed class TokenMetrics
{
    public double AverageVolume { get; set; }
    public double MaxVolume { get; set; }
    public double MinVolume { get; set; }
    public double VolumeVolatility { get; set; }
    public double PriceVolatility { get; set; }
    public double AveragePriceChange { get; set; }
    public double MaxPriceChange { get; set; }
    public double LiquidityScore { get; set; }
    public double VolumeStability { get; set; }
    public double TotalPriceChange { get; set; }
    public int PriceSpikesCount { get; set; }
    public int VolumeSpikesCount { get; set; }
    public int CandlesAnalyzed { get; set; }
}

/// <summary>
/// Проблема токена.
/// </summary>
public sealed class TokenIssue
{
    public IssueType Type { get; set; }
    public IssueSeverity Severity { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
}

/// <summary>
/// Тип проблемы.
/// </summary>
public enum IssueType
{
    LowLiquidity,
    HighVolatility,
    UnstableVolume,
    TooManySpikes,
    LowVolume,
    HighVolumeVolatility
}

/// <summary>
/// Серьезность проблемы.
/// </summary>
public enum IssueSeverity
{
    Low,
    Medium,
    High,
    Critical
}

