namespace BybitAnalytics.Core.Models;

/// <summary>
/// Линия тренда, рассчитанная методом линейной регрессии.
/// </summary>
public sealed record TrendLine
{
    public double Slope { get; init; }          // Наклон линии
    public double Intercept { get; init; }      // Пересечение с осью Y
    public decimal StartPrice { get; init; }    // Цена в начале периода
    public decimal EndPrice { get; init; }      // Цена в конце периода
    public double AngleDegrees { get; init; }   // Угол наклона в градусах
    public double RSquared { get; init; }       // Коэффициент детерминации R²
    public TrendStrength Strength { get; init; } // Сила тренда
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }

    public decimal GetPriceAt(int index) => (decimal)(Intercept + Slope * index);
    public bool IsUpTrend => Slope > 0;
    public bool IsDownTrend => Slope < 0;
}

