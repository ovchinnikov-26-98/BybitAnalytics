# Инструкция по сбору данных стакана для анализа Velocity метрик

## Важно: Два типа данных стакана

В системе есть **два типа** данных стакана:

### 1. OrderBookSnapshot (простой snapshot)
- Собирается **вручную** через форму "Сбор данных" (чекбокс "Ордербук")
- Используется для базового анализа
- Содержит: best bid/ask, spread, imbalance

### 2. OrderBookDepthSnapshot (детальные snapshots)
- Собираются **автоматически** фоновым сервисом
- Используются для анализа истощения ликвидности
- Содержат: depth на уровнях 0.1%, 0.5%, 1%, cost-to-move, полный стакан (JSON)

---

## Для анализа Velocity метрик нужно:

### ✅ Свечи (Candles)
- Собираются через форму "Сбор данных"
- Нужно минимум 3 свечи для расчёта velocity метрик
- Чем больше свечей, тем лучше анализ

### ✅ OrderBookDepthSnapshots (для Liquidity Drain)
- Собираются **автоматически** фоновым сервисом
- Нужно минимум 10-20 snapshots для анализа истощения ликвидности
- Фоновый сервис работает каждые 3 секунды

---

## Шаг 1: Проверка работы фонового сервиса

### 1.1. Проверьте конфигурацию

Откройте `src/BybitAnalytics.Api/appsettings.Development.json`:

```json
{
  "OrderBookIngestion": {
    "Enabled": true,  // ← Должно быть true
    "IntervalSeconds": 3,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT" ]
  },
  "TokenSelection": {
    "Enabled": true,  // ← Автоматический подбор тикеров
    "TopCount": 10
  }
}
```

**Убедитесь, что:**
- ✅ `OrderBookIngestion.Enabled = true`
- ✅ `TokenSelection.Enabled = true` (для автоматического подбора тикеров)

### 1.2. Запустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### 1.3. Проверьте логи

В консоли или в файле `Logs/api-*.log` должны быть записи:

```
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

**Эти логи должны повторяться каждые 3 секунды.**

### 1.4. Проверьте базу данных

```sql
-- Проверка количества OrderBookDepthSnapshots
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
- Должны быть записи для тикеров из конфигурации
- Записи должны появляться каждые 3 секунды
- За 1 минуту должно быть примерно 20 snapshots для каждого тикера

---

## Шаг 2: Сбор свечей для Velocity метрик

### 2.1. Через веб-интерфейс

1. Откройте `https://localhost:7122`
2. В форме **"Сбор данных"** укажите:
   - **Тикер**: `BTCUSDT`
   - **Интервал (мин)**: `60`
   - **Начать с (UTC)**: выберите время 2-3 дня назад
   - **Закончить (UTC)**: выберите текущее время
   - ✅ **Ордербук** (чекбокс включён) - это собирает простой snapshot
3. Нажмите **"Собрать данные"**

**Ожидаемый результат:**
- Сообщение об успехе: "Свечей: N, ордербуков: 1, аномалий: M"

### 2.2. Через API

```bash
curl -X POST "https://localhost:7122/api/marketdata/ingest" \
  -H "Content-Type: application/json" \
  -k \
  -d '{
    "symbol": "BTCUSDT",
    "interval": "60",
    "startTime": "2025-01-10T00:00:00+03:00",
    "endTime": "2025-01-13T00:00:00+03:00",
    "includeOrderBookSnapshot": true
  }'
```

---

## Шаг 3: Проверка наличия данных

### 3.1. Проверка свечей

```sql
-- Проверка количества свечей
SELECT COUNT(*) FROM "Candles" 
WHERE "Symbol" = 'BTCUSDT' AND "Interval" = '60';
```

**Нужно минимум:** 3 свечи (для расчёта velocity метрик)

### 3.2. Проверка OrderBookDepthSnapshots

```sql
-- Проверка snapshots стакана для анализа истощения ликвидности
SELECT 
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot,
    EXTRACT(EPOCH FROM (MAX("CapturedAtUtc") - MIN("CapturedAtUtc"))) / 60 as duration_minutes
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT';
```

**Нужно минимум:** 10-20 snapshots для анализа истощения ликвидности

**Если snapshots нет:**
1. Проверьте, что фоновый сервис включён (`OrderBookIngestion.Enabled = true`)
2. Подождите несколько минут (сервис собирает каждые 3 секунды)
3. Проверьте логи на наличие ошибок

---

## Шаг 4: Запуск анализа

### 4.1. Через веб-интерфейс

1. Откройте `https://localhost:7122`
2. В форме **"Построить дашборд"** укажите:
   - **Тикер**: `BTCUSDT`
   - **Интервал (мин)**: `60`
   - **Анализ, часов**: `24` (или выберите конкретный период)
3. Нажмите **"Обновить дашборд"**

### 4.2. Через API

```bash
curl -k "https://localhost:7122/api/dashboard?symbol=BTCUSDT&interval=60&lookbackHours=24" | jq .
```

### 4.3. Проверка ответа

В ответе должны быть:
- ✅ `velocityMetrics` - массив с velocity метриками (не пустой, если есть 3+ свечи)
- ✅ `liquidityDrainEvents` - массив с событиями истощения ликвидности (может быть пустым)
- ✅ `statistics` - содержит средние velocity метрики

---

## Важные замечания

### OrderBookDepthSnapshots собираются автоматически

**Не нужно** собирать их вручную через форму. Они собираются автоматически фоновым сервисом:
- Каждые 3 секунды (настраивается в `IntervalSeconds`)
- Для тикеров из `OrderBookIngestion.Symbols` + автоматически выбранных топ-тикеров
- Сохраняются в таблицу `OrderBookDepthSnapshots`

### Что собирается через форму "Сбор данных"

- ✅ **Свечи (Candles)** - нужно для velocity метрик
- ✅ **OrderBookSnapshot** (простой) - используется для базового анализа
- ❌ **OrderBookDepthSnapshot** - НЕ собирается через форму, только фоновым сервисом

### Для полного анализа нужно:

1. **Свечи** → через форму "Сбор данных" (для velocity метрик)
2. **OrderBookDepthSnapshots** → автоматически фоновым сервисом (для анализа истощения ликвидности)

---

## Если OrderBookDepthSnapshots не собираются

### Проблема 1: Фоновый сервис не запускается

**Проверьте:**
1. `OrderBookIngestion.Enabled = true` в конфигурации
2. Приложение запущено
3. Нет ошибок в логах при запуске

**Решение:**
```bash
# Проверьте логи при запуске
# Должны быть записи:
# [INF] Starting order book depth ingestion for {Count} symbols, interval {Interval}s.
```

### Проблема 2: Нет символов для сбора

**Проверьте:**
1. `OrderBookIngestion.Symbols` не пустой ИЛИ
2. `TokenSelection.Enabled = true` для автоматического подбора

**Решение:**
```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT" ]  // ← Убедитесь, что есть тикеры
  },
  "TokenSelection": {
    "Enabled": true  // ← Или включите автоматический подбор
  }
}
```

### Проблема 3: Snapshots не сохраняются

**Проверьте:**
1. Подключение к базе данных работает
2. Таблица `OrderBookDepthSnapshots` существует
3. Нет ошибок в логах

**Решение:**
```sql
-- Проверка существования таблицы
SELECT EXISTS (
    SELECT 1 FROM information_schema.tables 
    WHERE table_name = 'OrderBookDepthSnapshots'
);
```

---

## Быстрая проверка (SQL)

```sql
-- Полная проверка наличия данных для анализа
SELECT 
    'Candles' as data_type,
    COUNT(*) as count,
    MIN("OpenTime") as first_record,
    MAX("OpenTime") as last_record
FROM "Candles"
WHERE "Symbol" = 'BTCUSDT' AND "Interval" = '60'

UNION ALL

SELECT 
    'OrderBookDepthSnapshots' as data_type,
    COUNT(*) as count,
    MIN("CapturedAtUtc") as first_record,
    MAX("CapturedAtUtc") as last_record
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT';

-- Если Candles.Count >= 3 → можно рассчитывать velocity метрики
-- Если OrderBookDepthSnapshots.Count >= 10 → можно анализировать истощение ликвидности
```

---

## Итоговая схема

```
┌─────────────────────────────────────────────────┐
│  Сбор данных для Velocity метрик                │
└─────────────────────────────────────────────────┘
           │
           ├─── Свечи (Candles)
           │    └─── Через форму "Сбор данных" ✅
           │         └─── Нужно минимум 3 свечи
           │
           └─── OrderBookDepthSnapshots
                └─── Автоматически фоновым сервисом ✅
                     └─── Нужно минимум 10-20 snapshots
                     └─── Проверьте: OrderBookIngestion.Enabled = true
```

---

## Чек-лист готовности к тестированию

- [ ] Фоновый сервис включён (`OrderBookIngestion.Enabled = true`)
- [ ] Приложение запущено
- [ ] В логах есть записи о сборе snapshots каждые 3 секунды
- [ ] Собраны свечи через форму (минимум 3 штуки)
- [ ] В базе есть OrderBookDepthSnapshots (минимум 10 штук)
- [ ] API `/api/dashboard` возвращает velocity метрики

Если все пункты выполнены, можно тестировать! 🚀

