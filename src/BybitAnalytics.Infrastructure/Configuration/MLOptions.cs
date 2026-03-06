namespace BybitAnalytics.Infrastructure.Configuration;

/// <summary>
/// Настройки для ML модели предсказания успешности сигналов.
/// </summary>
public sealed class MLOptions
{
    public const string SectionName = "ML";

    /// <summary>
    /// Включена ли ML фильтрация сигналов.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Путь к файлу модели.
    /// </summary>
    public string ModelPath { get; set; } = "models/signal_prediction_model.zip";

    /// <summary>
    /// Минимальный порог уверенности ML для одобрения сигнала (0.0 - 1.0).
    /// </summary>
    public float MinConfidenceThreshold { get; set; } = 0.6f;

    /// <summary>
    /// Автоматически загружать модель при старте приложения.
    /// </summary>
    public bool AutoLoadOnStartup { get; set; } = true;

    /// <summary>
    /// Использовать ML фильтрацию сигналов.
    /// </summary>
    public bool UseMLFiltering { get; set; } = true;
}

