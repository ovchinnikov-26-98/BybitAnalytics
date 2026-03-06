namespace BybitAnalytics.Core.Models;

/// <summary>
/// Уровень сигнала о потенциальном pump/dump событии.
/// </summary>
public enum SignalLevel
{
    /// <summary>
    /// Уровень 1: Observation (Наблюдение)
    /// Слабые сигналы, начало накопления, требуется мониторинг.
    /// </summary>
    Observation = 1,

    /// <summary>
    /// Уровень 2: Warning (Предупреждение)
    /// Средние сигналы, активная фаза, комбинация нескольких индикаторов.
    /// </summary>
    Warning = 2,

    /// <summary>
    /// Уровень 3: Entry (Точка входа)
    /// Сильные сигналы, готовность к пампу, высокая вероятность события.
    /// </summary>
    Entry = 3
}

