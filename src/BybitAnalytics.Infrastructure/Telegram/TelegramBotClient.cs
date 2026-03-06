using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BybitAnalytics.Application.Common;
using BybitAnalytics.Application.Notifications;
using BybitAnalytics.Core.Models;
using BybitAnalytics.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.Telegram;

/// <summary>
/// Клиент для отправки уведомлений в Telegram через Bot API.
/// </summary>
public sealed class TelegramBotClient : ITelegramNotifier
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly TelegramOptions _options;
    private readonly ILogger<TelegramBotClient> _logger;
    
    // Rate limiting
    private readonly Queue<DateTime> _messageTimestamps = new();
    private readonly SemaphoreSlim _rateLimitSemaphore = new(1, 1);
    private DateTime? _blockedUntil;

    public TelegramBotClient(
        HttpClient httpClient,
        IOptions<TelegramOptions> options,
        ILogger<TelegramBotClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        
        // Логируем состояние при инициализации
        if (!_options.Enabled)
        {
            _logger.LogInformation("Telegram уведомления отключены в настройках");
        }
        else
        {
            _logger.LogInformation(
                "Telegram бот инициализирован. Лимит: {MaxPerMinute} сообщений/минуту, группировка: {GroupSignals}",
                _options.MaxMessagesPerMinute,
                _options.GroupSignals);
        }
    }

    public async Task<bool> SendSignalNotificationAsync(PumpSignal signal, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Telegram уведомления отключены в настройках");
            return false;
        }

        // Отправляем только Entry сигналы (наивысший уровень)
        if (signal.Level != SignalLevel.Entry)
        {
            _logger.LogDebug("Сигнал {SignalId} уровня {Level} не отправляется (отправляются только Entry сигналы)",
                signal.Id, signal.Level);
            return false;
        }

        // Проверяем rate limit
        await WaitForRateLimitAsync(cancellationToken);

        try
        {
            var message = FormatSignalMessage(signal);
            var request = new TelegramSendMessageRequest
            {
                ChatId = _options.ChatId,
                Text = message,
                ParseMode = "HTML",
                DisableWebPagePreview = true
            };

            var url = $"https://api.telegram.org/bot{_options.BotToken}/sendMessage";

            _logger.LogDebug("Отправка Telegram сообщения для сигнала {SignalId}", signal.Id);

            using var response = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                RecordMessageSent();
                _logger.LogInformation(
                    "✅ Telegram уведомление отправлено для {Symbol} ({Level}, {Direction})",
                    signal.Symbol,
                    signal.Level,
                    signal.MetricsJson != null ? DetermineSignalDirection(signal).Direction : "UNKNOWN");
                return true;
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                await HandleRateLimitErrorAsync(response, cancellationToken);
                return false;
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "⚠️ Ошибка Telegram API для сигнала {SignalId}: {StatusCode} - {Error}",
                    signal.Id,
                    response.StatusCode,
                    errorContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Ошибка при отправке Telegram уведомления для сигнала {SignalId} ({Symbol})",
                signal.Id,
                signal.Symbol);
            return false;
        }
    }

    public async Task<int> SendSignalNotificationsAsync(IReadOnlyList<PumpSignal> signals, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || signals.Count == 0)
        {
            return 0;
        }

        var filteredSignals = signals
            .Where(s => s.Level >= _options.MinSignalLevel)
            .ToList();

        if (filteredSignals.Count == 0)
        {
            _logger.LogDebug("Нет сигналов, соответствующих минимальному уровню {MinLevel}", _options.MinSignalLevel);
            return 0;
        }

        _logger.LogInformation("📤 Начинаем отправку {Count} Telegram уведомлений", filteredSignals.Count);

        var tasks = filteredSignals.Select(signal => SendSignalNotificationAsync(signal, cancellationToken));
        var results = await Task.WhenAll(tasks);

        var successCount = results.Count(r => r);

        _logger.LogInformation(
            "📨 Результат отправки: {SuccessCount}/{TotalCount} успешно",
            successCount,
            filteredSignals.Count);

        return successCount;
    }

    public async Task<bool> SendMessageAsync(string message, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Telegram уведомления отключены в настройках");
            return false;
        }

        // Проверяем rate limit
        await WaitForRateLimitAsync(cancellationToken);

        try
        {
            var request = new TelegramSendMessageRequest
            {
                ChatId = _options.ChatId,
                Text = message,
                ParseMode = "HTML",
                DisableWebPagePreview = true
            };

            var url = $"https://api.telegram.org/bot{_options.BotToken}/sendMessage";

            _logger.LogDebug("Отправка произвольного сообщения в Telegram");

            using var response = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                RecordMessageSent();
                _logger.LogInformation("✅ Telegram сообщение отправлено");
                return true;
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                await HandleRateLimitErrorAsync(response, cancellationToken);
                // После обработки блокировки, ждем и пытаемся отправить снова (только один раз)
                await WaitForRateLimitAsync(cancellationToken);
                
                // Повторная попытка отправки
                _logger.LogInformation("🔄 Повторная попытка отправки сообщения после снятия блокировки");
                using var retryResponse = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions, cancellationToken);
                
                if (retryResponse.IsSuccessStatusCode)
                {
                    RecordMessageSent();
                    _logger.LogInformation("✅ Telegram сообщение отправлено после повторной попытки");
                    return true;
                }
                else
                {
                    var retryErrorContent = await retryResponse.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogWarning(
                        "⚠️ Повторная попытка отправки также не удалась: {StatusCode} - {Error}",
                        retryResponse.StatusCode,
                        retryErrorContent);
                    return false;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "⚠️ Ошибка Telegram API: {StatusCode} - {Error}",
                    response.StatusCode,
                    errorContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Ошибка при отправке Telegram сообщения");
            return false;
        }
    }

    /// <summary>
    /// Отправляет групповое сообщение с несколькими сигналами.
    /// </summary>
    public async Task<bool> SendGroupedSignalsAsync(
        IReadOnlyList<PumpSignal> signals, 
        string title,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || signals.Count == 0)
        {
            return false;
        }

        await WaitForRateLimitAsync(cancellationToken);

        try
        {
            var message = FormatGroupedSignalsMessage(signals, title);
            var request = new TelegramSendMessageRequest
            {
                ChatId = _options.ChatId,
                Text = message,
                ParseMode = "HTML",
                DisableWebPagePreview = true
            };

            var url = $"https://api.telegram.org/bot{_options.BotToken}/sendMessage";

            _logger.LogDebug("Отправка группового сообщения с {Count} сигналами", signals.Count);

            using var response = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                RecordMessageSent();
                _logger.LogInformation("✅ Групповое сообщение с {Count} сигналами отправлено", signals.Count);
                return true;
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                await HandleRateLimitErrorAsync(response, cancellationToken);
                // После обработки блокировки, ждем и пытаемся отправить снова (только один раз)
                await WaitForRateLimitAsync(cancellationToken);
                
                // Повторная попытка отправки
                _logger.LogInformation("🔄 Повторная попытка отправки группового сообщения после снятия блокировки");
                using var retryResponse = await _httpClient.PostAsJsonAsync(url, request, SerializerOptions, cancellationToken);
                
                if (retryResponse.IsSuccessStatusCode)
                {
                    RecordMessageSent();
                    _logger.LogInformation("✅ Групповое сообщение с {Count} сигналами отправлено после повторной попытки", signals.Count);
                    return true;
                }
                else
                {
                    var retryErrorContent = await retryResponse.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogWarning(
                        "⚠️ Повторная попытка отправки группового сообщения также не удалась: {StatusCode} - {Error}",
                        retryResponse.StatusCode,
                        retryErrorContent);
                    return false;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "⚠️ Ошибка Telegram API при отправке группового сообщения: {StatusCode} - {Error}",
                    response.StatusCode,
                    errorContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Ошибка при отправке группового сообщения");
            return false;
        }
    }

    /// <summary>
    /// Ожидает, пока не будет доступна отправка сообщения (rate limiting).
    /// </summary>
    private async Task WaitForRateLimitAsync(CancellationToken cancellationToken)
    {
        await _rateLimitSemaphore.WaitAsync(cancellationToken);
        try
        {
            // Проверяем блокировку от предыдущих 429 ошибок
            if (_blockedUntil.HasValue)
            {
                if (_blockedUntil.Value > DateTime.UtcNow)
                {
                    var waitTime = _blockedUntil.Value - DateTime.UtcNow;
                    // Ограничиваем максимальное время ожидания до 1 часа (на случай старых блокировок)
                    if (waitTime > TimeSpan.FromHours(1))
                    {
                        _logger.LogWarning(
                            "⚠️ Обнаружена устаревшая блокировка (более 1 часа). Сбрасываем блокировку.");
                        _blockedUntil = null;
                    }
                    else
                    {
                        _logger.LogWarning(
                            "⏳ Бот заблокирован Telegram до {BlockedUntil} UTC ({BlockedUntilLocal} МСК). Ожидание {WaitSeconds:F0} секунд...",
                            _blockedUntil.Value,
                            _blockedUntil.Value.AddHours(3), // Примерное время МСК
                            waitTime.TotalSeconds);
                        await Task.Delay(waitTime, cancellationToken);
                        _blockedUntil = null;
                        _logger.LogInformation("✅ Блокировка снята. Можно отправлять сообщения.");
                    }
                }
                else
                {
                    // Блокировка истекла, сбрасываем
                    _logger.LogDebug("Блокировка истекла. Сбрасываем.");
                    _blockedUntil = null;
                }
            }

            // Очищаем старые записи (старше 1 минуты)
            var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
            while (_messageTimestamps.Count > 0 && _messageTimestamps.Peek() < oneMinuteAgo)
            {
                _messageTimestamps.Dequeue();
            }

            // Проверяем лимит сообщений в минуту
            var maxPerMinute = _options.MaxMessagesPerMinute;
            if (_messageTimestamps.Count >= maxPerMinute)
            {
                var oldestTimestamp = _messageTimestamps.Peek();
                var waitUntil = oldestTimestamp.AddMinutes(1);
                var waitTime = waitUntil - DateTime.UtcNow;
                
                if (waitTime > TimeSpan.Zero)
                {
                    _logger.LogDebug(
                        "⏳ Rate limit: отправлено {Count}/{Max} сообщений. Ожидание {WaitSeconds} секунд...",
                        _messageTimestamps.Count,
                        maxPerMinute,
                        waitTime.TotalSeconds);
                    await Task.Delay(waitTime, cancellationToken);
                    
                    // Очищаем старые записи после ожидания
                    while (_messageTimestamps.Count > 0 && _messageTimestamps.Peek() < DateTime.UtcNow.AddMinutes(-1))
                    {
                        _messageTimestamps.Dequeue();
                    }
                }
            }
        }
        finally
        {
            _rateLimitSemaphore.Release();
        }
    }

    /// <summary>
    /// Записывает отправку сообщения для rate limiting.
    /// </summary>
    private void RecordMessageSent()
    {
        _rateLimitSemaphore.Wait();
        try
        {
            _messageTimestamps.Enqueue(DateTime.UtcNow);
        }
        finally
        {
            _rateLimitSemaphore.Release();
        }
    }

    /// <summary>
    /// Обрабатывает ошибку 429 TooManyRequests от Telegram API.
    /// </summary>
    private async Task HandleRateLimitErrorAsync(
        System.Net.Http.HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var errorJson = JsonSerializer.Deserialize<JsonElement>(errorContent);
            
            int? retryAfter = null;
            if (errorJson.TryGetProperty("parameters", out var parameters) &&
                parameters.TryGetProperty("retry_after", out var retryAfterElement))
            {
                retryAfter = retryAfterElement.GetInt32();
            }

            await _rateLimitSemaphore.WaitAsync(cancellationToken);
            try
            {
                if (retryAfter.HasValue)
                {
                    _blockedUntil = DateTime.UtcNow.AddSeconds(retryAfter.Value);
                    _logger.LogWarning(
                        "🚫 Telegram API заблокировал бота на {RetryAfter} секунд до {BlockedUntil}. " +
                        "Все сообщения будут отложены.",
                        retryAfter.Value,
                        _blockedUntil.Value);
                }
                else
                {
                    // Если retry_after не указан, используем безопасное значение
                    _blockedUntil = DateTime.UtcNow.AddMinutes(1);
                    _logger.LogWarning(
                        "🚫 Telegram API вернул 429 без retry_after. Блокировка на 1 минуту.");
                }
            }
            finally
            {
                _rateLimitSemaphore.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обработке rate limit ошибки");
        }
    }

    /// <summary>
    /// Форматирует групповое сообщение с несколькими сигналами.
    /// </summary>
    private string FormatGroupedSignalsMessage(IReadOnlyList<PumpSignal> signals, string title)
    {
        var signalsList = new List<string>();
        
        foreach (var signal in signals.Take(_options.MaxSignalsPerGroup))
        {
            var levelEmoji = signal.Level switch
            {
                SignalLevel.Observation => "🔍",
                SignalLevel.Warning => "⚠️",
                SignalLevel.Entry => "🚨",
                _ => "📊"
            };

            var levelName = signal.Level switch
            {
                SignalLevel.Observation => "НАБЛЮДЕНИЕ",
                SignalLevel.Warning => "ПРЕДУПРЕЖДЕНИЕ",
                SignalLevel.Entry => "ТОЧКА ВХОДА",
                _ => "СИГНАЛ"
            };

            var directionInfo = DetermineSignalDirection(signal);
            
            signalsList.Add($"""
                {levelEmoji} <b>{signal.Symbol}</b> - {levelName}
                📈 {directionInfo.Emoji} {directionInfo.Direction}
                🎯 {signal.RuleName} | 💪 {signal.Confidence:F1}%
                💡 {signal.Reason}
                """);
        }

        var moreCount = signals.Count - _options.MaxSignalsPerGroup;
        var moreText = moreCount > 0 ? $"\n\n<i>... и ещё {moreCount} сигналов (показаны первые {_options.MaxSignalsPerGroup})</i>" : "";

        return $"""
            {title}
            
            {string.Join("\n\n", signalsList)}
            
            {moreText}
            
            <i>⚠️ Торговля связана с рисками. Проведите собственный анализ.</i>
            """;
    }

    /// <summary>
    /// Форматирует сообщение о сигнале для Telegram.
    /// </summary>
    private string FormatSignalMessage(PumpSignal signal)
    {
        var directionInfo = DetermineSignalDirection(signal);

        var levelEmoji = signal.Level switch
        {
            SignalLevel.Observation => "🔍",
            SignalLevel.Warning => "⚠️",
            SignalLevel.Entry => "🚨",
            _ => "📊"
        };

        var levelName = signal.Level switch
        {
            SignalLevel.Observation => "НАБЛЮДЕНИЕ",
            SignalLevel.Warning => "ПРЕДУПРЕЖДЕНИЕ",
            SignalLevel.Entry => "ТОЧКА ВХОДА",
            _ => "СИГНАЛ"
        };

        var confirmedEmoji = signal.IsConfirmed == true ? "✅" : "";
        var confirmedText = signal.IsConfirmed == true ? " (ПОДТВЕРЖДЁН)" : "";

        // Форматируем дополнительные метрики
        var metricsText = FormatAdditionalMetrics(signal, directionInfo);

        // Создаем рекомендацию по позиции
        var positionRecommendation = FormatPositionRecommendation(signal, directionInfo);

        // Создаем ссылку на дашборд
        var dashboardLink = "";
        if (!string.IsNullOrWhiteSpace(_options.DashboardBaseUrl))
        {
            var dashboardUrl = $"{_options.DashboardBaseUrl.TrimEnd('/')}/?symbol={Uri.EscapeDataString(signal.Symbol)}&startTime={signal.DetectedAtUtc:yyyy-MM-ddTHH:mm:ss}&endTime={signal.DetectedAtUtc.AddHours(12):yyyy-MM-ddTHH:mm:ss}";
            dashboardLink = $"\n\n<a href=\"{dashboardUrl}\">📊 Детальный анализ на дашборде</a>";
        }

        var message = $"""
            {levelEmoji} <b>{levelName}</b>{confirmedText} {confirmedEmoji}

            💰 <b>Токен:</b> <code>{signal.Symbol}</code>
            📈 <b>Направление:</b> {directionInfo.Emoji} <b>{directionInfo.Direction}</b>
            🎯 <b>Правило:</b> {signal.RuleName}
            💪 <b>Уверенность:</b> <b>{signal.Confidence:F1}%</b>

            {positionRecommendation}

            📊 <b>Детали сигнала:</b>
            {signal.Reason}

            {metricsText}

            ⏰ <b>Время обнаружения:</b> {MoscowTime.Convert(signal.DetectedAtUtc):dd.MM.yyyy HH:mm:ss} МСК
            📅 <b>Начало периода:</b> {MoscowTime.Convert(signal.StartTimeUtc):dd.MM.yyyy HH:mm:ss} МСК
            🔍 <b>ID сигнала:</b> <code>{signal.Id}</code>{dashboardLink}

            <i>⚠️ Торговля связана с рисками. Проведите собственный анализ.</i>
            """;

        return message;
    }

    /// <summary>
    /// Информация о направлении сигнала.
    /// </summary>
    private sealed record DirectionInfo(string Direction, string Emoji, string Reason);

    /// <summary>
    /// Упрощенное и надежное определение направления сигнала.
    /// </summary>
    private DirectionInfo DetermineSignalDirection(PumpSignal signal)
    {
        // Базовое направление по правилу
        var baseDirection = GetBaseDirection(signal.RuleName);
        
        if (string.IsNullOrWhiteSpace(signal.MetricsJson))
            return baseDirection;

        try
        {
            var metrics = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(signal.MetricsJson);
            if (metrics == null) return baseDirection;

            // ПРОСТАЯ И ЯСНАЯ ЛОГИКА:

            // 1. Проверяем явное направление из метрик
            if (metrics.TryGetValue("Direction", out var directionElem) &&
                directionElem.ValueKind == JsonValueKind.String)
            {
                var direction = directionElem.GetString();
                if (!string.IsNullOrEmpty(direction))
                {
                    return direction.ToUpper() switch
                    {
                        "LONG" or "BUY" => new DirectionInfo("LONG", "📈", "Сигнал на покупку"),
                        "SHORT" or "SELL" => new DirectionInfo("SHORT", "📉", "Сигнал на продажу"),
                        _ => baseDirection
                    };
                }
            }

            // 2. Анализируем PriceVelocity
            if (metrics.TryGetValue("PriceVelocity", out var velocity) &&
                velocity.ValueKind == JsonValueKind.Number)
            {
                var velocityValue = velocity.GetDecimal();
                if (velocityValue > 2.0m)
                    return new DirectionInfo("LONG", "🚀", $"Импульс роста: {velocityValue:F2}%");
                else if (velocityValue < -2.0m)
                    return new DirectionInfo("SHORT", "🔻", $"Импульс падения: {velocityValue:F2}%");
            }

            // 3. Анализируем Bid/Ask асимметрию
            if (metrics.TryGetValue("BidAskAsymmetry", out var asymmetry) &&
                asymmetry.ValueKind == JsonValueKind.Number)
            {
                var asymValue = asymmetry.GetDecimal();
                if (asymValue > 1.5m)
                    return new DirectionInfo("LONG", "📈", $"Преобладание покупателей: {asymValue:F2}x");
                else if (asymValue < 0.67m) // 1/1.5 ≈ 0.67
                    return new DirectionInfo("SHORT", "📉", $"Преобладание продавцов: {asymValue:F2}x");
            }

            return baseDirection;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка определения направления сигнала {SignalId}", signal.Id);
            return baseDirection;
        }
    }

    /// <summary>
    /// Получает базовое направление для правила.
    /// </summary>
    private DirectionInfo GetBaseDirection(string ruleName)
    {
        // ЯВНО указываем ожидаемое направление для каждого правила
        return ruleName switch
        {
            "WhaleAccumulation" => new DirectionInfo("LONG", "🐋", "Накопление китами"),
            "PriceVelocitySpike" => new DirectionInfo("LONG", "🚀", "Импульс цены"),
            "VolumeDivergence" => new DirectionInfo("LONG", "📊", "Дивергенция объема"),
            "LiquiditySqueeze" => new DirectionInfo("LONG", "💧", "Сжатие ликвидности"),
            "OrderBookImbalance" => new DirectionInfo("LONG", "⚖️", "Дисбаланс стакана"),
            _ => new DirectionInfo("LONG", "📈", "Сигнал на покупку")
        };
    }

    /// <summary>
    /// Форматирует рекомендацию по позиции.
    /// </summary>
    private string FormatPositionRecommendation(PumpSignal signal, DirectionInfo directionInfo)
    {
        var baseRecommendation = directionInfo.Direction switch
        {
            "LONG" => "🟢 <b>РЕКОМЕНДАЦИЯ: ПОКУПКА (LONG)</b>",
            "SHORT" => "🔴 <b>РЕКОМЕНДАЦИЯ: ПРОДАЖА (SHORT)</b>",
            _ => "🟡 <b>РЕКОМЕНДАЦИЯ: НАБЛЮДЕНИЕ</b>"
        };

        var riskLevel = signal.Confidence switch
        {
            >= 80 => "🟢 НИЗКИЙ РИСК",
            >= 60 => "🟡 СРЕДНИЙ РИСК",
            _ => "🔴 ВЫСОКИЙ РИСК"
        };

        var positionSize = signal.Level switch
        {
            SignalLevel.Entry when signal.Confidence >= 70 => "2-3% от депозита",
            SignalLevel.Entry => "1-2% от депозита",
            SignalLevel.Warning => "0.5-1% от депозита (тестово)",
            _ => "Только наблюдение"
        };

        return $"""
            {baseRecommendation}
            🎯 <b>Размер позиции:</b> {positionSize}
            📉 <b>Уровень риска:</b> {riskLevel}
            💡 <b>Обоснование:</b> {directionInfo.Reason}
            """;
    }

    /// <summary>
    /// Форматирует дополнительные метрики.
    /// </summary>
    private string FormatAdditionalMetrics(PumpSignal signal, DirectionInfo directionInfo)
    {
        if (string.IsNullOrWhiteSpace(signal.MetricsJson))
            return "";

        try
        {
            var metrics = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(signal.MetricsJson);
            if (metrics == null) return "";

            var metricsText = new List<string>();

            // Velocity метрики
            if (metrics.TryGetValue("PriceVelocity", out var velocity) &&
                velocity.ValueKind == JsonValueKind.Number)
            {
                var velocityValue = velocity.GetDecimal();
                var trend = velocityValue > 0 ? "📈 Рост" : "📉 Падение";
                metricsText.Add($"📊 <b>Скорость цены:</b> {velocityValue:F4}% ({trend})");
            }

            // Volume метрики
            if (metrics.TryGetValue("VolumeToAvgRatio", out var volumeRatio) &&
                volumeRatio.ValueKind == JsonValueKind.Number)
            {
                var ratio = volumeRatio.GetDecimal();
                var level = ratio > 3 ? "🚀 Взрывной" : ratio > 2 ? "Высокий" : "Умеренный";
                metricsText.Add($"📈 <b>Объем vs Средний:</b> x{ratio:F1} ({level})");
            }

            // Liquidity метрики
            if (metrics.TryGetValue("BidAskAsymmetry", out var asymmetry) &&
                asymmetry.ValueKind == JsonValueKind.Number)
            {
                var asymValue = asymmetry.GetDecimal();
                var side = asymValue > 1 ? "Покупатели" : "Продавцы";
                metricsText.Add($"⚖️ <b>Баланс сил:</b> {asymValue:F2} ({side})");
            }

            // Drain метрики
            if (metrics.TryGetValue("BidDrainSpeedPercentPerMinute", out var bidDrain) &&
                bidDrain.ValueKind == JsonValueKind.Number)
            {
                var drain = bidDrain.GetDecimal();
                if (Math.Abs(drain) > 0.1m)
                {
                    var type = drain < 0 ? "📉 Истощение" : "📈 Пополнение";
                    metricsText.Add($"💧 <b>Bid ликвидность:</b> {drain:F2}%/мин ({type})");
                }
            }

            return string.Join("\n", metricsText);
        }
        catch
        {
            return "";
        }
    }

    private sealed record TelegramSendMessageRequest
    {
        [JsonPropertyName("chat_id")]
        public string ChatId { get; init; } = string.Empty;

        [JsonPropertyName("text")]
        public string Text { get; init; } = string.Empty;

        [JsonPropertyName("parse_mode")]
        public string? ParseMode { get; init; }

        [JsonPropertyName("disable_web_page_preview")]
        public bool? DisableWebPagePreview { get; init; }
    }
}
