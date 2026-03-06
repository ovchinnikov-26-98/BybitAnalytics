namespace BybitAnalytics.Core.Models;

/// <summary>
/// Сила разворота тренда.
/// </summary>
public enum TrendBreakdownStrength
{
    None = 0,
    Weak = 1,      // Возможный разворот
    Moderate = 2,  // Вероятный разворот  
    Strong = 3,    // Сильный разворот
    VeryStrong = 4 // Очень сильный разворот
}

