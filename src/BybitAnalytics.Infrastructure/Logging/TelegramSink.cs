using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog.Events;
using Serilog.Formatting.Display;
using Serilog.Sinks.PeriodicBatching;

namespace BybitAnalytics.Infrastructure.Logging;

/// <summary>
/// Serilog sink для отправки ошибок в Telegram.
/// Использует батчинг для избежания спама и превышения rate limits.
/// </summary>
public sealed class TelegramSink : PeriodicBatchingSink
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly string _botToken;
    private readonly string _chatId;
    private readonly LogEventLevel _minimumLevel;
    private readonly MessageTemplateTextFormatter _formatter;
    private readonly int _maxMessageLength;

    public TelegramSink(
        string botToken,
        string chatId,
        LogEventLevel minimumLevel,
        int batchSizeLimit = 10,
        TimeSpan? period = null,
        int maxMessageLength = 4000)
        : base(batchSizeLimit, period ?? TimeSpan.FromSeconds(5))
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _botToken = botToken;
        _chatId = chatId;
        _minimumLevel = minimumLevel;
        _maxMessageLength = maxMessageLength;

        // Формат сообщения: [Уровень] Время | Источник | Сообщение
        var template = "[{Level}] {Timestamp:yyyy-MM-dd HH:mm:ss} | {SourceContext} | {Message:lj}{NewLine}{Exception}";
        _formatter = new MessageTemplateTextFormatter(template);
    }

    protected override async Task EmitBatchAsync(IEnumerable<LogEvent> events)
    {
        var logEvents = events
            .Where(e => e.Level >= _minimumLevel)
            .OrderByDescending(e => e.Level) // Сначала самые критичные
            .ToList();

        if (logEvents.Count == 0)
        {
            return;
        }

        try
        {
            // Если одна ошибка - отправляем подробно
            if (logEvents.Count == 1)
            {
                await SendSingleLogEventAsync(logEvents[0]);
            }
            else
            {
                // Если несколько - отправляем сводку
                await SendBatchSummaryAsync(logEvents);
            }
        }
        catch (Exception ex)
        {
            // Логируем ошибку отправки, но не выбрасываем исключение, чтобы не ломать приложение
            System.Diagnostics.Debug.WriteLine($"Ошибка отправки логов в Telegram: {ex.Message}");
        }
    }

    private async Task SendSingleLogEventAsync(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        _formatter.Format(logEvent, writer);
        var message = writer.ToString();

        // Обрезаем сообщение, если слишком длинное
        if (message.Length > _maxMessageLength)
        {
            message = message.Substring(0, _maxMessageLength - 100) + "\n\n... (сообщение обрезано)";
        }

        // Экранируем HTML для Telegram
        message = EscapeHtml(message);

        // Добавляем эмодзи в зависимости от уровня
        var emoji = logEvent.Level switch
        {
            LogEventLevel.Fatal => "💀",
            LogEventLevel.Error => "🚨",
            LogEventLevel.Warning => "⚠️",
            LogEventLevel.Information => "ℹ️",
            _ => "📝"
        };

        var formattedMessage = $"<b>{emoji} {GetLevelName(logEvent.Level)}</b>\n\n<pre>{message}</pre>";

        await SendMessageAsync(formattedMessage);
    }

    private async Task SendBatchSummaryAsync(List<LogEvent> logEvents)
    {
        var fatalCount = logEvents.Count(e => e.Level == LogEventLevel.Fatal);
        var errorCount = logEvents.Count(e => e.Level == LogEventLevel.Error);
        var warningCount = logEvents.Count(e => e.Level == LogEventLevel.Warning);

        var summary = $"🚨 <b>Обнаружено {logEvents.Count} ошибок/предупреждений:</b>\n\n";
        
        if (fatalCount > 0)
        {
            summary += $"💀 Fatal: {fatalCount}\n";
        }
        if (errorCount > 0)
        {
            summary += $"🚨 Error: {errorCount}\n";
        }
        if (warningCount > 0)
        {
            summary += $"⚠️ Warning: {warningCount}\n";
        }

        summary += "\n<b>Последняя ошибка:</b>\n";

        // Берем последнюю (самую критичную) ошибку для деталей
        var latestError = logEvents.First();
        using var writer = new StringWriter();
        _formatter.Format(latestError, writer);
        var errorMessage = writer.ToString();

        if (errorMessage.Length > 1000)
        {
            errorMessage = errorMessage.Substring(0, 1000) + "\n\n... (сообщение обрезано)";
        }

        summary += $"<pre>{EscapeHtml(errorMessage)}</pre>";

        if (logEvents.Count > 1)
        {
            summary += $"\n\n<i>И ещё {logEvents.Count - 1} ошибок. Проверьте логи.</i>";
        }

        await SendMessageAsync(summary);
    }

    private async Task SendMessageAsync(string text)
    {
        var request = new TelegramSendMessageRequest
        {
            ChatId = _chatId,
            Text = text,
            ParseMode = "HTML"
        };

        var url = $"https://api.telegram.org/bot{_botToken}/sendMessage";
        using var response = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            System.Diagnostics.Debug.WriteLine($"Не удалось отправить лог в Telegram: {response.StatusCode} - {errorContent}");
        }
    }

    private static string EscapeHtml(string text)
    {
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    private static string GetLevelName(LogEventLevel level)
    {
        return level switch
        {
            LogEventLevel.Fatal => "КРИТИЧЕСКАЯ ОШИБКА",
            LogEventLevel.Error => "ОШИБКА",
            LogEventLevel.Warning => "ПРЕДУПРЕЖДЕНИЕ",
            LogEventLevel.Information => "ИНФОРМАЦИЯ",
            _ => level.ToString().ToUpperInvariant()
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _httpClient?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record TelegramSendMessageRequest
    {
        [JsonPropertyName("chat_id")]
        public string ChatId { get; init; } = string.Empty;

        [JsonPropertyName("text")]
        public string Text { get; init; } = string.Empty;

        [JsonPropertyName("parse_mode")]
        public string? ParseMode { get; init; }
    }
}

