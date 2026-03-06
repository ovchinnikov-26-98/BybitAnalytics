using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application.Analysis;

/// <summary>
/// Сервис для анализа тренда на основе линейной регрессии и технических индикаторов.
/// </summary>
public sealed class TrendAnalysisService : ITrendAnalysisService
{
    private readonly IMarketDataRepository _repository;
    private readonly ILogger<TrendAnalysisService> _logger;

    public TrendAnalysisService(
        IMarketDataRepository repository,
        ILogger<TrendAnalysisService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<TrendLine> CalculateTrendLineAsync(string symbol, string interval, DateTimeOffset startTime, DateTimeOffset endTime, CancellationToken cancellationToken)
    {
        var candles = await _repository.GetCandlesAsync(symbol, interval, startTime, endTime, cancellationToken);

        if (candles.Count < 10)
        {
            throw new InvalidOperationException($"Недостаточно данных для анализа тренда. Доступно свечей: {candles.Count}");
        }

        // Метод линейной регрессии
        return CalculateLinearRegressionTrend(candles);
    }

    public async Task<TrendDirection> AnalyzeTrendDirectionAsync(string symbol, string interval, DateTimeOffset startTime, DateTimeOffset endTime, CancellationToken cancellationToken)
    {
        var candles = await _repository.GetCandlesAsync(symbol, interval, startTime, endTime, cancellationToken);

        if (candles.Count < 5)
            return TrendDirection.Sideways;

        return DetermineTrendDirection(candles);
    }

    public async Task<MultiTimeframeAnalysis> AnalyzeMultipleTimeframesAsync(string symbol, DateTimeOffset endTime, CancellationToken cancellationToken)
    {
        var tasks = new[]
        {
            AnalyzeTimeframe(symbol, "15m", endTime.AddHours(-6), endTime, cancellationToken),
            AnalyzeTimeframe(symbol, "1h", endTime.AddDays(-3), endTime, cancellationToken),
            AnalyzeTimeframe(symbol, "4h", endTime.AddDays(-14), endTime, cancellationToken)
        };

        var results = await Task.WhenAll(tasks);

        return new MultiTimeframeAnalysis
        {
            ShortTerm = results[0],
            MediumTerm = results[1],
            LongTerm = results[2]
        };
    }

    private async Task<TrendDirection> AnalyzeTimeframe(string symbol, string interval,
        DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var candles = await _repository.GetCandlesAsync(symbol, interval, start, end, cancellationToken);
        if (candles.Count < 5)
            return TrendDirection.Sideways;
        return DetermineTrendDirection(candles);
    }

    private TrendLine CalculateLinearRegressionTrend(IReadOnlyList<Candle> candles)
    {
        var points = candles.Select((c, i) => new PointD(i, (double)c.Close)).ToList();

        // Линейная регрессия: y = a + b*x
        var n = points.Count;
        double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
        foreach (var point in points)
        {
            sumX += point.X;
            sumY += point.Y;
            sumXY += point.X * point.Y;
            sumX2 += point.X * point.X;
        }

        var slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX); // b
        var intercept = (sumY - slope * sumX) / n; // a
        var startPrice = intercept + slope * 0;
        var endPrice = intercept + slope * (n - 1);

        // Рассчитываем угол наклона в градусах
        var angleRad = Math.Atan(slope);
        var angleDeg = angleRad * (180.0 / Math.PI);

        // Рассчитываем R² (коэффициент детерминации)
        var rSquared = CalculateRSquared(points, slope, intercept);

        return new TrendLine
        {
            Slope = slope,
            Intercept = intercept,
            StartPrice = (decimal)startPrice,
            EndPrice = (decimal)endPrice,
            AngleDegrees = angleDeg,
            RSquared = rSquared,
            Strength = CalculateTrendStrength(rSquared, angleDeg),
            StartTime = candles.First().OpenTime,
            EndTime = candles.Last().OpenTime
        };
    }

    private TrendStrength CalculateTrendStrength(double rSquared, double angleDeg)
    {
        var absAngle = Math.Abs(angleDeg);

        // Учитываем и R² и угол наклона
        var score = (rSquared * 0.7) + (Math.Min(absAngle / 45.0, 1.0) * 0.3);

        return score switch
        {
            >= 0.9 => TrendStrength.VeryStrong,
            >= 0.7 => TrendStrength.Strong,
            >= 0.5 => TrendStrength.Moderate,
            >= 0.3 => TrendStrength.Weak,
            _ => TrendStrength.VeryWeak
        };
    }

    private double CalculateRSquared(List<PointD> points, double slope, double intercept)
    {
        var meanY = points.Average(p => p.Y);
        double totalSumSquares = 0;
        double residualSumSquares = 0;
        foreach (var point in points)
        {
            totalSumSquares += Math.Pow(point.Y - meanY, 2);
            var predictedY = intercept + slope * point.X;
            residualSumSquares += Math.Pow(point.Y - predictedY, 2);
        }

        if (totalSumSquares == 0)
            return 0;

        return 1.0 - (residualSumSquares / totalSumSquares);
    }

    private TrendDirection DetermineTrendDirection(IReadOnlyList<Candle> candles)
    {
        // 1. Анализ скользящих средних
        var sma20 = CalculateSMA(candles, 20);
        var sma50 = CalculateSMA(candles, 50);

        // 2. Анализ максимумов и минимумов
        var (higherHighs, lowerLows) = AnalyzeHighsAndLows(candles);

        // 3. Анализ линейной регрессии
        var trendLine = CalculateLinearRegressionTrend(candles);

        // Комбинированная оценка
        var score = 0;

        // Скользящие средние
        if (sma20 > sma50) score += 1;
        else if (sma20 < sma50) score -= 1;

        // Максимумы/минимумы
        if (higherHighs) score += 1;
        if (lowerLows) score -= 1;

        // Наклон тренда
        if (trendLine.Slope > 0.001) score += 1;
        else if (trendLine.Slope < -0.001) score -= 1;

        return score switch
        {
            >= 3 => TrendDirection.StrongUp,
            2 or 1 => TrendDirection.Up,
            0 => TrendDirection.Sideways,
            -1 or -2 => TrendDirection.Down,
            <= -3 => TrendDirection.StrongDown
        };
    }

    private (bool HigherHighs, bool LowerLows) AnalyzeHighsAndLows(IReadOnlyList<Candle> candles)
    {
        if (candles.Count < 10)
            return (false, false);

        // Анализируем последние 5 свечей
        var recent = candles.TakeLast(5).ToList();
        var previous = candles.Skip(candles.Count - 10).Take(5).ToList();

        var higherHighs = recent.Average(c => c.High) > previous.Average(c => c.High);
        var lowerLows = recent.Average(c => c.Low) < previous.Average(c => c.Low);

        return (higherHighs, lowerLows);
    }

    private decimal CalculateSMA(IReadOnlyList<Candle> candles, int period)
    {
        if (candles.Count < period)
            return candles.Last().Close;

        return candles.TakeLast(period).Average(c => c.Close);
    }
}

