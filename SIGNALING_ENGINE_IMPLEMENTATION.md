# Реализация Rule-based Signaling Engine

## ✅ Что реализовано

### 1. Базовая инфраструктура сигналов

#### Модели и типы:
- ✅ `SignalLevel` enum (Observation, Warning, Entry)
- ✅ `PumpSignal` модель для хранения сигналов
- ✅ `SignalRuleContext` - контекст для оценки правил
- ✅ `SignalRuleResult` - результат оценки правила
- ✅ `ISignalRule` - интерфейс для правил
- ✅ `SignalRuleEngine` - движок для оценки всех правил

#### Репозиторий:
- ✅ `IPumpSignalRepository` - интерфейс репозитория
- ✅ `PumpSignalRepository` - реализация репозитория
- ✅ Конфигурация в `AnalyticsDbContext`
- ✅ Миграция `AddPumpSignals`

### 2. Правила детекции

#### Реализованные правила:
- ✅ **LiquiditySqueezeRule** - детекция сжатия ликвидности
  - Анализирует события истощения ликвидности
  - Определяет уровень сигнала на основе скорости истощения depth
  - Учитывает скорость изменения cost-to-move
  
- ✅ **VolumeDivergenceRule** - детекция расхождения объёмов
  - Анализирует аномалии объёма (Z-score)
  - Проверяет, что цена не изменилась значительно (расхождение)
  - Определяет уровень сигнала на основе Z-score
  
- ✅ **PriceVelocitySpikeRule** - детекция всплеска скорости цены
  - Анализирует velocity метрики
  - Проверяет скорость и ускорение изменения цены
  - Требует подтверждения объёмом для Entry уровня

#### Пороговые значения:

**LiquiditySqueezeRule:**
- Observation: -3%/мин истощения depth
- Warning: -5%/мин истощения depth
- Entry: -8%/мин истощения depth + рост cost-to-move >= 10%/мин

**VolumeDivergenceRule:**
- Observation: Z-score >= 2.5
- Warning: Z-score >= 3.5
- Entry: Z-score >= 5.0

**PriceVelocitySpikeRule:**
- Observation: Price Velocity >= 2%/период + подтверждение объёмом
- Warning: Price Velocity >= 4%/период + подтверждение объёмом
- Entry: Price Velocity >= 6%/период + Price Acceleration >= 2%/период² + подтверждение объёмом

### 3. Интеграция

- ✅ Регистрация правил в DI (`DependencyInjection.cs`)
- ✅ Регистрация репозитория в DI
- ✅ Интеграция `SignalRuleEngine` в `DashboardQueryService`
- ✅ Добавление сигналов в `DashboardResponse`
- ✅ Автоматическая генерация и сохранение сигналов при запросе дашборда

---

## 📊 Структура данных

### Таблица PumpSignals

```sql
CREATE TABLE "PumpSignals" (
    "Id" UUID PRIMARY KEY,
    "Symbol" VARCHAR(64) NOT NULL,
    "Level" INTEGER NOT NULL,  -- 1=Observation, 2=Warning, 3=Entry
    "DetectedAtUtc" TIMESTAMP WITH TIME ZONE NOT NULL,
    "StartTimeUtc" TIMESTAMP WITH TIME ZONE NOT NULL,
    "EndTimeUtc" TIMESTAMP WITH TIME ZONE,
    "RuleName" VARCHAR(128) NOT NULL,
    "Reason" VARCHAR(1024) NOT NULL,
    "Confidence" NUMERIC(5,2) NOT NULL,  -- 0-100
    "MetricsJson" TEXT,
    "IsConfirmed" BOOLEAN,
    "ConfirmedAtUtc" TIMESTAMP WITH TIME ZONE,
    "CreatedAtUtc" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW()
);

CREATE INDEX ON "PumpSignals" ("Symbol", "DetectedAtUtc");
CREATE INDEX ON "PumpSignals" ("Symbol", "Level", "DetectedAtUtc");
CREATE INDEX ON "PumpSignals" ("DetectedAtUtc");
```

---

## 🔄 Как это работает

### Процесс генерации сигналов:

1. **Запрос дашборда** → `DashboardQueryService.GetAsync()`
2. **Загрузка данных:**
   - Свечи (Candles)
   - Аномалии объёма (VolumeAnomalies)
   - Velocity метрики
   - События истощения ликвидности (LiquidityDrainEvents)
   - OrderBookDepthSnapshots
3. **Создание контекста** → `SignalRuleContext` со всеми данными
4. **Оценка правил** → `SignalRuleEngine.EvaluateAllRulesAsync()`
   - Параллельная оценка всех правил
   - Каждое правило анализирует контекст и возвращает результат
5. **Генерация сигналов** → Создание `PumpSignal` из результатов правил
6. **Сохранение** → Сигналы сохраняются в базу данных
7. **Возврат** → Сигналы включаются в `DashboardResponse`

---

## 📝 Примеры использования

### Через API:

```bash
# Запрос дашборда автоматически генерирует сигналы
GET /api/dashboard?symbol=SOLUSDT&interval=60&lookbackHours=24
```

**Ответ включает:**
```json
{
  "pumpSignals": [
    {
      "id": "...",
      "detectedAt": "2025-01-15T10:30:00+03:00",
      "startTime": "2025-01-15T10:25:00+03:00",
      "level": 3,  // Entry
      "ruleName": "PriceVelocitySpike",
      "reason": "Критический всплеск скорости цены: рост 6.5%/период, ускорение 2.3%/период², объём +120%",
      "confidence": 87.5,
      "isConfirmed": null
    }
  ]
}
```

### Через SQL:

```sql
-- Все сигналы для токена
SELECT * FROM "PumpSignals" 
WHERE "Symbol" = 'SOLUSDT' 
ORDER BY "DetectedAtUtc" DESC;

-- Только Entry сигналы
SELECT * FROM "PumpSignals" 
WHERE "Symbol" = 'SOLUSDT' AND "Level" = 3
ORDER BY "DetectedAtUtc" DESC;

-- Подтвердить сигнал
UPDATE "PumpSignals" 
SET "IsConfirmed" = true, "ConfirmedAtUtc" = NOW() 
WHERE "Id" = '...';
```

---

## 🎯 Следующие шаги

### Что осталось реализовать:

1. **WhaleAccumulationRule** (опционально)
   - Анализ крупных ордеров в стакане
   - Отслеживание изменений крупных позиций

2. **Отображение сигналов на дашборде**
   - Добавить визуализацию сигналов на графиках
   - Показывать сигналы разных уровней разными цветами
   - Добавить таблицу сигналов

3. **Telegram алерты**
   - Отправка уведомлений о сигналах уровня Entry
   - Настройка подписок пользователей

4. **Backtesting**
   - Проверка эффективности правил на исторических данных
   - Расчёт метрик (Precision, Recall, Lead Time)

---

## ⚙️ Настройка порогов

Пороговые значения можно настроить, изменив константы в классах правил:

- `LiquiditySqueezeRule.cs` - пороги истощения ликвидности
- `VolumeDivergenceRule.cs` - пороги Z-score
- `PriceVelocitySpikeRule.cs` - пороги скорости и ускорения цены

В будущем можно вынести эти значения в конфигурацию (`appsettings.json`).

---

## 📈 Метрики сигналов

Каждый сигнал содержит:
- **Level** - уровень сигнала (1-3)
- **Confidence** - уверенность (0-100)
- **Reason** - описание причины
- **MetricsJson** - дополнительные метрики в JSON формате

**Интерпретация уровней:**
- **Observation (1)** - слабый сигнал, начало накопления, требуется мониторинг
- **Warning (2)** - средний сигнал, активная фаза, комбинация индикаторов
- **Entry (3)** - сильный сигнал, готовность к пампу, высокая вероятность события

---

## ✅ Готово к использованию

Система сигналов полностью интегрирована и готова к использованию. При каждом запросе дашборда автоматически:
1. Анализируются все доступные метрики
2. Оцениваются все правила
3. Генерируются сигналы
4. Сигналы сохраняются в базу данных
5. Сигналы возвращаются в ответе API

**Для применения миграции:**
```bash
cd src/BybitAnalytics.Api
dotnet ef database update
```

