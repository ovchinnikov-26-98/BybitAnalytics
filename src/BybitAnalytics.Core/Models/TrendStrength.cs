namespace BybitAnalytics.Core.Models;

/// <summary>
/// Сила тренда на основе R² и угла наклона.
/// </summary>
public enum TrendStrength
{
    VeryWeak,    // R² < 0.3
    Weak,        // R² 0.3-0.5
    Moderate,    // R² 0.5-0.7
    Strong,      // R² 0.7-0.9
    VeryStrong   // R² > 0.9
}

