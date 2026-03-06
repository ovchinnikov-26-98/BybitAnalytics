using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Notifications;

/// <summary>
/// Сервис для отправки уведомлений в Telegram.
/// </summary>
public interface ITelegramNotifier
{
    /// <summary>
    /// Отправляет уведомление о сигнале в Telegram.
    /// </summary>
    /// <param name="signal">Сигнал для отправки.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>True, если уведомление успешно отправлено, иначе False.</returns>
    Task<bool> SendSignalNotificationAsync(PumpSignal signal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет уведомление о нескольких сигналах в Telegram.
    /// </summary>
    /// <param name="signals">Список сигналов для отправки.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Количество успешно отправленных уведомлений.</returns>
    Task<int> SendSignalNotificationsAsync(IReadOnlyList<PumpSignal> signals, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет произвольное сообщение в Telegram.
    /// </summary>
    /// <param name="message">Текст сообщения (поддерживает HTML форматирование).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>True, если сообщение успешно отправлено, иначе False.</returns>
    Task<bool> SendMessageAsync(string message, CancellationToken cancellationToken = default);
}
