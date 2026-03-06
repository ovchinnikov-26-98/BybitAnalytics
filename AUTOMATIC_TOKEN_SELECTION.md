# Автоматический подбор растущих токенов

## Обзор

Система автоматически выбирает **топ растущих токенов за 24 часа** для анализа, вместо хардкода списка символов.

## Как это работает

### Логика выбора

1. ✅ Получает список всех токенов с Bybit API
2. ✅ Сортирует по **изменению цены за 24 часа** (`price24hPcnt`) по убыванию
3. ✅ Фильтрует по критериям:
   - Суффикс символа (например, "USDT")
   - Минимальный рост (`MinPriceChangePercent`)
   - Исключает токены из `IgnoreSymbols`
4. ✅ Выбирает топ N токенов (`TopCount`)

### Преимущества

- 🎯 **Автоматически находит самые растущие токены** - не нужно вручную искать и добавлять
- 📊 **Анализирует актуальные данные** - токены обновляются при каждом запуске подбора
- 🔄 **Динамический выбор** - система сама определяет, какие токены интересны
- 🚀 **Фокус на росте** - анализирует именно растущие токены, а не только популярные

---

## Конфигурация

### appsettings.Development.json

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": []  // Оставляем пустым - используем автоматический подбор
  },
  "TokenSelection": {
    "Enabled": true,
    "Category": "linear",
    "TopCount": 15,  // Количество топ растущих токенов
    "MinPriceChangePercent": 0,  // Минимальный рост в % (0 = все растущие)
    "IgnoreSymbols": [ "USDCUSDT" ],
    "SymbolSuffixFilter": "USDT"
  }
}
```

### Параметры TokenSelection

| Параметр | Описание | По умолчанию |
|----------|----------|--------------|
| `Enabled` | Включить автоматический подбор токенов | `false` |
| `Category` | Категория рынка (linear, spot, option) | `"linear"` |
| `TopCount` | Количество топ растущих токенов для выбора | `10` |
| `MinPriceChangePercent` | Минимальный рост в % за 24 часа | `0` (все растущие) |
| `IgnoreSymbols` | Список токенов для исключения | `["USDCUSDT"]` |
| `SymbolSuffixFilter` | Фильтр по суффиксу (например, "USDT") | `"USDT"` |

---

## Примеры использования

### Пример 1: Топ-15 растущих токенов (любой рост)

```json
{
  "TokenSelection": {
    "Enabled": true,
    "TopCount": 15,
    "MinPriceChangePercent": 0  // Любой рост (даже 0.01%)
  }
}
```

### Пример 2: Только токены с ростом > 5%

```json
{
  "TokenSelection": {
    "Enabled": true,
    "TopCount": 10,
    "MinPriceChangePercent": 5.0  // Только токены с ростом >= 5%
  }
}
```

### Пример 3: Топ-20 токенов с ростом > 10% (сильный рост)

```json
{
  "TokenSelection": {
    "Enabled": true,
    "TopCount": 20,
    "MinPriceChangePercent": 10.0  // Только токены с ростом >= 10%
  }
}
```

---

## Проверка работы

### Шаг 1: Запустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### Шаг 2: Проверьте логи

В консоли должны быть записи:
```
[INF] Автоматически выбрано {Count} топ растущих токенов (минимум роста: {MinPercent}%). Символы: {Symbols}
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

**Пример:**
```
[INF] Автоматически выбрано 15 топ растущих токенов (минимум роста: 0%). Символы: SOLUSDT, DOGEUSDT, ADAUSDT, ...
[INF] Collecting order book snapshots for 15 symbols.
[INF] Сохранено 15 снимков стакана.
```

### Шаг 3: Проверьте базу данных

```sql
-- Посмотреть все токены, для которых собираются snapshots
SELECT 
    "Symbol",
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot
FROM "OrderBookDepthSnapshots"
GROUP BY "Symbol"
ORDER BY snapshot_count DESC;
```

**Ожидаемый результат:**
- ✅ Должны быть записи для автоматически выбранных токенов
- ✅ Токены должны быть растущими (можно проверить через Bybit API)
- ✅ Количество токенов должно соответствовать `TopCount`

---

## Как работает выбор токенов

### Алгоритм

1. **Запрос к Bybit API:**
   ```
   GET /v5/market/tickers?category=linear&sortBy=price24hPcnt&order=desc&limit=200
   ```

2. **Фильтрация:**
   - Только токены с суффиксом `SymbolSuffixFilter` (например, "USDT")
   - Исключить токены из `IgnoreSymbols`
   - Только токены с ростом >= `MinPriceChangePercent`

3. **Сортировка:**
   - По `price24hPcnt` (изменение цены за 24 часа) по убыванию
   - От большего роста к меньшему

4. **Выбор:**
   - Взять первые `TopCount` токенов

### Пример выбора

Если на Bybit:
- SOLUSDT: +15.3%
- DOGEUSDT: +12.5%
- ADAUSDT: +8.7%
- BTCUSDT: +2.1%
- ETHUSDT: +1.5%

И `TopCount = 3`, `MinPriceChangePercent = 0`:

**Результат:** `["SOLUSDT", "DOGEUSDT", "ADAUSDT"]`

---

## Проверка выбранных токенов

### Через логи

В логах приложения должна быть запись:
```
[INF] Автоматически выбрано {Count} топ растущих токенов (минимум роста: {MinPercent}%). Символы: {Symbols}
```

### Через базу данных

```sql
-- Все токены, для которых собираются snapshots
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";
```

### Через Bybit API

```powershell
# Проверить, какие токены сейчас растущие
$response = Invoke-RestMethod -Uri "https://api.bybit.com/v5/market/tickers?category=linear&sortBy=price24hPcnt&order=desc&limit=50"
$growing = $response.result.list | 
    Where-Object { $_.symbol -like "*USDT" -and [decimal]$_.price24hPcnt -gt 0 } | 
    Select-Object -First 15 symbol, price24hPcnt

$growing | Format-Table
```

---

## Ручное добавление токенов (опционально)

Если нужно добавить конкретные токены в дополнение к автоматическому подбору:

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": [ "TACUSDT", "MYTOKENUSDT" ]  // Ручные токены
  },
  "TokenSelection": {
    "Enabled": true,
    "TopCount": 15  // Плюс автоматический подбор
  }
}
```

**Итоговый список токенов:** Ручные токены + автоматически выбранные (без дубликатов)

---

## Рекомендации

### Для анализа растущих токенов

1. **Используйте автоматический подбор:**
   ```json
   {
     "OrderBookIngestion": {
       "Symbols": []  // Пустой список
     },
     "TokenSelection": {
       "Enabled": true,
       "TopCount": 15,
       "MinPriceChangePercent": 0
     }
   }
   ```

2. **Для фокуса на сильном росте:**
   ```json
   {
     "TokenSelection": {
       "TopCount": 10,
       "MinPriceChangePercent": 5.0  // Только рост >= 5%
     }
   }
   ```

3. **Для максимального охвата:**
   ```json
   {
     "TokenSelection": {
       "TopCount": 20,
       "MinPriceChangePercent": 0  // Все растущие
     }
   }
   ```

---

## Отладка

### Проблема 1: Не выбираются токены

**Причины:**
- `TokenSelection.Enabled = false`
- Все токены в `IgnoreSymbols`
- Ошибка при запросе к Bybit API

**Решение:**
1. Проверьте `TokenSelection.Enabled = true`
2. Проверьте логи на наличие ошибок
3. Проверьте подключение к Bybit API

### Проблема 2: Выбираются не те токены

**Причины:**
- Неправильный `Category` (например, spot вместо linear)
- Неправильный `SymbolSuffixFilter`

**Решение:**
1. Проверьте `Category` и `SymbolSuffixFilter`
2. Проверьте, что токены существуют на Bybit в этой категории

### Проблема 3: Слишком мало токенов

**Причины:**
- `TopCount` слишком маленький
- `MinPriceChangePercent` слишком высокий
- В данный момент мало растущих токенов

**Решение:**
1. Увеличьте `TopCount`
2. Уменьшите `MinPriceChangePercent`
3. Это нормально, если на рынке мало растущих токенов

---

## Итоговый чек-лист

- [ ] `TokenSelection.Enabled = true`
- [ ] `OrderBookIngestion.Symbols` пустой или содержит только нужные ручные токены
- [ ] `TopCount` настроен (рекомендуется 10-20)
- [ ] `MinPriceChangePercent` настроен (0 для всех растущих, или конкретное значение)
- [ ] Приложение перезапущено
- [ ] В логах есть запись об автоматическом выборе токенов
- [ ] В базе есть snapshots для выбранных токенов

Если все пункты выполнены, система автоматически выбирает самые растущие токены! 🚀

