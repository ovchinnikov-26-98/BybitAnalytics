# Инструкция по тестированию системы сбора данных стакана

## Что должно происходить

### 1. При запуске приложения

При запуске приложения (`dotnet run --project src/BybitAnalytics.Api`) должно происходить следующее:

1. **Инициализация базы данных**:
   - Применяются миграции EF Core (если есть новые)
   - Создаются таблицы: `Candles`, `OrderBookSnapshots`, `VolumeAnomalies`, `PumpEvents`, `OrderBookDepthSnapshots`

2. **Запуск фонового сервиса**:
   - `OrderBookDepthIngestionHostedService` запускается автоматически
   - Сервис начинает собирать данные стакана каждые 3 секунды (настраивается в `appsettings.Development.json`)

3. **Автоматический подбор тикеров**:
   - Сервис запрашивает топ-10 тикеров по объёму торговли через API Bybit
   - Объединяет их с тикерами из конфигурации (`BTCUSDT`, `ETHUSDT`, `SOLUSDT`)
   - Убирает дубликаты

4. **Сбор данных стакана**:
   - Для каждого тикера запрашивается стакан (order book) через API Bybit
   - Рассчитываются метрики: спред, объёмы, cost-to-move, depth на разных уровнях
   - Данные сохраняются в таблицу `OrderBookDepthSnapshots`

## Логи, которые должны появиться

### В консоли и файле `Logs/api-*.log`:

```
[INF] Application started. Press Ctrl+C to shut down.
[INF] Now listening on: http://localhost:5036
[INF] Now listening on: https://localhost:7122
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

**Важно**: Логи должны повторяться каждые 3 секунды (настраивается в `IntervalSeconds`).

## Пошаговая проверка

### Шаг 1: Проверка запуска приложения

1. Запустите приложение:
   ```bash
   dotnet run --project src/BybitAnalytics.Api
   ```

2. Проверьте логи в консоли:
   - Должно быть сообщение о запуске приложения
   - Должны появиться логи о сборе стаканов каждые 3 секунды

3. Проверьте логи в файле:
   - Откройте `src/BybitAnalytics.Api/Logs/api-*.log`
   - Должны быть записи о сборе и сохранении стаканов

### Шаг 2: Проверка данных в базе данных

#### Вариант 1: Через SQL запросы

Подключитесь к PostgreSQL и выполните:

```sql
-- Проверка количества записей в таблице OrderBookDepthSnapshots
SELECT COUNT(*) FROM "OrderBookDepthSnapshots";

-- Проверка последних записей
SELECT 
    "Symbol", 
    "CapturedAtUtc", 
    "BestBidPrice", 
    "BestAskPrice", 
    "SpreadPercent", 
    "TotalBidVolume", 
    "TotalAskVolume",
    "BidAskRatio"
FROM "OrderBookDepthSnapshots"
ORDER BY "CapturedAtUtc" DESC
LIMIT 10;

-- Проверка тикеров, по которым собираются данные
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";

-- Проверка скорости сбора данных (за последние 5 минут)
SELECT 
    "Symbol",
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot
FROM "OrderBookDepthSnapshots"
WHERE "CapturedAtUtc" > NOW() - INTERVAL '5 minutes'
GROUP BY "Symbol"
ORDER BY snapshot_count DESC;
```

#### Вариант 2: Через DB Viewer

1. Откройте DB Viewer (например, DBeaver, pgAdmin)
2. Подключитесь к базе данных `bybit_analytics_dev`
3. Откройте таблицу `OrderBookDepthSnapshots`
4. Проверьте:
   - Записи должны появляться каждые 3 секунды
   - Должны быть данные для разных тикеров
   - Поля должны быть заполнены корректными значениями

### Шаг 3: Проверка автоматического подбора тикеров

1. Откройте `appsettings.Development.json`
2. Проверьте настройки:
   ```json
   "TokenSelection": {
     "Enabled": true,
     "TopCount": 10,
     "IgnoreSymbols": [ "USDCUSDT" ],
     "SymbolSuffixFilter": "USDT"
   }
   ```

3. Проверьте в базе данных:
   ```sql
   -- Тикеры, которые собираются (должны быть не только BTCUSDT, ETHUSDT, SOLUSDT)
   SELECT DISTINCT "Symbol" 
   FROM "OrderBookDepthSnapshots"
   ORDER BY "Symbol";
   ```

4. Ожидаемый результат:
   - Должны быть тикеры из конфигурации (`BTCUSDT`, `ETHUSDT`, `SOLUSDT`)
   - Должны быть топ-10 тикеров по объёму торговли (автоматически выбранные)
   - Не должно быть `USDCUSDT` (он в списке игнорируемых)

### Шаг 4: Проверка метрик стакана

Проверьте, что метрики рассчитываются корректно:

```sql
-- Проверка метрик для одного тикера
SELECT 
    "Symbol",
    "BestBidPrice",
    "BestAskPrice",
    "SpreadAbsolute",
    "SpreadPercent",
    "TotalBidVolume",
    "TotalAskVolume",
    "BidAskRatio",
    "BidDepth01Percent",
    "AskDepth01Percent",
    "BidDepth1Percent",
    "AskDepth1Percent",
    "CostToMoveBid1Percent",
    "CostToMoveAsk1Percent"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 5;
```

**Ожидаемые значения**:
- `SpreadPercent` должен быть > 0 и обычно < 1%
- `BidAskRatio` должен быть близок к 1 (если нет дисбаланса)
- `BidDepth1Percent` и `AskDepth1Percent` должны быть > 0
- `CostToMoveBid1Percent` и `CostToMoveAsk1Percent` должны быть > 0

### Шаг 5: Проверка работы API

1. Откройте Swagger UI: `https://localhost:7122/swagger`

2. Проверьте доступные endpoints:
   - `GET /api/dashboard` - получение данных дашборда
   - `POST /api/marketdata/ingest` - ручной сбор данных
   - `GET /api/pumpevents` - получение событий пампов/дампов

3. Проверьте главную страницу: `https://localhost:7122/`
   - Должна загрузиться страница с формой для сбора данных
   - Должна быть возможность построить дашборд

## Возможные проблемы и решения

### Проблема 1: Нет данных в базе

**Причины**:
- База данных не запущена
- Неправильная строка подключения
- Сервис не запущен

**Решение**:
1. Проверьте, что PostgreSQL запущен
2. Проверьте строку подключения в `appsettings.Development.json`
3. Проверьте логи на наличие ошибок

### Проблема 2: Нет логов о сборе стаканов

**Причины**:
- Сервис отключен в конфигурации
- Ошибка при запросе к API Bybit
- Нет интернета

**Решение**:
1. Проверьте `OrderBookIngestion.Enabled` в `appsettings.Development.json` (должно быть `true`)
2. Проверьте логи на наличие ошибок
3. Проверьте доступность API Bybit

### Проблема 3: Собираются только тикеры из конфигурации

**Причины**:
- Автоматический подбор тикеров отключен
- Ошибка при запросе топ-тикеров

**Решение**:
1. Проверьте `TokenSelection.Enabled` в `appsettings.Development.json` (должно быть `true`)
2. Проверьте логи на наличие ошибок при запросе топ-тикеров
3. Проверьте доступность API Bybit

### Проблема 4: Ошибка "Cannot consume scoped service from singleton"

**Причина**:
- Hosted service пытается использовать scoped сервисы напрямую

**Решение**:
- Уже исправлено: используется `IServiceScopeFactory` для создания scope

## Тестирование производительности

### Проверка скорости сбора данных

```sql
-- Количество записей за последний час
SELECT 
    COUNT(*) as total_records,
    COUNT(DISTINCT "Symbol") as unique_symbols,
    MIN("CapturedAtUtc") as first_record,
    MAX("CapturedAtUtc") as last_record
FROM "OrderBookDepthSnapshots"
WHERE "CapturedAtUtc" > NOW() - INTERVAL '1 hour';
```

**Ожидаемый результат**:
- За 1 час должно быть примерно 1200 записей (3 секунды * 60 секунд * 60 минут / 3 = 1200)
- Количество уникальных тикеров должно быть примерно 10-15 (зависит от конфигурации)

### Проверка размера базы данных

```sql
-- Размер таблицы OrderBookDepthSnapshots
SELECT 
    pg_size_pretty(pg_total_relation_size('"OrderBookDepthSnapshots"')) as table_size;

-- Количество записей
SELECT COUNT(*) FROM "OrderBookDepthSnapshots";
```

## Дополнительные проверки

### Проверка JSON данных стакана

```sql
-- Проверка структуры JSON данных
SELECT 
    "Symbol",
    "BidsJson",
    "AsksJson"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 1;
```

**Ожидаемый результат**:
- `BidsJson` и `AsksJson` должны содержать массив объектов с полями `Price` и `Quantity`
- Количество уровней должно соответствовать настройке `OrderBookDepth` в конфигурации

### Проверка изменений метрик во времени

```sql
-- Изменение спреда во времени для одного тикера
SELECT 
    "CapturedAtUtc",
    "SpreadPercent",
    "BidAskRatio",
    "TotalBidVolume",
    "TotalAskVolume"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
  AND "CapturedAtUtc" > NOW() - INTERVAL '10 minutes'
ORDER BY "CapturedAtUtc" ASC;
```

**Ожидаемый результат**:
- Метрики должны изменяться во времени
- Спред должен быть относительно стабильным (не должен резко меняться)
- Объёмы могут изменяться в зависимости от активности торговли

## Заключение

После выполнения всех проверок вы должны убедиться, что:
1. ✅ Приложение запускается без ошибок
2. ✅ Фоновый сервис собирает данные стакана каждые 3 секунды
3. ✅ Данные сохраняются в базу данных
4. ✅ Автоматический подбор тикеров работает корректно
5. ✅ Метрики рассчитываются правильно
6. ✅ API endpoints работают корректно

Если все проверки пройдены, система готова к использованию!

