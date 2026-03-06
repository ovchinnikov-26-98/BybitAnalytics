using System.Collections.Concurrent;
using BybitAnalytics.Application.Notifications;
using BybitAnalytics.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.Telegram;

/// <summary>
/// Сервис для отправки уведомлений о сигналах через Telegram.
/// </summary>
public sealed class TelegramNotifier : ITelegramNotifier
{
    private readonly TelegramBotClient _telegramClient;
    private readonly TelegramOptions _options;
    private readonly ILogger<TelegramNotifier> _logger;
    
    // Улучшенный кэш: храним ID последних отправленных сигналов
    // Ключ: (Symbol, RuleName) -> Значение: ID последнего отправленного сигнала
    private readonly ConcurrentDictionary<string, Guid> _lastSentSignalIds = new();
    
    // Временные метки последних отправок для cooldown периода
    private readonly ConcurrentDictionary<string, DateTime> _signalTimestamps = new();
    
    // Защита от спама: не отправляем повторно тот же сигнал для того же токена в течение этого времени
    private static readonly TimeSpan SignalCooldown = TimeSpan.FromMinutes(30);
    
    // Время жизни кэша (чтобы не хранить старые данные бесконечно)
    private static readonly TimeSpan CacheExpiry = TimeSpan.FromHours(24);

    public TelegramNotifier(
        TelegramBotClient telegramClient,
        IOptions<TelegramOptions> options,
        ILogger<TelegramNotifier> logger)
    {
        _telegramClient = telegramClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Отправляет уведомление о сигнале в Telegram.
    /// </summary>
    public async Task<bool> SendSignalNotificationAsync(PumpSignal signal, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return false;
        }

        // Отправляем только Entry сигналы (наивысший уровень)
        if (signal.Level != SignalLevel.Entry)
        {
            _logger.LogDebug(
                "Сигнал {SignalId} уровня {Level} не отправляется (отправляются только Entry сигналы)",
                signal.Id,
                signal.Level);
            return false;
        }

        var cacheKey = GetCacheKey(signal);
        
        // Проверяем, не отправляли ли мы недавно такой же сигнал
        if (_lastSentSignalIds.TryGetValue(cacheKey, out var lastSignalId) && 
            lastSignalId == signal.Id)
        {
            _logger.LogDebug("Пропускаем дубликат сигнала {SignalId} для {Symbol} ({RuleName})", 
                signal.Id, signal.Symbol, signal.RuleName);
            return false;
        }

        // Проверяем cooldown период
        if (_signalTimestamps.TryGetValue(cacheKey, out var lastSent) &&
            DateTime.UtcNow - lastSent < SignalCooldown)
        {
            _logger.LogDebug("Сигнал для {Symbol} ({RuleName}) в cooldown периоде", 
                signal.Symbol, signal.RuleName);
            return false;
        }

        try
        {
            var sent = await _telegramClient.SendSignalNotificationAsync(signal, cancellationToken);
            if (sent)
            {
                // Обновляем кэш
                _lastSentSignalIds[cacheKey] = signal.Id;
                _signalTimestamps[cacheKey] = DateTime.UtcNow;
                
                _logger.LogInformation(
                    "Отправлено уведомление о сигнале {SignalId} уровня {Level} для {Symbol} ({RuleName})",
                    signal.Id,
                    signal.Level,
                    signal.Symbol,
                    signal.RuleName);
            }
            return sent;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Ошибка при отправке уведомления о сигнале {SignalId}",
                signal.Id);
            return false;
        }
    }

    /// <summary>
    /// Отправляет уведомления о нескольких сигналах в Telegram.
    /// </summary>
    public async Task<int> SendSignalNotificationsAsync(IReadOnlyList<PumpSignal> signals, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || signals.Count == 0)
        {
            _logger.LogDebug("Telegram уведомления отключены или нет сигналов");
            return 0;
        }

        // ФИЛЬТР 1: Только Entry сигналы
        var entrySignals = signals.Where(s => s.Level == SignalLevel.Entry).ToList();
        
        if (entrySignals.Count == 0)
        {
            _logger.LogDebug("Нет Entry сигналов для отправки из {TotalCount} сигналов", signals.Count);
            return 0;
        }

        // ФИЛЬТР 2: Исключаем дубликаты по ID
        var uniqueSignals = entrySignals
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .ToList();

        // ФИЛЬТР 3: Защита от спама - не отправляем повторно тот же сигнал для того же токена
        var signalsToSend = new List<PumpSignal>();
        
        foreach (var signal in uniqueSignals)
        {
            var cacheKey = GetCacheKey(signal);
            
            // Проверяем, не отправляли ли мы недавно такой же сигнал
            if (_lastSentSignalIds.TryGetValue(cacheKey, out var lastSignalId) && 
                lastSignalId == signal.Id)
            {
                _logger.LogDebug("Пропускаем дубликат сигнала {SignalId} для {Symbol} ({RuleName})", 
                    signal.Id, signal.Symbol, signal.RuleName);
                continue;
            }

            // Проверяем cooldown период
            if (_signalTimestamps.TryGetValue(cacheKey, out var lastSent) &&
                DateTime.UtcNow - lastSent < SignalCooldown)
            {
                _logger.LogDebug("Сигнал для {Symbol} ({RuleName}) в cooldown периоде (последняя отправка: {LastSent})", 
                    signal.Symbol, signal.RuleName, lastSent);
                continue;
            }

            signalsToSend.Add(signal);
        }

        if (signalsToSend.Count == 0)
        {
            _logger.LogDebug("После фильтрации не осталось сигналов для отправки (было {Count} Entry сигналов)", 
                entrySignals.Count);
            return 0;
        }

        _logger.LogInformation(
            "📤 Отправка {Count} сигналов из {Total} после фильтрации (Entry: {EntryCount}, уникальных: {UniqueCount})", 
            signalsToSend.Count, 
            signals.Count,
            entrySignals.Count,
            uniqueSignals.Count);

        var successCount = 0;
        var failedCount = 0;
        
        foreach (var signal in signalsToSend)
        {
            try
            {
                var sent = await _telegramClient.SendSignalNotificationAsync(signal, cancellationToken);
                if (sent)
                {
                    successCount++;
                    // Обновляем кэш
                    var cacheKey = GetCacheKey(signal);
                    _lastSentSignalIds[cacheKey] = signal.Id;
                    _signalTimestamps[cacheKey] = DateTime.UtcNow;
                    
                    _logger.LogInformation("✅ Отправлен сигнал {SignalId} для {Symbol} ({RuleName})", 
                        signal.Id, signal.Symbol, signal.RuleName);
                }
                else
                {
                    failedCount++;
                }
            }
            catch (Exception ex)
            {
                failedCount++;
                _logger.LogError(ex, "Ошибка отправки сигнала {SignalId} ({Symbol})", signal.Id, signal.Symbol);
            }
        }

        _logger.LogInformation(
            "📨 Результат отправки: {SuccessCount} успешно, {FailedCount} неудачно из {TotalCount} уведомлений",
            successCount,
            failedCount,
            signalsToSend.Count);

        return successCount;
    }

    /// <summary>
    /// Отправляет произвольное сообщение в Telegram.
    /// </summary>
    public async Task<bool> SendMessageAsync(string message, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Telegram уведомления отключены в настройках");
            return false;
        }

        try
        {
            var sent = await _telegramClient.SendMessageAsync(message, cancellationToken);
            if (sent)
            {
                _logger.LogInformation("Отправлено произвольное сообщение в Telegram");
            }
            return sent;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при отправке произвольного сообщения в Telegram");
            return false;
        }
    }

    /// <summary>
    /// Получает ключ кэша для сигнала (Symbol + RuleName).
    /// </summary>
    private static string GetCacheKey(PumpSignal signal)
    {
        return $"{signal.Symbol}:{signal.RuleName}";
    }

    /// <summary>
    /// Очищает старые записи из кэша (вызывать периодически).
    /// </summary>
    public void CleanupOldEntries()
    {
        var cutoff = DateTime.UtcNow - CacheExpiry;
        var oldKeys = _signalTimestamps
            .Where(kvp => kvp.Value < cutoff)
            .Select(kvp => kvp.Key)
            .ToList();
        
        foreach (var key in oldKeys)
        {
            _signalTimestamps.TryRemove(key, out _);
            _lastSentSignalIds.TryRemove(key, out _);
        }
        
        if (oldKeys.Count > 0)
        {
            _logger.LogDebug("Очищено {Count} устаревших записей кэша отправленных сигналов", oldKeys.Count);
        }
    }
}
