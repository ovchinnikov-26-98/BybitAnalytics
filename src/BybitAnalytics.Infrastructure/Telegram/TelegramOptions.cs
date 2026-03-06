namespace BybitAnalytics.Infrastructure.Telegram;

/// <summary>
/// Настройки для Telegram Bot API.
/// </summary>
public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    /// <summary>
    /// Токен бота, полученный от @BotFather.
    /// </summary>
    public string BotToken { get; set; } = string.Empty;

    /// <summary>
    /// Chat ID для отправки уведомлений (личный чат или группа).
    /// </summary>
    public string ChatId { get; set; } = string.Empty;

    /// <summary>
    /// Включить отправку уведомлений.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Минимальный уровень сигнала для отправки уведомления.
    /// По умолчанию Warning (отправляются Warning и Entry сигналы).
    /// </summary>
    public Core.Models.SignalLevel MinSignalLevel { get; set; } = Core.Models.SignalLevel.Warning;

    /// <summary>
    /// Базовый URL дашборда для ссылок в уведомлениях.
    /// Например: "https://your-domain.com" или "http://localhost:5036"
    /// </summary>
    public string DashboardBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Максимальное количество сообщений в минуту для предотвращения rate limiting.
    /// По умолчанию: 15 сообщений/минуту (безопасный лимит для личных чатов).
    /// </summary>
    public int MaxMessagesPerMinute { get; set; } = 15;

    /// <summary>
    /// Группировать сигналы в одно сообщение.
    /// Если true, несколько сигналов для одного токена будут объединены в одно сообщение.
    /// </summary>
    public bool GroupSignals { get; set; } = true;

    /// <summary>
    /// Группировать сигналы уровня Warning отдельно от Entry.
    /// Если true, Warning сигналы будут отправляться отдельным сводным сообщением.
    /// </summary>
    public bool GroupWarningSignals { get; set; } = true;

    /// <summary>
    /// Максимальное количество сигналов в одном групповом сообщении.
    /// </summary>
    public int MaxSignalsPerGroup { get; set; } = 10;
}

