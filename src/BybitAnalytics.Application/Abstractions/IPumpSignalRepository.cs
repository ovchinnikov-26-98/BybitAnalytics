using BybitAnalytics.Core.Models;

namespace BybitAnalytics.Application.Abstractions;

/// <summary>
/// Репозиторий для управления сигналами о pump/dump событиях.
/// </summary>
public interface IPumpSignalRepository
{
    /// <summary>
    /// Сохраняет список сигналов в базу данных.
    /// </summary>
    Task CreateAsync(IReadOnlyList<PumpSignal> signals, CancellationToken cancellationToken = default);

    /// <summary>
    /// Получает сигналы для указанного символа в указанном временном диапазоне.
    /// </summary>
    Task<IReadOnlyList<PumpSignal>> GetAsync(
        string symbol,
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        SignalLevel? level = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Получает последние сигналы для указанного символа.
    /// </summary>
    Task<IReadOnlyList<PumpSignal>> GetLatestAsync(
        string symbol,
        int count = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Подтверждает сигнал (устанавливает IsConfirmed = true).
    /// </summary>
    Task ConfirmAsync(Guid signalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Получает все сигналы за указанный период (без фильтра по символу).
    /// </summary>
    Task<IReadOnlyList<PumpSignal>> GetAllAsync(
        DateTimeOffset? startTime = null,
        DateTimeOffset? endTime = null,
        SignalLevel? level = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Получает недавние сигналы для указанного символа за указанный период времени.
    /// </summary>
    Task<IReadOnlyList<PumpSignal>> GetRecentSignalsAsync(
        string symbol,
        TimeSpan timeWindow,
        CancellationToken cancellationToken = default);
}

