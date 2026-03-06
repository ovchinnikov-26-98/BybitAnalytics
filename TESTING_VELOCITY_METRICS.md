# Подробная инструкция по тестированию Velocity метрик

## Обзор

После реализации Velocity метрик нужно протестировать:
1. ✅ Расчёт Price Velocity и Price Acceleration
2. ✅ Расчёт Volume Velocity и Volume Acceleration
3. ✅ Анализ истощения ликвидности (Liquidity Drain)
4. ✅ Интеграцию в Dashboard API
5. ✅ Сохранение данных в базу данных

---

## Шаг 1: Подготовка данных

### 1.1. Проверьте, что приложение запущено

```bash
cd src/BybitAnalytics.Api
dotnet run
```

**Ожидаемый результат:**
- Приложение запускается на `http://localhost:5036` и `https://localhost:7122`
- В консоли видны логи о запуске
- Фоновый сервис собирает данные стакана (если `OrderBookIngestion.Enabled = true`)

### 1.1.1. Автоматический подбор растущих токенов ⭐

**Система автоматически выбирает топ растущих токенов за 24 часа** вместо хардкода списка символов.

#### Как это работает:

1. ✅ **Автоматический выбор токенов** - система сама находит самые растущие токены
2. ✅ **Сортировка по росту** - токены сортируются по изменению цены за 24 часа (`price24hPcnt`)
3. ✅ **Фильтрация** - выбираются только растущие токены (положительное изменение цены)
4. ✅ **Настраиваемое количество** - можно задать `TopCount` токенов для анализа

#### Конфигурация:

В `appsettings.Development.json`:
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

#### Преимущества автоматического подбора:

- 🎯 **Автоматически находит растущие токены** - не нужно вручную искать и добавлять
- 📊 **Актуальные данные** - токены обновляются при каждом запуске подбора
- 🚀 **Фокус на росте** - анализирует именно растущие токены, а не только популярные
- ⚡ **Динамический выбор** - система сама определяет, какие токены интересны

#### Что ожидать от растущих токенов:

- ✅ Положительные Price Velocity (рост цены)
- ✅ Положительное Price Acceleration (ускорение роста)
- ✅ Высокие Volume Velocity (всплески объёма при pump)
- ✅ Возможные события истощения ликвидности (при активных покупках)

#### Проверка выбранных токенов:

**Метод 1: Через логи приложения**

В консоли при запуске должны быть записи:
```
[INF] Автоматически выбрано 15 топ растущих токенов (минимум роста: 0%). Символы: SOLUSDT, DOGEUSDT, ADAUSDT, ...
[INF] Collecting order book snapshots for 15 symbols.
```

**Метод 2: Через базу данных**

```sql
-- Все токены, для которых собираются snapshots (автоматически выбранные)
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";
```

**Метод 3: Через скрипт поиска растущих токенов**

Используйте скрипт `find_growing_tokens.ps1`:
```powershell
.\find_growing_tokens.ps1 -MinGrowthPercent 0 -Limit 15
```

**Метод 4: Через Bybit API напрямую**

```powershell
# Проверить, какие токены сейчас растущие
$response = Invoke-RestMethod -Uri "https://api.bybit.com/v5/market/tickers?category=linear&sortBy=price24hPcnt&order=desc&limit=50"
$growing = $response.result.list | 
    Where-Object { [decimal]$_.price24hPcnt -gt 0 -and $_.symbol -like "*USDT" } | 
    Select-Object -First 15 symbol, price24hPcnt

$growing | Format-Table
```

**Важно:** Токены выбираются автоматически при каждом запуске подбора. Список может меняться в зависимости от текущего рынка.

**Что искать в растущих токенах:**
- 📈 **Price Velocity > 0** - положительная скорость роста
- 📈 **Price Acceleration > 0** - ускорение роста (чем выше, тем быстрее растёт)
- 📊 **Volume Velocity > 50%** - всплеск объёма (обычно при pump)
- 🔥 **Volume Acceleration > 0** - ускорение роста объёма
- ⚠️ **Liquidity Drain Events** - истощение ликвидности при активных покупках

### 1.2. Соберите данные для тестирования

#### Важно: Два типа данных

**Для Velocity метрик нужны:**
1. **Свечи (Candles)** → собираются через форму "Сбор данных"
2. **OrderBookDepthSnapshots** → собираются **автоматически** фоновым сервисом

#### Вариант 1: Через UI (веб-интерфейс)

**Шаг 1: Проверьте автоматический подбор токенов**

1. Запустите приложение и проверьте логи:
   ```
   [INF] Автоматически выбрано {Count} топ растущих токенов (минимум роста: {MinPercent}%). Символы: {Symbols}
   ```
2. Запишите список выбранных токенов (они будут автоматически собраны для анализа)

**Шаг 2: Сбор свечей для конкретного токена**

1. Откройте браузер: `https://localhost:7122`
2. Выберите один из автоматически выбранных растущих токенов (см. логи)
3. В форме **"Сбор данных"** укажите:
   - **Символ**: выберите токен из автоматически выбранных (например, `SOLUSDT`, `DOGEUSDT`, или другой)
   - **Интервал**: `60` (1 час) или `15` (15 минут для более детального анализа)
   - **Начальное время**: выберите время 2-3 дня назад (чтобы захватить период роста)
   - **Конечное время**: текущее время
   - ✅ Включите чекбокс **"Ордербук"** (собирает простой snapshot)
4. Нажмите **"Собрать данные"**
5. Дождитесь завершения (появится сообщение об успехе)

**Шаг 3: Проверка автоматического сбора OrderBookDepthSnapshots**

- ✅ Фоновый сервис собирает `OrderBookDepthSnapshots` автоматически каждые 3 секунды
- ✅ Для **всех автоматически выбранных растущих токенов** (не только для того, который вы собрали вручную)
- ✅ Проверьте в конфигурации: `OrderBookIngestion.Enabled = true` и `TokenSelection.Enabled = true`
- ✅ Подождите 1-2 минуты, чтобы накопились snapshots
- ✅ Проверьте в базе данных (см. ниже)

#### Вариант 2: Через API (curl или Postman)

**Важно:** Используйте токен из автоматически выбранных (см. логи приложения).

```bash
# Пример запроса через curl
# Замените 'SYMBOL' на токен из автоматически выбранных растущих токенов
curl -X POST "https://localhost:7122/api/marketdata/ingest" \
  -H "Content-Type: application/json" \
  -k \
  -d '{
    "symbol": "SYMBOL",  // Используйте токен из автоматически выбранных
    "interval": "60",
    "startTime": "2025-01-10T00:00:00+03:00",
    "endTime": "2025-01-13T00:00:00+03:00",
    "includeOrderBookSnapshot": true
  }'
```

**Ожидаемый результат:**
- Ответ JSON с количеством собранных свечей, snapshots, аномалий
- Пример ответа:
  ```json
  {
    "candlesStored": 72,
    "orderBookSnapshotsStored": 1,
    "volumeAnomaliesDetected": 5
  }
  ```

### 1.3. Убедитесь, что данные собраны

#### Проверка через SQL:

**Шаг 1: Проверьте, какие токены выбраны автоматически**

```sql
-- Все токены, для которых собираются OrderBookDepthSnapshots (автоматически выбранные)
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";
```

**Шаг 2: Выберите токен из списка для тестирования**

Запишите один из токенов (например, первый в списке) и используйте его для тестирования.

**Шаг 3: Проверьте данные для выбранного токена**

```sql
-- Замените 'SYMBOL' на токен из списка выше
-- Проверка свечей (для velocity метрик)
SELECT COUNT(*) FROM "Candles" WHERE "Symbol" = 'SYMBOL' AND "Interval" = '60';

-- Проверка OrderBookDepthSnapshots (для анализа истощения ликвидности)
SELECT 
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot
FROM "OrderBookDepthSnapshots" WHERE "Symbol" = 'SYMBOL';
```

**Ожидаемый результат:**
- ✅ Должно быть минимум **3 свечи** для расчёта velocity метрик (если вы собирали свечи для этого токена)
- ✅ Должно быть минимум **10-20 OrderBookDepthSnapshots** для анализа истощения ликвидности
  - Snapshots собираются автоматически для всех выбранных токенов
  - Подождите 1-2 минуты (сервис собирает каждые 3 секунды)

#### Проверка работы фонового сервиса:

```sql
-- Сначала узнайте, какие токены выбраны автоматически
SELECT DISTINCT "Symbol" FROM "OrderBookDepthSnapshots" ORDER BY "Symbol";

-- Проверка последних snapshots для одного из токенов
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "Symbol",
    "CapturedAtUtc",
    NOW() - "CapturedAtUtc" as age
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'SYMBOL'  -- Замените на токен из автоматически выбранных
ORDER BY "CapturedAtUtc" DESC
LIMIT 5;

-- Если последние snapshots старше 1 минуты → фоновый сервис не работает
```

---

## Шаг 2: Тестирование через API Dashboard

### 2.1. Запрос данных дашборда

**Важно:** Используйте токен из автоматически выбранных растущих токенов (см. логи приложения или базу данных).

#### Через браузер (простой способ):

1. Проверьте логи или базу данных, чтобы узнать список автоматически выбранных токенов
2. Откройте: `https://localhost:7122/api/dashboard?symbol=SYMBOL&interval=60&lookbackHours=24`
   - Замените `SYMBOL` на токен из автоматически выбранных
3. Должен вернуться JSON с данными дашборда

**Пример:**
```
https://localhost:7122/api/dashboard?symbol=SOLUSDT&interval=60&lookbackHours=24
```

#### Через curl:

```bash
# Замените 'SYMBOL' на токен из автоматически выбранных
curl -k "https://localhost:7122/api/dashboard?symbol=SYMBOL&interval=60&lookbackHours=24" | jq .
```

#### Через Postman:

- **Method**: `GET`
- **URL**: `https://localhost:7122/api/dashboard`
- **Query Parameters**:
  - `symbol`: используйте токен из автоматически выбранных (например, `SOLUSDT`, `DOGEUSDT`)
  - `interval`: `60`
  - `lookbackHours`: `24`

### 2.2. Проверка ответа API

**Ожидаемая структура ответа:**

```json
{
  "symbol": "BTCUSDT",
  "interval": "60",
  "candles": [...],
  "volumeAnomalies": [...],
  "orderBookSnapshots": [...],
  "velocityMetrics": [...],  // ← Новое!
  "liquidityDrainEvents": [...],  // ← Новое!
  "statistics": {
    "averageVolume": 123.45,
    "volumeStdDev": 67.89,
    "averageSpread": 0.01,
    "averageImbalance": 0.5,
    "averageReturn": 0.02,
    "averagePriceVelocity": 0.15,  // ← Новое!
    "averagePriceAcceleration": 0.01,  // ← Новое!
    "averageVolumeVelocity": 5.2,  // ← Новое!
    "averageVolumeAcceleration": 0.5  // ← Новое!
  }
}
```

### 2.3. Проверка Velocity метрик

**Проверьте, что в `velocityMetrics` есть данные:**

```json
{
  "velocityMetrics": [
    {
      "openTime": "2025-01-12T10:00:00+03:00",
      "priceVelocity": 0.15,      // Скорость изменения цены (%)
      "priceAcceleration": 0.01,   // Ускорение изменения цены
      "volumeVelocity": 5.2,       // Скорость изменения объёма (%)
      "volumeAcceleration": 0.5    // Ускорение изменения объёма
    },
    ...
  ]
}
```

**Что проверить:**
- ✅ Массив `velocityMetrics` не пустой
- ✅ Поля `priceVelocity`, `priceAcceleration`, `volumeVelocity`, `volumeAcceleration` заполнены
- ✅ Значения выглядят разумно (priceVelocity обычно от -10% до +10%, volumeVelocity может быть больше)

### 2.4. Проверка событий истощения ликвидности

**Проверьте, что в `liquidityDrainEvents` есть данные (если есть значимые события):**

```json
{
  "liquidityDrainEvents": [
    {
      "startTime": "2025-01-12T10:00:00+03:00",
      "endTime": "2025-01-12T10:05:00+03:00",
      "bidDrainSpeedPercentPerMinute": -8.5,  // Отрицательное = уменьшение depth
      "askDrainSpeedPercentPerMinute": -7.2,
      "costToMoveBidVelocityPercentPerMinute": 12.3,  // Положительное = увеличение стоимости
      "costToMoveAskVelocityPercentPerMinute": 11.8,
      "isSignificant": true,
      "triggerReason": "Bid depth drain: -8.50%/min; Ask depth drain: -7.20%/min"
    },
    ...
  ]
}
```

**Что проверить:**
- ✅ Массив `liquidityDrainEvents` может быть пустым (если нет значимых событий)
- ✅ Если есть события, проверьте, что `isSignificant = true` для значимых событий
- ✅ `triggerReason` содержит описание причины детекции

---

## Шаг 3: Проверка базы данных

### ⚠️ Важно: Когда данные сохраняются в БД

**Velocity метрики и события истощения ликвидности сохраняются в базу данных автоматически:**
- ✅ При каждом запросе к API `/api/dashboard`
- ✅ Если есть данные для расчёта (минимум 3 свечи для velocity метрик)
- ✅ Данные сохраняются с помощью `Upsert` (обновляются, если уже существуют)

**Чтобы увидеть данные в БД:**
1. Соберите свечи через форму "Сбор данных"
2. Сделайте запрос к API `/api/dashboard` (через браузер или API)
3. Данные автоматически сохранятся в таблицы `VelocityMetrics` и `LiquidityDrainEvents`

### 4.1. Проверка таблицы VelocityMetrics (для растущих токенов)

**Шаг 1: Выберите токен для проверки**

Используйте токен из автоматически выбранных (см. логи или базу данных).

```sql
-- Список токенов, для которых есть snapshots (автоматически выбранные)
SELECT DISTINCT "Symbol" FROM "OrderBookDepthSnapshots" ORDER BY "Symbol";

-- Выберите один токен из списка и используйте его в запросах ниже
```

**Шаг 2: Проверка количества записей**

```sql
-- Замените 'SYMBOL' на токен из списка выше
SELECT COUNT(*) FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL' AND "Interval" = '60';

-- Просмотр последних записей
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "OpenTime",
    "PriceVelocity",
    "PriceAcceleration",
    "VolumeVelocity",
    "VolumeAcceleration",
    "CreatedAtUtc"
FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL' AND "Interval" = '60'  -- Замените 'SYMBOL'
ORDER BY "OpenTime" DESC
LIMIT 10;
```

**Ожидаемый результат:**
- ✅ Должны быть записи в таблице (после запроса к dashboard API)
- ✅ Значения velocity метрик должны быть заполнены
- ✅ PriceVelocity обычно в диапазоне -10% до +10%
- ✅ VolumeVelocity может быть больше (от -50% до +500%)
- ✅ `CreatedAtUtc` показывает время сохранения записи

**Если данных нет:**
1. Убедитесь, что вы сделали запрос к `/api/dashboard` (через браузер или API)
2. Проверьте, что есть минимум 3 свечи для расчёта velocity метрик
3. Проверьте логи на наличие ошибок сохранения

### 4.2. Проверка таблицы LiquidityDrainEvents (для растущих токенов)

```sql
-- Проверка количества событий для конкретного токена
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT COUNT(*) FROM "LiquidityDrainEvents"
WHERE "Symbol" = 'SYMBOL';  -- Замените 'SYMBOL'

-- Просмотр значимых событий
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "StartTimeUtc",
    "EndTimeUtc",
    "BidDrainSpeedPercentPerMinute",
    "AskDrainSpeedPercentPerMinute",
    "CostToMoveBidVelocityPercentPerMinute",
    "CostToMoveAskVelocityPercentPerMinute",
    "IsSignificant",
    "TriggerReason",
    "CreatedAtUtc"
FROM "LiquidityDrainEvents"
WHERE "Symbol" = 'SYMBOL' AND "IsSignificant" = true  -- Замените 'SYMBOL'
ORDER BY "StartTimeUtc" DESC
LIMIT 10;
```

**Ожидаемый результат:**
- ✅ Могут быть записи, если обнаружены значимые события истощения ликвидности
- ✅ Если записей нет - это нормально, если не было значимых событий
- ✅ Значимое событие определяется порогом: drain speed <= -5%/мин или cost-to-move velocity >= 5%/мин
- ✅ `CreatedAtUtc` показывает время сохранения записи

**Важно:**
- События сохраняются только если они **значимые** (`IsSignificant = true`)
- Для анализа нужны `OrderBookDepthSnapshots` (собираются фоновым сервисом)
- Если snapshots нет, событий тоже не будет
- Если есть события, проверьте, что `IsSignificant = true` для значимых
- `TriggerReason` содержит описание причины детекции события

### 4.3. Специальный анализ для растущих токенов

**Для токенов с ростом особенно интересно проверить:**

```sql
-- Сначала узнайте, какие токены выбраны автоматически
SELECT DISTINCT "Symbol" FROM "OrderBookDepthSnapshots" ORDER BY "Symbol";

-- Затем используйте один из токенов в запросах ниже
-- Найти свечи с наибольшим Price Velocity (сильнейший рост)
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "Symbol",
    "OpenTime",
    "PriceVelocity",
    "PriceAcceleration",
    "VolumeVelocity",
    "VolumeAcceleration"
FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL'  -- Замените на токен из автоматически выбранных
ORDER BY "PriceVelocity" DESC
LIMIT 10;

-- Найти периоды с ускорением роста (Price Acceleration > 1%)
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "Symbol",
    "OpenTime",
    "PriceVelocity",
    "PriceAcceleration",
    "VolumeVelocity"
FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL'  -- Замените на токен из автоматически выбранных
    AND "PriceAcceleration" > 1.0  -- Сильное ускорение
ORDER BY "PriceAcceleration" DESC
LIMIT 10;

-- Найти всплески объёма (Volume Velocity > 100%)
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    "Symbol",
    "OpenTime",
    "PriceVelocity",
    "VolumeVelocity",
    "VolumeAcceleration"
FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL'  -- Замените на токен из автоматически выбранных
    AND "VolumeVelocity" > 100.0  -- Всплеск объёма более 100%
ORDER BY "VolumeVelocity" DESC
LIMIT 10;

-- Корреляция между Price Velocity и Volume Velocity
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    AVG("PriceVelocity") as avg_price_velocity,
    AVG("VolumeVelocity") as avg_volume_velocity,
    COUNT(*) as total_candles,
    SUM(CASE WHEN "PriceVelocity" > 0 THEN 1 ELSE 0 END) as growing_candles,
    SUM(CASE WHEN "PriceVelocity" < 0 THEN 1 ELSE 0 END) as falling_candles
FROM "VelocityMetrics"
WHERE "Symbol" = 'SYMBOL';  -- Замените на токен из автоматически выбранных
```

**Интерпретация результатов:**
- Если `avg_price_velocity > 0` → токен в целом растёт
- Если `avg_volume_velocity > 50` → высокий объём торговли
- Если `growing_candles > falling_candles` → больше растущих свечей

### 4.4. Проверка статистики

```sql
-- Статистика по Velocity метрикам
SELECT 
    COUNT(*) as total_metrics,
    AVG("PriceVelocity") as avg_price_velocity,
    AVG("PriceAcceleration") as avg_price_acceleration,
    AVG("VolumeVelocity") as avg_volume_velocity,
    AVG("VolumeAcceleration") as avg_volume_acceleration,
    MIN("PriceVelocity") as min_price_velocity,
    MAX("PriceVelocity") as max_price_velocity
FROM "VelocityMetrics"
WHERE "Symbol" = 'BTCUSDT' AND "Interval" = '60';
```

**Ожидаемый результат:**
- Статистика должна быть рассчитана корректно
- Средние значения должны быть близки к нулю (если рынок стабильный)
- Max и Min значения показывают диапазон изменений

---

## Шаг 4: Проверка корректности расчётов

### 4.1. Проверка Price Velocity

**Price Velocity** = процентное изменение цены за период свечи

**Ручная проверка:**
```sql
-- Сначала узнайте, какие токены выбраны автоматически
SELECT DISTINCT "Symbol" FROM "OrderBookDepthSnapshots" ORDER BY "Symbol";

-- Сравнение Price Velocity с фактическим изменением цены
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    c."OpenTime",
    c."Close" as current_close,
    LAG(c."Close") OVER (ORDER BY c."OpenTime") as previous_close,
    (c."Close" - LAG(c."Close") OVER (ORDER BY c."OpenTime")) / LAG(c."Close") OVER (ORDER BY c."OpenTime") * 100 as manual_velocity,
    vm."PriceVelocity" as calculated_velocity,
    ABS((c."Close" - LAG(c."Close") OVER (ORDER BY c."OpenTime")) / LAG(c."Close") OVER (ORDER BY c."OpenTime") * 100 - vm."PriceVelocity") as difference
FROM "Candles" c
INNER JOIN "VelocityMetrics" vm ON c."Id" = vm."CandleId"
WHERE c."Symbol" = 'SYMBOL' AND c."Interval" = '60'  -- Замените 'SYMBOL' на токен из автоматически выбранных
ORDER BY c."OpenTime"
LIMIT 20;
```

**Ожидаемый результат:**
- `difference` должен быть близок к 0 (допустимая погрешность < 0.01%)
- `manual_velocity` и `calculated_velocity` должны совпадать

### 4.2. Проверка Price Acceleration

**Price Acceleration** = изменение Price Velocity относительно предыдущей свечи

**Ручная проверка:**
```sql
-- Сначала узнайте, какие токены выбраны автоматически
SELECT DISTINCT "Symbol" FROM "OrderBookDepthSnapshots" ORDER BY "Symbol";

-- Проверка Price Acceleration
-- Замените 'SYMBOL' на токен из автоматически выбранных
SELECT 
    vm1."OpenTime" as time1,
    vm1."PriceVelocity" as velocity1,
    vm2."OpenTime" as time2,
    vm2."PriceVelocity" as velocity2,
    vm2."PriceAcceleration" as calculated_acceleration,
    (vm2."PriceVelocity" - vm1."PriceVelocity") as manual_acceleration,
    ABS(vm2."PriceAcceleration" - (vm2."PriceVelocity" - vm1."PriceVelocity")) as difference
FROM "VelocityMetrics" vm1
INNER JOIN "VelocityMetrics" vm2 ON vm2."OpenTime" = (
    SELECT MIN(vm3."OpenTime")
    FROM "VelocityMetrics" vm3
    WHERE vm3."Symbol" = vm1."Symbol"
      AND vm3."Interval" = vm1."Interval"
      AND vm3."OpenTime" > vm1."OpenTime"
)
WHERE vm1."Symbol" = 'SYMBOL' AND vm1."Interval" = '60'  -- Замените 'SYMBOL' на токен из автоматически выбранных
ORDER BY vm1."OpenTime"
LIMIT 10;
```

**Ожидаемый результат:**
- `difference` должен быть близок к 0
- `calculated_acceleration` и `manual_acceleration` должны совпадать

---

## Шаг 5: Тестирование на различных сценариях

### 5.1. Тест с быстрым ростом цены (памп)

**Система автоматически выбирает растущие токены!** Используйте токены из автоматически выбранных.

1. Проверьте логи или базу данных, чтобы узнать список автоматически выбранных растущих токенов
2. Выберите токен из списка (предпочтительно с наибольшим ростом)
3. Соберите данные для этого токена (свечи через форму "Сбор данных")
4. Запросите dashboard для этого токена
5. Проверьте:
   - ✅ `PriceVelocity` должен быть положительным и большим (например, > 2%)
   - ✅ `PriceAcceleration` может быть положительным (ускорение роста)
   - ✅ `VolumeVelocity` должен быть положительным и большим (всплеск объёма)
   - ✅ `VolumeAcceleration` может быть положительным

### 5.2. Тест с падением цены (дамп)

1. Найдите тикер, который недавно упал на 10%+ за короткое время
2. Соберите данные для этого тикера
3. Запросите dashboard
4. Проверьте:
   - ✅ `PriceVelocity` должен быть отрицательным (например, < -2%)
   - ✅ `PriceAcceleration` может быть отрицательным (ускорение падения)
   - ✅ `VolumeVelocity` может быть положительным (увеличение объёма при падении)

### 5.3. Тест с истощением ликвидности

1. Найдите период, когда был памп/дамп
2. Убедитесь, что есть snapshots стакана для этого периода
3. Запросите dashboard
4. Проверьте:
   - ✅ `liquidityDrainEvents` содержит события перед пампом/дампом
   - ✅ `BidDrainSpeedPercentPerMinute` или `AskDrainSpeedPercentPerMinute` отрицательные (уменьшение depth)
   - ✅ `CostToMoveBidVelocityPercentPerMinute` или `CostToMoveAskVelocityPercentPerMinute` положительные (увеличение стоимости)

---

## Шаг 6: Проверка через веб-интерфейс

### 6.1. Откройте главную страницу

1. Откройте: `https://localhost:7122`
2. В форме "Построить дашборд" укажите:
   - **Символ**: используйте токен из автоматически выбранных (например, `SOLUSDT`, `DOGEUSDT`)
   - **Интервал**: `60`
   - **Начальное время**: выберите период с данными
   - **Конечное время**: текущее время
3. Нажмите **"Построить дашборд"**

### 6.2. Проверьте данные в консоли браузера

1. Откройте DevTools (F12)
2. Перейдите на вкладку **Console**
3. Найдите запрос к `/api/dashboard`
4. Проверьте ответ:
   - ✅ Поле `velocityMetrics` присутствует и не пустое
   - ✅ Поле `liquidityDrainEvents` присутствует
   - ✅ Поле `statistics` содержит новые поля velocity метрик

### 6.3. Проверьте данные в Network tab

1. Откройте DevTools (F12)
2. Перейдите на вкладку **Network**
3. Найдите запрос к `/api/dashboard`
4. Откройте ответ (Response)
5. Проверьте структуру JSON

---

## Шаг 7: Проверка производительности

### 7.1. Измерьте время ответа

```bash
# Замер времени ответа через curl
# Замените 'SYMBOL' на токен из автоматически выбранных
time curl -k "https://localhost:7122/api/dashboard?symbol=SYMBOL&interval=60&lookbackHours=24" > /dev/null
```

**Ожидаемый результат:**
- Время ответа должно быть < 2 секунд (для 100 свечей)
- При увеличении количества данных время может увеличиться, но должно оставаться разумным (< 5 секунд)

### 7.2. Проверьте использование памяти

1. Откройте Task Manager (Windows) или Activity Monitor (Mac)
2. Найдите процесс `dotnet` или `BybitAnalytics.Api`
3. Проверьте использование памяти
4. Выполните несколько запросов к dashboard
5. Проверьте, что память не растёт постоянно (нет утечек)

---

## Шаг 8: Проверка обработки ошибок

### 8.1. Тест с несуществующим тикером

```bash
curl -k "https://localhost:7122/api/dashboard?symbol=INVALID&interval=60&lookbackHours=24"
```

**Ожидаемый результат:**
- Должен вернуться пустой ответ или ошибка 404/400
- В логах не должно быть критических ошибок

### 8.2. Тест с недостаточным количеством данных

```bash
# Запрос для тикера с малым количеством свечей (< 3)
curl -k "https://localhost:7122/api/dashboard?symbol=RAREUSDT&interval=60&lookbackHours=24"
```

**Ожидаемый результат:**
- Должен вернуться пустой массив `velocityMetrics` (нельзя рассчитать без 3+ свечей)
- В логах не должно быть ошибок

### 8.3. Тест с отсутствующими snapshots стакана

```bash
# Запрос для тикера без snapshots стакана
curl -k "https://localhost:7122/api/dashboard?symbol=BTCUSDT&interval=60&lookbackHours=24"
```

**Ожидаемый результат:**
- Должен вернуться пустой массив `liquidityDrainEvents` (нельзя рассчитать без snapshots)
- В логах не должно быть ошибок

---

## Шаг 9: Проверка логирования

### 9.1. Проверьте логи приложения

1. Откройте файл логов: `src/BybitAnalytics.Api/Logs/api-*.log`
2. Найдите записи, связанные с velocity метриками:
   - `"Вычислено {Count} velocity метрик"`
   - `"Обнаружено {Count} событий истощения ликвидности"`
3. Проверьте, что нет ошибок:
   - `ERROR` или `ERR` в логах
   - Исключения (exceptions)

### 9.2. Проверьте консольные логи

При запуске приложения проверьте консоль на наличие:
- ✅ Успешных запросов к API
- ✅ Отсутствие ошибок при расчёте метрик
- ✅ Отсутствие таймаутов

---

## Возможные проблемы и решения

### Проблема 1: `velocityMetrics` пустой массив

**Причины:**
- Недостаточно свечей (< 3)
- Не были собраны данные

**Решение:**
1. Соберите больше данных (минимум 3 свечи)
2. Проверьте, что данные действительно в базе:
   ```sql
   SELECT COUNT(*) FROM "Candles" WHERE "Symbol" = 'BTCUSDT' AND "Interval" = '60';
   ```

### Проблема 2: `liquidityDrainEvents` пустой массив

**Причины:**
- Недостаточно snapshots стакана (< 10)
- Нет значимых событий истощения ликвидности

**Решение:**
1. Убедитесь, что фоновый сервис работает (`OrderBookIngestion.Enabled = true`)
2. Подождите несколько минут, чтобы собрались snapshots
3. Проверьте, что есть snapshots в базе:
   ```sql
   -- Замените 'SYMBOL' на токен из автоматически выбранных
   SELECT COUNT(*) FROM "OrderBookDepthSnapshots" WHERE "Symbol" = 'SYMBOL';
   ```
4. Это нормально, если событий нет - не все периоды имеют значимое истощение ликвидности

### Проблема 3: Неправильные значения velocity метрик

**Причины:**
- Ошибка в расчёте
- Проблемы с данными

**Решение:**
1. Проверьте расчёты вручную через SQL (см. Шаг 4)
2. Убедитесь, что свечи упорядочены по времени
3. Проверьте, что нет дубликатов свечей

### Проблема 4: Медленный ответ API

**Причины:**
- Большой объём данных
- Неэффективные запросы

**Решение:**
1. Ограничьте период запроса (меньше `lookbackHours`)
2. Проверьте индексы в базе данных:
   ```sql
   \d+ "VelocityMetrics"
   \d+ "LiquidityDrainEvents"
   ```

---

## Быстрая проверка (чек-лист)

- [ ] Приложение запущено и работает
- [ ] Собраны данные для тестирования (минимум 50 свечей)
- [ ] API endpoint `/api/dashboard` возвращает данные
- [ ] Поле `velocityMetrics` присутствует и не пустое
- [ ] Поле `liquidityDrainEvents` присутствует (может быть пустым)
- [ ] Поле `statistics` содержит новые velocity метрики
- [ ] Таблица `VelocityMetrics` содержит записи в базе данных
- [ ] Таблица `LiquidityDrainEvents` может содержать записи (если есть значимые события)
- [ ] Нет ошибок в логах
- [ ] Время ответа API разумное (< 5 секунд)

---

## Дополнительные тесты

### Тест с разными интервалами

```bash
# 1-минутный интервал
curl -k "https://localhost:7122/api/dashboard?symbol=BTCUSDT&interval=1&lookbackHours=2"

# 5-минутный интервал
# Замените 'SYMBOL' на токен из автоматически выбранных
curl -k "https://localhost:7122/api/dashboard?symbol=SYMBOL&interval=5&lookbackHours=6"

# 1-часовой интервал
curl -k "https://localhost:7122/api/dashboard?symbol=BTCUSDT&interval=60&lookbackHours=24"
```

### Тест с разными тикерами

```bash
# Попробуйте разные тикеры
# Используйте токены из автоматически выбранных
# curl -k "https://localhost:7122/api/dashboard?symbol=SOLUSDT&interval=60&lookbackHours=24"
# curl -k "https://localhost:7122/api/dashboard?symbol=DOGEUSDT&interval=60&lookbackHours=24"
```

---

## Сводная таблица интерпретации метрик для растущих токенов ⭐

### Для растущих токенов (Price Velocity > 0)

| Метрика | Значение | Интерпретация |
|---------|----------|---------------|
| **Price Velocity** | 0% - 1% | Слабый рост |
| | 1% - 3% | Умеренный рост |
| | 3% - 5% | Сильный рост |
| | > 5% | Очень сильный рост (возможен pump) |
| **Price Acceleration** | < -0.5% | Замедление роста (коррекция) |
| | -0.5% - 0.5% | Стабильный рост |
| | 0.5% - 1.5% | Ускоряющийся рост |
| | > 1.5% | Сильное ускорение (осторожно!) |
| **Volume Velocity** | 0% - 20% | Нормальный объём |
| | 20% - 50% | Повышенный объём |
| | 50% - 100% | Высокий объём (интерес) |
| | > 100% | Очень высокий объём (возможен pump) |
| **Volume Acceleration** | < 0 | Объём уменьшается |
| | 0 - 30% | Стабильный рост объёма |
| | 30% - 60% | Ускоряющийся рост объёма |
| | > 60% | Сильное ускорение объёма |

### Комбинации метрик (паттерны)

| Паттерн | Price Velocity | Price Acceleration | Volume Velocity | Значение |
|---------|----------------|-------------------|-----------------|----------|
| **Органичный рост** | 0.5% - 2% | ~0 | 20% - 50% | Здоровый рост |
| **Ускоряющийся рост** | 1% - 3% | > 0.5% | 50% - 100% | Рост набирает обороты |
| **Pump** | > 3% | > 1% | > 100% | Возможная манипуляция |
| **Коррекция** | < 0 | < 0 | переменный | Временный спад |

### Что искать в растущих токенах

**✅ Признаки здорового роста:**
- Price Velocity: 0.5% - 2%
- Price Acceleration: близко к 0 (стабильный рост)
- Volume Velocity: 20% - 50%
- Volume Acceleration: низкая или отрицательная

**⚠️ Признаки возможного pump:**
- Price Velocity: > 3%
- Price Acceleration: > 1% (ускорение роста)
- Volume Velocity: > 100% (всплеск объёма)
- Volume Acceleration: > 50% (ускорение объёма)
- Liquidity Drain Events: присутствуют (активные покупки)

**📊 Признаки истощения ликвидности (при pump):**
- BidDrainSpeed < -5%/мин (истощение bid ликвидности)
- CostToMoveBidVelocity > 5%/мин (рост стоимости покупки)
- IsSignificant = true (значимое событие)

---

## Заключение

После выполнения всех проверок вы должны убедиться, что:
1. ✅ Velocity метрики рассчитываются корректно
2. ✅ Анализ истощения ликвидности работает правильно
3. ✅ Данные сохраняются в базу данных
4. ✅ API возвращает все необходимые данные
5. ✅ Нет ошибок и проблем с производительностью

Если все проверки пройдены успешно, система готова к использованию! 🎉

