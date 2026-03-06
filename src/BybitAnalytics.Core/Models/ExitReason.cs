namespace BybitAnalytics.Core.Models;

/// <summary>
/// Причина выхода из позиции.
/// </summary>
public enum ExitReason
{
    TrendBreakdown,     // Тренд сломан
    SupportResistance,  // Достигнут ключевой уровень
    TargetReached,      // Достигнут тейк-профит
    StopLoss,           // Сработал стоп-лосс
    TimeBased,          // Временной выход
    VolumeSpike,        // Аномальный объем
    CorrelationBreak    // Нарушение корреляции
}

