namespace BybitAnalytics.Core.Models;

/// <summary>
/// Метрики скорости изменения (velocity) цены и объёма.
/// </summary>
public class VelocityMetrics
{
    public Guid Id { get; set; }

    /// <summary>
    /// Символ инструмента (например, BTCUSDT).
    /// </summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// Интервал свечей (например, "60" для 1 часа).
    /// </summary>
    public string Interval { get; set; } = string.Empty;

    /// <summary>
    /// Время открытия свечи (UTC).
    /// </summary>
    public DateTimeOffset OpenTime { get; set; }

    /// <summary>
    /// ID связанной свечи.
    /// </summary>
    public Guid CandleId { get; set; }

    public Candle? Candle { get; set; }

    /// <summary>
    /// Скорость изменения цены (первая производная, dP/dt).
    /// Выражается в процентах изменения за период свечи.
    /// </summary>
    public decimal PriceVelocity { get; set; }

    /// <summary>
    /// Ускорение изменения цены (вторая производная, d²P/dt²).
    /// Показывает, ускоряется или замедляется рост цены.
    /// Положительное значение = ускорение роста, отрицательное = замедление.
    /// </summary>
    public decimal PriceAcceleration { get; set; }

    /// <summary>
    /// Скорость изменения объёма (первая производная, dV/dt).
    /// Выражается в процентах изменения за период свечи относительно предыдущей свечи.
    /// </summary>
    public decimal VolumeVelocity { get; set; }

    /// <summary>
    /// Ускорение изменения объёма (вторая производная, d²V/dt²).
    /// Показывает, ускоряется или замедляется рост объёма.
    /// Положительное значение = ускорение роста объёма, отрицательное = замедление.
    /// </summary>
    public decimal VolumeAcceleration { get; set; }

    /// <summary>
    /// Время создания записи (UTC).
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; set; }
}

