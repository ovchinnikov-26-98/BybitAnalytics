# Как добавить токен для сбора OrderBookDepthSnapshots

## Проблема

Если вы выполняете запрос:
```sql
SELECT COUNT(*) FROM "OrderBookDepthSnapshots" WHERE "Symbol" = 'TACUSDT';
```

И запрос ничего не возвращает, это означает, что фоновый сервис **не собирает данные для этого токена**.

## Почему нет данных?

Фоновый сервис `OrderBookDepthIngestionHostedService` собирает данные только для:
1. ✅ Токенов из конфигурации `OrderBookIngestion.Symbols`
2. ✅ Автоматически выбранных топ-токенов (если `TokenSelection.Enabled = true`)

**TACUSDT не входит ни в один из этих списков**, поэтому данные не собираются.

---

## Решение 1: Добавить токен в конфигурацию (рекомендуется) ⭐

### Шаг 1: Откройте конфигурационный файл

**Для разработки:**
- Файл: `src/BybitAnalytics.Api/appsettings.Development.json`

**Для продакшена:**
- Файл: `src/BybitAnalytics.Api/appsettings.json`

### Шаг 2: Добавьте токен в список

Найдите секцию `OrderBookIngestion` и добавьте токен в массив `Symbols`:

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT", "TACUSDT" ]
  }
}
```

**Пример для TACUSDT:**
```json
"Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT", "TACUSDT" ]
```

### Шаг 3: Перезапустите приложение

**Важно:** После изменения конфигурации нужно перезапустить приложение!

```bash
# Остановите приложение (Ctrl+C)
# Затем запустите снова:
cd src/BybitAnalytics.Api
dotnet run
```

### Шаг 4: Проверьте логи

В консоли должны появиться записи каждые 3 секунды:
```
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

### Шаг 5: Подождите несколько минут

Фоновый сервис собирает данные каждые 3 секунды. Подождите 1-2 минуты, чтобы накопились snapshots.

### Шаг 6: Проверьте данные

```sql
-- Проверка количества snapshots для TACUSDT
SELECT 
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot,
    EXTRACT(EPOCH FROM (MAX("CapturedAtUtc") - MIN("CapturedAtUtc"))) / 60 as duration_minutes
FROM "OrderBookDepthSnapshots" 
WHERE "Symbol" = 'TACUSDT';

-- Проверка последних snapshots (должны быть свежие, не старше 10-20 секунд)
SELECT 
    "Symbol",
    "CapturedAtUtc",
    NOW() - "CapturedAtUtc" as age_seconds
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'TACUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 5;
```

**Ожидаемый результат:**
- ✅ Должны быть записи
- ✅ Последняя запись должна быть не старше 10-20 секунд
- ✅ За 1 минуту должно быть примерно 20 snapshots

---

## Решение 2: Использовать автоматический подбор токенов

Если `TokenSelection.Enabled = true`, фоновый сервис автоматически выбирает топ-токены по обороту за 24 часа.

### Проверьте конфигурацию

```json
{
  "TokenSelection": {
    "Enabled": true,
    "Category": "linear",
    "TopCount": 10,  // Количество топ-токенов для автоматического выбора
    "IgnoreSymbols": [ "USDCUSDT" ],
    "SymbolSuffixFilter": "USDT"
  }
}
```

### Если TACUSDT входит в топ-токены

TACUSDT будет автоматически выбран, если:
- ✅ Входит в топ-10 токенов по обороту за 24 часа
- ✅ Имеет суффикс "USDT"
- ✅ Не в списке `IgnoreSymbols`

### Проверка, какие токены собираются автоматически

**Метод 1: Через логи**

В логах должны быть записи:
```
[INF] Collecting order book snapshots for {Count} symbols.
```

Количество символов включает как ручные, так и автоматически выбранные.

**Метод 2: Через базу данных**

```sql
-- Найти все токены, для которых собираются snapshots
SELECT 
    "Symbol",
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot
FROM "OrderBookDepthSnapshots"
GROUP BY "Symbol"
ORDER BY snapshot_count DESC;
```

**Метод 3: Через Bybit API**

```powershell
# Проверить, входит ли TACUSDT в топ-токены
$response = Invoke-RestMethod -Uri "https://api.bybit.com/v5/market/tickers?category=linear&sortBy=turnover24h&order=desc&limit=50"
$topTokens = $response.result.list | Select-Object -First 10 symbol, turnover24h
$topTokens | Where-Object { $_.symbol -eq "TACUSDT" }
```

---

## Решение 3: Проверить, существует ли токен на Bybit

Возможно, токен TACUSDT не существует на Bybit или торгуется под другим названием.

### Проверка через Bybit API

```powershell
# Проверить, существует ли токен TACUSDT
$response = Invoke-RestMethod -Uri "https://api.bybit.com/v5/market/tickers?category=linear&symbol=TACUSDT"
if ($response.result.list.Count -eq 0) {
    Write-Host "Токен TACUSDT не найден на Bybit" -ForegroundColor Red
} else {
    Write-Host "Токен TACUSDT найден" -ForegroundColor Green
    $response.result.list | Format-List
}
```

### Если токен не найден

1. Проверьте правильность названия токена
2. Проверьте категорию (linear, spot, option)
3. Возможно, токен был переименован или удалён

---

## Быстрая проверка всех токенов

```sql
-- Список всех токенов, для которых есть snapshots
SELECT 
    "Symbol",
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot,
    EXTRACT(EPOCH FROM (MAX("CapturedAtUtc") - MIN("CapturedAtUtc"))) / 60 as duration_minutes
FROM "OrderBookDepthSnapshots"
GROUP BY "Symbol"
ORDER BY snapshot_count DESC;
```

---

## Полная инструкция для TACUSDT

### 1. Добавьте TACUSDT в конфигурацию

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT", "TACUSDT" ]
  }
}
```

### 2. Перезапустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### 3. Проверьте логи

Должны появиться записи каждые 3 секунды:
```
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

### 4. Подождите 1-2 минуты

### 5. Проверьте данные

```sql
SELECT COUNT(*) FROM "OrderBookDepthSnapshots" WHERE "Symbol" = 'TACUSDT';
```

**Должно быть минимум 20 записей** (примерно 20 snapshots в минуту).

---

## Возможные проблемы

### Проблема 1: Фоновый сервис не запускается

**Причины:**
- `OrderBookIngestion.Enabled = false`
- Ошибка при запуске приложения

**Решение:**
1. Проверьте `OrderBookIngestion.Enabled = true`
2. Перезапустите приложение
3. Проверьте логи на наличие ошибок

### Проблема 2: Токен не существует на Bybit

**Причины:**
- Токен не торгуется на Bybit
- Неправильное название токена
- Токен в другой категории (spot вместо linear)

**Решение:**
1. Проверьте название токена через Bybit API
2. Проверьте категорию торговли
3. Убедитесь, что токен активен

### Проблема 3: Ошибки при сборе данных

**Проверьте логи:**
- Откройте `src/BybitAnalytics.Api/Logs/api-*.log`
- Найдите записи с `ERROR` или `WARNING`
- Проверьте сообщения о сборе стакана для TACUSDT

**Типичные ошибки:**
- `Не удалось получить стакан для TACUSDT` - токен не существует или недоступен
- `Bybit orderbook error` - ошибка API Bybit
- Таймауты - проблемы с сетью

---

## Итоговый чек-лист

- [ ] TACUSDT добавлен в `OrderBookIngestion.Symbols`
- [ ] Приложение перезапущено
- [ ] В логах есть записи о сборе snapshots
- [ ] Подождали 1-2 минуты
- [ ] Проверили данные в базе (минимум 20 snapshots)
- [ ] Последние snapshots не старше 10-20 секунд

Если все пункты выполнены, данные должны быть в базе! 🎉

