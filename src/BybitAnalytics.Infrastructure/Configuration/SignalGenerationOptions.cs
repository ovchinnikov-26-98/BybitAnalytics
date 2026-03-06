namespace BybitAnalytics.Infrastructure.Configuration;

/// <summary>
/// Настройки для автоматической генерации сигналов.
/// </summary>
public sealed class SignalGenerationOptions
{
    public const string SectionName = "SignalGeneration";

    /// <summary>
    /// Включить автоматическую генерацию сигналов.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Интервал генерации сигналов в секундах.
    /// По умолчанию: 60 секунд (1 минута).
    /// </summary>
    public int IntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Интервал свечей для анализа (в минутах или строках: "1", "3", "5", "15", "30", "60", "120", "240", "720", "D", "W", "M").
    /// По умолчанию: "60" (1 час).
    /// </summary>
    public string Interval { get; set; } = "60";

    /// <summary>
    /// Количество часов для анализа (lookback period).
    /// По умолчанию: 12 часов.
    /// </summary>
    public int LookbackHours { get; set; } = 12;

    /// <summary>
    /// Ручной список токенов для анализа (опционально).
    /// Если задан, будет использоваться этот список вместо автоматически отобранных токенов.
    /// </summary>
    public List<string>? Symbols { get; set; }

    /// <summary>
    /// Минимальный уровень сигнала для отправки в Telegram (1=Observation, 2=Warning, 3=Entry).
    /// По умолчанию: Warning (отправляются только Warning и Entry сигналы).
    /// </summary>
    public Core.Models.SignalLevel MinSignalLevel { get; set; } = Core.Models.SignalLevel.Warning;
}

