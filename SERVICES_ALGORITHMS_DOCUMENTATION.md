# Подробная документация всех сервисов и алгоритмов BybitAnalytics

## 📋 Содержание

1. [Что было сделано в последней сессии](#что-было-сделано)
2. [Сервисы анализа данных](#сервисы-анализа-данных)
3. [Правила детекции сигналов](#правила-детекции-сигналов)
4. [Фоновые сервисы](#фоновые-сервисы)
5. [Backtesting Engine](#backtesting-engine)
6. [Метрики производительности](#метрики-производительности)
7. [API и мониторинг](#api-и-мониторинг)

---

## 🎯 Что было сделано

### Фаза 1: Оптимизация и настройка (завершена)

1. **Увеличение количества токенов до 100**
   - Обновлена конфигурация `TokenSelection.TopCount: 100`
   - Система теперь обрабатывает 100 топ растущих токенов

2. **Конфигурация порогов правил**
   - Создан `SignalRuleThresholdsOptions` для всех правил
   - Пороги настраиваются через `appsettings.json` без изменения кода
   - Поддержка настройки для каждого правила отдельно

3. **Метрики производительности**
   - Создан `PerformanceMetrics` для сбора статистики
   - Отслеживание времени обработки символов
   - Статистика по правилам (trigger rate)
   - API endpoints для получения метрик

4. **Оптимизация производительности**
   - Параллельная обработка токенов (до 10 одновременно)
   - Использование `SemaphoreSlim` для контроля нагрузки
   - Улучшенное логирование с метриками

5. **Health Checks и Swagger**
   - Health checks для БД и Bybit API
   - Улучшенный Swagger UI с примерами
   - API документация

---

## 🔍 Сервисы анализа данных

### 1. VolumeAnomalyDetector

**Назначение:** Детекция аномальных объёмов торговли на основе статистического анализа.

#### Алгоритм детекции:

**1. Скользящее окно (Sliding Window)**
- Размер окна: 15 свечей (константа `DefaultWindowSize`)
- Используется очередь (`Queue<decimal>`) для эффективного обновления
- Сложность: O(n) вместо O(n²)

**2. Два метода расчёта z-score:**

**Классический метод (Classic):**
```
z-score = (текущий_объём - среднее_по_окну) / стандартное_отклонение
```
- Среднее: `μ = Σ(объёмы) / n`
- Дисперсия: `σ² = Σ(объём - μ)² / n`
- Стандартное отклонение: `σ = √σ²`

**Робастный метод (Robust):**
```
z-score = (текущий_объём - медиана) / MAD_scaled
```
- Медиана: средний элемент отсортированного массива
- MAD (Median Absolute Deviation): `MAD = median(|объём - медиана|)`
- Масштабирование: `MAD_scaled = MAD × 1.4826` (приводит к σ для нормального распределения)

**3. Автоматический выбор метода (Auto):**

Эвристика выбора оптимального метода:
```csharp
outlierRatio = classic_σ / robust_σ
skewness = Σ((объём - μ)³) / (n × σ³) × correction_factor

if (outlierRatio > 2.0 || |skewness| > 1.0)
    → использовать Robust метод
else
    → использовать Classic метод
```

**4. Оптимизация расчёта медианы и MAD:**

Используется алгоритм **QuickSelect** (O(n) в среднем):
- Быстрый выбор k-й порядковой статистики без полной сортировки
- Для медианы: `k = n/2`
- Для MAD: применяется к массиву отклонений

**5. Порог детекции:**
- Z-score ≥ 2.5 → аномалия обнаружена
- Поддержка как положительных, так и отрицательных аномалий

**6. Обработка edge cases:**
- Проверка временных разрывов (gap > 2×интервал)
- Проверка некорректных временных меток
- Обработка пустых окон
- Защита от NaN/Infinity

**Пример работы:**
```
Окно: [100, 120, 110, 105, 115, 108, 112, 109, 111, 107, 113, 106, 114, 110, 108]
Текущий объём: 250

Классический метод:
  μ = 110.2
  σ = 4.5
  z-score = (250 - 110.2) / 4.5 = 31.07 → АНОМАЛИЯ

Робастный метод:
  медиана = 110
  MAD = 3.0
  MAD_scaled = 3.0 × 1.4826 = 4.45
  z-score = (250 - 110) / 4.45 = 31.46 → АНОМАЛИЯ
```

---

### 2. VelocityMetricsCalculator

**Назначение:** Расчёт скорости и ускорения изменения цены и объёма.

#### Алгоритм расчёта:

**1. Price Velocity (первая производная цены):**
```csharp
priceChange = current.Close - previous.Close
priceVelocityStepPercent = (priceChange / previous.Close) × 100%
priceVelocityPerMinute = priceVelocityStepPercent / minutes_between_candles
```
- Нормализация по времени: учитывается фактическая длительность между свечами
- Единицы: %/минуту

**2. Price Acceleration (вторая производная цены):**
```csharp
priceAcceleration = current_priceVelocity - previous_priceVelocity
```
- Показывает ускорение/замедление изменения цены
- Единицы: %/минуту²

**3. Volume Velocity (первая производная объёма):**
```csharp
if (previous.Volume != 0)
    volumeVelocityStepPercent = ((current.Volume - previous.Volume) / previous.Volume) × 100%
    volumeVelocityPerMinute = volumeVelocityStepPercent / minutes
else
    volumeVelocityPerMinute = 100% / minutes  // fallback для нулевого объёма
```

**4. Volume Acceleration (вторая производная объёма):**
```csharp
volumeAcceleration = current_volumeVelocity - previous_volumeVelocity
```

**5. Обработка edge cases:**
- Проверка нулевой цены закрытия
- Проверка некорректных временных меток (≤ 0)
- Фильтр аномальных значений (> 50%/мин)
- Нормализация по фактическому времени между свечами

**Пример работы:**
```
Свеча 1: Close = 100, Volume = 1000, Time = 10:00
Свеча 2: Close = 105, Volume = 1500, Time = 10:15 (15 минут)

Price Velocity:
  priceChange = 105 - 100 = 5
  priceVelocityStep = (5/100) × 100% = 5%
  priceVelocityPerMinute = 5% / 15 = 0.33%/мин

Volume Velocity:
  volumeChange = 1500 - 1000 = 500
  volumeVelocityStep = (500/1000) × 100% = 50%
  volumeVelocityPerMinute = 50% / 15 = 3.33%/мин
```

---

### 3. LiquidityDrainAnalyzer

**Назначение:** Анализ истощения ликвидности в стакане заказов.

#### Алгоритм анализа:

**1. Непересекающиеся временные окна:**
- Размер окна: 10 минут (константа `AnalysisWindowMinutes`)
- Окна не перекрываются для избежания дублирования событий
- Минимум 3 snapshot'а в окне для анализа

**2. Линейная регрессия для определения тренда:**

Для каждого окна вычисляется тренд по метрикам:
- Bid Depth 1% (глубина ликвидности на bid стороне)
- Ask Depth 1% (глубина ликвидности на ask стороне)
- Cost to Move Bid 1% (стоимость сдвига цены на bid)
- Cost to Move Ask 1% (стоимость сдвига цены на ask)

**Формула линейной регрессии (метод наименьших квадратов):**
```
y = slope × x + intercept

где:
  x = минуты от начала окна
  y = значение метрики

slope = (n × Σ(xy) - Σ(x) × Σ(y)) / (n × Σ(x²) - (Σ(x))²)
intercept = (Σ(y) - slope × Σ(x)) / n
```

**3. R² (коэффициент детерминации) для оценки качества тренда:**
```
correlation = (n × Σ(xy) - Σ(x) × Σ(y)) / √((n × Σ(x²) - (Σ(x))²) × (n × Σ(y²) - (Σ(y))²))
R² = correlation²
```
- R² > 0.3 → тренд считается надёжным
- R² < 0.3 → окно слишком шумное, событие отбрасывается

**4. Фильтр волатильности:**
```
coefficientOfVariation = std / |mean|
if (coefficientOfVariation > 2.0) → событие отбрасывается
```
- Слишком высокая волатильность делает тренд недостоверным

**5. Пороги детекции:**
- **Bid/Ask Depth Drain:** slope ≤ -3%/мин (отрицательный = истощение)
- **Cost to Move Increase:** slope ≥ 5%/мин (положительный = ухудшение)

**6. Обработка вырожденных случаев:**
- Все значения одинаковые → slope = 0, R² = 1.0
- Невозможно вычислить slope → возвращается горизонтальная линия с R² = 0

**Пример работы:**
```
Окно: 10:00 - 10:10 (10 минут)
Snapshots:
  10:00 - BidDepth = 2.5%
  10:03 - BidDepth = 2.2%
  10:06 - BidDepth = 1.9%
  10:09 - BidDepth = 1.6%

Линейная регрессия:
  x = [0, 3, 6, 9]
  y = [2.5, 2.2, 1.9, 1.6]
  
  slope = -0.1%/мин (истощение)
  R² = 0.99 (отличное качество тренда)
  
  → СОБЫТИЕ: Bid depth draining: -0.1%/мин
```

---

## 🎯 Правила детекции сигналов

### 1. PriceVelocitySpikeRule

**Назначение:** Детекция всплесков скорости изменения цены.

#### Алгоритм:

**1. Фильтрация данных:**
- Берутся velocity метрики за последний час
- Только положительные velocity (рост цены)
- Проверка на аномальные значения (> 50%/период)

**2. Подтверждение тренда:**
```csharp
positivePeriods = количество периодов с PriceVelocity > 0 из последних 3
if (positivePeriods >= 2) → тренд подтверждён
```
- Бонус к confidence: +5% за подтверждённый тренд

**3. Определение уровня сигнала:**

**Entry (уровень 3):**
- Условия:
  - `PriceVelocity ≥ 6.0%/период`
  - `PriceAcceleration ≥ 2.0%/период²`
  - `VolumeVelocity ≥ 50%/период`
- Confidence: `60 + PriceVelocity × 3 + PriceAcceleration × 5 + trendBonus` (макс. 90%)

**Warning (уровень 2):**
- Условия:
  - `PriceVelocity ≥ 4.0%/период` + подтверждение объёмом
  - ИЛИ `PriceVelocity ≥ 6.0%/период` без ускорения
- Confidence: `35-45 + PriceVelocity × 3-4 + trendBonus` (макс. 75%)

**Observation (уровень 1):**
- Условия:
  - `PriceVelocity ≥ 2.0%/период` + подтверждение объёмом
  - ИЛИ `PriceVelocity ≥ 4.0%/период` без объёма
- Confidence: `20-30 + PriceVelocity × 3-5 + trendBonus` (макс. 60%)

**4. Проверка качества сигнала:**
- Фильтр аномальных значений (MaxReasonablePriceVelocity = 50%/период)
- Проверка подтверждения тренда
- Учёт объёма для повышения confidence

**Пример работы:**
```
Velocity метрики:
  PriceVelocity = 7.5%/период
  PriceAcceleration = 2.5%/период²
  VolumeVelocity = 60%/период
  Последние 3 периода: [5.2, 6.8, 7.5] (все положительные)

Анализ:
  ✅ PriceVelocity ≥ 6.0 → Entry порог
  ✅ PriceAcceleration ≥ 2.0 → ускорение подтверждено
  ✅ VolumeVelocity ≥ 50 → объём подтверждён
  ✅ Тренд подтверждён (3 положительных периода)

Результат:
  Level = Entry
  Confidence = 60 + 7.5×3 + 2.5×5 + 5 = 60 + 22.5 + 12.5 + 5 = 100 → 90% (макс.)
  Reason = "Критический всплеск: рост 7.50%/период, ускорение 2.50%/период², объём +60.00%"
```

---

### 2. LiquiditySqueezeRule

**Назначение:** Детекция сжатия ликвидности в стакане.

#### Алгоритм:

**1. Фильтрация событий:**
- События истощения ликвидности за последний час
- Только значимые события (`IsSignificant = true`)

**2. Валидация события:**
- Минимальная длительность: 2 минуты
- Минимальная начальная depth: 0.1%

**3. Определение уровня сигнала:**

**Entry (уровень 3):**
- Условия:
  - `BidDrainSpeed ≤ -8%/мин` (критическое истощение)
  - `CostToMoveVelocity ≥ 10%/мин` (быстрый рост стоимости)
- Confidence: `60 + |BidDrainSpeed| × 2 + bidirectionalBonus` (макс. 90%)

**Warning (уровень 2):**
- Условия:
  - `BidDrainSpeed ≤ -5%/мин`
  - ИЛИ `BidDrainSpeed ≤ -8%/мин` без роста cost-to-move
- Confidence: `40-50 + |BidDrainSpeed| × 2-3 + bidirectionalBonus` (макс. 75%)

**Observation (уровень 1):**
- Условия:
  - `BidDrainSpeed ≤ -3%/мин`
- Confidence: `20 + |BidDrainSpeed| × 5 + bidirectionalBonus` (макс. 50%)

**4. Бонус за двустороннее сжатие:**
```csharp
isBidirectional = (BidDrainSpeed ≤ -3%/мин) && (AskDrainSpeed ≤ -3%/мин)
if (isBidirectional) → confidence += 10%
```

**Пример работы:**
```
Событие истощения ликвидности:
  BidDrainSpeed = -9.5%/мин
  AskDrainSpeed = -4.2%/мин
  CostToMoveVelocity = 12%/мин
  Длительность = 5 минут
  InitialBidDepth = 0.5%

Анализ:
  ✅ Длительность ≥ 2 мин
  ✅ InitialDepth ≥ 0.1%
  ✅ BidDrainSpeed ≤ -8% → Entry порог
  ✅ CostToMoveVelocity ≥ 10% → подтверждение
  ✅ Двустороннее сжатие (bid + ask)

Результат:
  Level = Entry
  Confidence = 60 + 9.5×2 + 10 = 60 + 19 + 10 = 89%
  Reason = "Критическое сжатие ликвидности: bid -9.50%/мин, cost +12.00%/мин (двустороннее)"
```

---

### 3. VolumeDivergenceRule

**Назначение:** Детекция расхождения объёма и цены (аномальный объём при стабильной цене).

#### Алгоритм:

**1. Фильтрация аномалий:**
- Аномалии объёма за последний час
- Только положительные Z-score (всплеск объёма)
- Минимальный абсолютный объём: 1000

**2. Сопоставление с velocity метриками:**
- Поиск velocity метрики в окне ±2 минуты от аномалии
- Проверка движения цены

**3. Проверка расхождения:**
```csharp
significantPriceMove = |PriceVelocity| > 2.0%/период
if (significantPriceMove) → не расхождение, пропускаем
```
- Расхождение = аномальный объём + стабильная цена (|PriceVelocity| ≤ 2%)

**4. Определение уровня сигнала:**

**Entry (уровень 3):**
- Условия: `Z-score ≥ 5.0`
- Confidence: `50 + Z-score × 5` (макс. 85%)

**Warning (уровень 2):**
- Условия: `Z-score ≥ 3.5`
- Confidence: `35 + Z-score × 5` (макс. 70%)

**Observation (уровень 1):**
- Условия: `Z-score ≥ 2.5`
- Confidence: `20 + Z-score × 5` (макс. 55%)

**Пример работы:**
```
Аномалия объёма:
  Z-score = 4.2
  Volume = 5000
  RollingAverage = 1200
  OpenTime = 10:30:00

Velocity метрика (найдена в окне ±2 мин):
  PriceVelocity = 0.5%/период (стабильная цена)
  OpenTime = 10:30:15

Анализ:
  ✅ Z-score > 0 (положительная аномалия)
  ✅ Volume ≥ 1000
  ✅ |PriceVelocity| = 0.5% ≤ 2% → расхождение подтверждено
  ✅ Z-score = 4.2 ≥ 3.5 → Warning порог

Результат:
  Level = Warning
  Confidence = 35 + 4.2×5 = 35 + 21 = 56%
  Reason = "Сильное расхождение: Z-score=4.20, объём ×4.2, цена +0.50%/период"
```

---

### 4. WhaleAccumulationRule

**Назначение:** Детекция накопления крупных ордеров (китов) в стакане.

#### Алгоритм:

**1. Анализ крупных ордеров:**
- Порог для крупного ордера: ≥ 1% от общего объёма стороны стакана
- Анализ последнего snapshot'а стакана
- Десериализация JSON с уровнями стакана

**2. Расчёт метрик:**
```csharp
totalLargeBidVolume = Σ(объёмы крупных bid ордеров)
totalLargeAskVolume = Σ(объёмы крупных ask ордеров)
totalVolume = TotalBidVolume + TotalAskVolume
largeOrdersPercent = (totalLargeBidVolume + totalLargeAskVolume) / totalVolume × 100%

bidAskAsymmetry = totalLargeBidVolume / totalLargeAskVolume
  (если ask = 0 и bid > 0 → MaxValue)
```

**3. Анализ тренда накопления:**
- Линейная регрессия по объёмам крупных ордеров во времени (30 минут)
- Наклон тренда показывает скорость накопления

**4. Определение уровня сигнала:**

**Entry (уровень 3):**
- Условия:
  - `LargeOrdersPercent ≥ 3%`
  - И (`BidAskAsymmetry ≥ 2.5` ИЛИ `BidAskAsymmetry ≤ 0.4`) → сильная асимметрия
- Confidence: `60 + LargeOrdersPercent × 5 + trendBonus` (макс. 90%)

**Warning (уровень 2):**
- Условия:
  - `LargeOrdersPercent ≥ 2%`
  - ИЛИ `LargeOrdersPercent ≥ 3%` с положительным трендом
  - ИЛИ `AccumulationTrend > 0.05%/мин`
- Confidence: `40-50 + LargeOrdersPercent × 5-8 + trendBonus` (макс. 75%)

**Observation (уровень 1):**
- Условия: `LargeOrdersPercent ≥ 1%`
- Confidence: `20 + LargeOrdersPercent × 10` (макс. 55%)

**Пример работы:**
```
Стакан:
  TotalBidVolume = 100,000
  TotalAskVolume = 80,000
  Крупные bid ордера: [5,000, 3,000, 2,500] = 10,500
  Крупные ask ордера: [1,000] = 1,000

Расчёт:
  totalLargeBidVolume = 10,500
  totalLargeAskVolume = 1,000
  totalVolume = 180,000
  largeOrdersPercent = (10,500 + 1,000) / 180,000 × 100% = 6.39%
  bidAskAsymmetry = 10,500 / 1,000 = 10.5

Тренд (за 30 минут):
  AccumulationTrend = +0.15%/мин (активное накопление)

Анализ:
  ✅ LargeOrdersPercent = 6.39% ≥ 3% → Entry порог
  ✅ BidAskAsymmetry = 10.5 ≥ 2.5 → сильная асимметрия (киты на bid)
  ✅ AccumulationTrend > 0 → активное накопление

Результат:
  Level = Entry
  Confidence = 60 + 6.39×5 + 10 = 60 + 32 + 10 = 102 → 90% (макс.)
  Reason = "Критическое накопление: 6.4% в крупных ордерах, асимметрия bid 10.5x, 3 bid и 1 ask"
```

---

## ⚙️ Фоновые сервисы

### 1. SignalGenerationHostedService

**Назначение:** Автоматическая генерация сигналов для отслеживаемых токенов.

#### Алгоритм работы:

**1. Разрешение списка токенов:**
```csharp
symbols = manualSymbols ∪ autoSymbols ∪ symbolsWithData

где:
  manualSymbols = из конфигурации SignalGeneration.Symbols
  autoSymbols = топ-100 растущих токенов (из TokenSelectionService)
  symbolsWithData = токены с данными в БД за последние LookbackHours
```

**2. Параллельная обработка:**
- Используется `SemaphoreSlim(10)` для ограничения параллелизма
- До 10 токенов обрабатываются одновременно
- Каждый токен обрабатывается в отдельной задаче

**3. Процесс обработки одного токена:**

```
1. Загрузка данных:
   - Свечи за период (LookbackHours)
   - Аномалии объёма
   - Velocity метрики (расчёт)
   - События истощения ликвидности (анализ)
   - OrderBook snapshots

2. Создание контекста для правил:
   SignalRuleContext {
     Symbol, Interval, AnalysisTimeUtc,
     VelocityMetrics, LiquidityDrainEvents,
     VolumeAnomalies, OrderBookSnapshots
   }

3. Оценка всех правил (параллельно):
   - PriceVelocitySpikeRule
   - LiquiditySqueezeRule
   - VolumeDivergenceRule
   - WhaleAccumulationRule

4. Фильтрация сигналов:
   - Только сигналы ≥ MinSignalLevel

5. Сохранение в БД

6. Отправка в Telegram (если настроено)
```

**4. Сбор метрик:**
- Время обработки каждого токена
- Количество сгенерированных сигналов
- Статистика по правилам

**5. Интервал работы:**
- По умолчанию: каждые 60 секунд
- Настраивается через `SignalGeneration.IntervalSeconds`

---

### 2. OrderBookDepthIngestionHostedService

**Назначение:** Автоматический сбор снимков стакана заказов.

#### Алгоритм работы:

**1. Разрешение списка токенов:**
```csharp
symbols = manualSymbols ∪ autoSymbols

где:
  manualSymbols = из конфигурации OrderBookIngestion.Symbols
  autoSymbols = топ-100 растущих токенов
```

**2. Сбор стаканов:**
- Для каждого токена запрашивается текущий стакан через Bybit API
- Вычисляются метрики стакана через `OrderBookDepthMetricCalculator`
- Сохранение в БД

**3. Интервал работы:**
- По умолчанию: каждые 3 секунды
- Настраивается через `OrderBookIngestion.IntervalSeconds`

---

### 3. OrderBookDepthMetricCalculator

**Назначение:** Расчёт метрик стакана заказов.

#### Алгоритм расчёта метрик:

**1. Валидация и подготовка:**
- Проверка входных данных (символ, уровни стакана)
- Сортировка bids по убыванию цены
- Сортировка asks по возрастанию цены
- Проверка наличия хотя бы одного уровня на каждой стороне

**2. Базовые метрики:**
```csharp
BestBidPrice = bids[0].Price  // Лучшая цена покупки
BestAskPrice = asks[0].Price  // Лучшая цена продажи
MidPrice = (BestBidPrice + BestAskPrice) / 2
Spread = BestAskPrice - BestBidPrice
SpreadPercent = (Spread / MidPrice) × 100%
```

**3. Объёмы:**
```csharp
TotalBidVolume = Σ(bids[i].Quantity)  // Сумма количеств (не в USD!)
TotalAskVolume = Σ(asks[i].Quantity)
BidAskRatio = TotalBidVolume / TotalAskVolume

// Дополнительные метрики объёма
AvgBidVolume = среднее количество на bid уровнях
AvgAskVolume = среднее количество на ask уровнях
MaxBidVolume = максимальное количество на bid
MaxAskVolume = максимальное количество на ask
```

**4. Глубина ликвидности (Depth):**

Расчёт глубины на разных процентах от лучшей цены:
```csharp
// Для bid (вниз от лучшей цены)
BidDepth01Percent = Σ(Quantity) для уровней в диапазоне [BestBidPrice × 0.999, BestBidPrice]
BidDepth05Percent = Σ(Quantity) для уровней в диапазоне [BestBidPrice × 0.995, BestBidPrice]
BidDepth1Percent = Σ(Quantity) для уровней в диапазоне [BestBidPrice × 0.99, BestBidPrice]

// Для ask (вверх от лучшей цены)
AskDepth01Percent = Σ(Quantity) для уровней в диапазоне [BestAskPrice, BestAskPrice × 1.001]
AskDepth05Percent = Σ(Quantity) для уровней в диапазоне [BestAskPrice, BestAskPrice × 1.005]
AskDepth1Percent = Σ(Quantity) для уровней в диапазоне [BestAskPrice, BestAskPrice × 1.01]
```

**Алгоритм SumWithinPercent:**
```csharp
threshold = basePrice × percent / 100

if (isBid)
    // Для bid: цена должна быть в диапазоне [basePrice - threshold, basePrice]
    levels.Where(l => basePrice - l.Price <= threshold && l.Price <= basePrice)
else
    // Для ask: цена должна быть в диапазоне [basePrice, basePrice + threshold]
    levels.Where(l => l.Price - basePrice <= threshold && l.Price >= basePrice)
```

**5. Cost to Move (стоимость сдвига цены):**

Стоимость покупки/продажи достаточного объёма для сдвига цены на N%:
```csharp
// Стоимость сдвига цены на 1% вниз (продажа bid ордеров)
CostToMoveBid1Percent = Σ(Price × Quantity) для bid уровней от BestBidPrice до BestBidPrice × 0.99

// Стоимость сдвига цены на 1% вверх (покупка ask ордеров)
CostToMoveAsk1Percent = Σ(Price × Quantity) для ask уровней от BestAskPrice до BestAskPrice × 1.01
```

**Алгоритм CostToMove:**
```csharp
threshold = isBid ? basePrice × (1 - percent/100) : basePrice × (1 + percent/100)
cost = 0

foreach (level in levels)  // Уровни уже отсортированы
    if (isBid && level.Price < threshold) break
    if (!isBid && level.Price > threshold) break
    cost += level.Price × level.Quantity
```

**6. Дисбаланс (Imbalance):**
```csharp
Imbalance = (BidDepth - AskDepth) / (BidDepth + AskDepth)

где:
  Диапазон: [-1, +1]
  +1 = вся ликвидность на bid (покупатели)
  -1 = вся ликвидность на ask (продавцы)
  0 = баланс
```

**7. Концентрация ликвидности:**
```csharp
Concentration = (объём топ-5 уровней) / (общий объём стороны)

где:
  Диапазон: [0, 1]
  Высокая концентрация (> 0.5) = ликвидность сосредоточена в нескольких крупных ордерах
  Низкая концентрация (< 0.3) = ликвидность распределена равномерно
```

**8. Сохранение сырых данных:**
- BidsJson: JSON сериализация всех bid уровней
- AsksJson: JSON сериализация всех ask уровней
- Используется для последующего анализа крупных ордеров

**9. Проверка качества стакана:**
```csharp
IsQualityOrderBook(snapshot, minVolume, maxSpreadPercent)

Проверки:
  - TotalBidVolume ≥ minVolume (по умолчанию 1000)
  - TotalAskVolume ≥ minVolume
  - SpreadPercent ≤ maxSpreadPercent (по умолчанию 1%)
  - BidsJson и AsksJson не пустые
```

**Пример расчёта:**
```
Стакан:
  Bids: [(100, 10), (99.5, 15), (99, 20), (98, 25)]
  Asks: [(101, 12), (101.5, 18), (102, 25), (103, 30)]

Метрики:
  BestBidPrice = 100
  BestAskPrice = 101
  MidPrice = 100.5
  Spread = 1
  SpreadPercent = 0.995%
  
  TotalBidVolume = 10 + 15 + 20 + 25 = 70
  TotalAskVolume = 12 + 18 + 25 + 30 = 85
  BidAskRatio = 70/85 = 0.824
  
  BidDepth1Percent (99-100):
    Порог = 100 × 1% = 1
    Уровни: (100, 10), (99.5, 15), (99, 20) → все в диапазоне [99, 100]
    BidDepth1Percent = 10 + 15 + 20 = 45
  
  CostToMoveBid1Percent:
    Порог = 100 × 0.99 = 99
    Уровни: (100, 10), (99.5, 15), (99, 20) → до порога 99
    Cost = 100×10 + 99.5×15 + 99×20 = 4,482.5
  
  Imbalance1Percent:
    BidDepth = 45
    AskDepth = 12 (только первый уровень в диапазоне [101, 102.01])
    Imbalance = (45 - 12) / (45 + 12) = 0.579 (преобладание покупателей)
  
  Concentration:
    Top5BidVolume = 10 + 15 + 20 + 25 = 70
    BidConcentration = 70 / 70 = 1.0 (все в топ-5, высокая концентрация)
```

---

## 📊 Backtesting Engine

**Назначение:** Тестирование правил детекции на исторических данных.

#### Алгоритм backtesting:

**1. Генерация сигналов для периода:**
- Для каждой свечи (или каждые N минут) создаётся контекст
- Оцениваются все правила
- Генерируются сигналы

**2. Сопоставление сигналов с событиями:**
```csharp
// Сигнал считается True Positive, если:
1. Есть pump событие в окне [signal_time, signal_time + MaxLeadTimeMinutes]
2. Lead time (время опережения) в диапазоне [MinLeadTimeMinutes, MaxLeadTimeMinutes]

// Сигнал считается False Positive, если:
- Нет события в окне

// Событие считается False Negative, если:
- Нет сигнала в окне [event_time - MaxLeadTimeMinutes, event_time]

// True Negative:
- Периоды без сигналов и без событий
```

**3. Расчёт метрик качества:**

**Базовые метрики:**
```
Precision = TP / (TP + FP)
Recall = TP / (TP + FN)
F1-Score = 2 × (Precision × Recall) / (Precision + Recall)
```

**Метрики прибыльности:**
```csharp
// Для каждого True Positive:
priceChange = (event_price - signal_price) / signal_price
netReturn = priceChange - TransactionCommission × 2  // вход + выход

TotalReturn = Σ(netReturn для всех TP)
ProfitFactor = Σ(прибыли) / |Σ(убытки)|
WinRate = количество прибыльных сделок / общее количество сделок
```

**Продвинутые метрики:**
```csharp
// Maximum Drawdown
MaxDrawdown = max((peak - trough) / peak) за весь период

// Sharpe Ratio
SharpeRatio = (средняя_доходность - безрисковая_ставка) / стандартное_отклонение_доходности

// Expectancy
Expectancy = (WinRate × средняя_прибыль) - ((1 - WinRate) × средняя_потеря)
```

**4. Учёт транзакционных издержек:**
- Комиссия: 0.1% на вход и 0.1% на выход
- Период удержания: 120 минут (по умолчанию)

---

## 📈 Метрики производительности

### PerformanceMetrics

**Назначение:** Сбор статистики работы системы.

#### Алгоритм сбора метрик:

**1. Метрики обработки символов:**
```csharp
RecordSymbolProcessing(symbol, processingTime, signalsGenerated)

Хранится:
  - Список последних 1000 записей
  - Для каждой записи: символ, время обработки, количество сигналов

Статистика:
  - TotalProcessed: общее количество обработанных символов
  - AverageTime: среднее время обработки
  - MinTime, MaxTime: минимальное и максимальное время
  - TotalSignalsGenerated: общее количество сигналов
  - SymbolsWithSignals: количество символов с сигналами
```

**2. Метрики правил:**
```csharp
RecordRuleTrigger(ruleName, level, isTriggered)

Для каждого правила хранится:
  - TotalEvaluations: общее количество оценок
  - TotalTriggers: количество срабатываний
  - TriggersByLevel: распределение по уровням (Observation/Warning/Entry)

Расчёт:
  TriggerRate = (TotalTriggers / TotalEvaluations) × 100%
```

**3. Thread-safety:**
- Все операции защищены `lock (_lock)`
- Безопасная работа в многопоточной среде

---

## 🔌 API и мониторинг

### Health Checks

**Endpoints:**
- `/health` - общая проверка здоровья
- `/health/ready` - готовность (БД, Bybit API)
- `/health/live` - жизнеспособность

**Проверки:**
- **Database:** проверка подключения к PostgreSQL через EF Core
- **Bybit API:** запрос к `/v5/market/instruments-info` с таймаутом 5 секунд

### API Endpoints

**1. Metrics API (`/api/Metrics`):**
- `GET /symbol-processing` - статистика обработки символов
- `GET /rules` - статистика по правилам
- `POST /reset` - сброс метрик

**2. Signals API (`/api/Signals`):**
- `GET /statistics` - статистика сигналов за период
- `GET /latest` - последние сигналы
- `GET /active-tokens` - список активных токенов

**3. Swagger UI:**
- Доступен по `/swagger`
- Улучшенный интерфейс с примерами
- Возможность тестирования API прямо в браузере

---

## 🔄 Полный цикл работы системы

### Инициализация:
1. Приложение запускается
2. Применяются миграции БД
3. Запускаются фоновые сервисы:
   - `OrderBookDepthIngestionHostedService` (каждые 3 сек)
   - `SignalGenerationHostedService` (каждые 60 сек)
4. Отправляется уведомление о запуске в Telegram

### Непрерывная работа:

**Каждые 3 секунды:**
1. `OrderBookDepthIngestionHostedService`:
   - Получает список токенов (топ-100 + ручные)
   - Запрашивает стаканы через Bybit API
   - Вычисляет метрики стакана
   - Сохраняет в БД

**Каждые 60 секунд:**
1. `SignalGenerationHostedService`:
   - Получает список токенов (топ-100 + с данными в БД)
   - Параллельно обрабатывает до 10 токенов:
     - Загружает свечи, аномалии, velocity метрики
     - Анализирует истощение ликвидности
     - Загружает OrderBook snapshots
     - Оценивает все правила (параллельно)
     - Сохраняет сигналы в БД
     - Отправляет уведомления в Telegram
   - Собирает метрики производительности
   - Логирует статистику

### Обработка одного токена (детально):

```
1. Загрузка данных (параллельно):
   ├─ Свечи: GetCandlesAsync(symbol, interval, startTime, endTime)
   └─ Аномалии: GetVolumeAnomaliesAsync(symbol, interval, startTime, endTime)

2. Расчёт velocity метрик:
   └─ VelocityMetricsCalculator.CalculateAsync()
      → Для каждой пары свечей:
         - PriceVelocity = (priceChange / prevPrice) × 100% / minutes
         - PriceAcceleration = currentVelocity - prevVelocity
         - VolumeVelocity = (volumeChange / prevVolume) × 100% / minutes
         - VolumeAcceleration = currentVelocity - prevVelocity

3. Анализ истощения ликвидности:
   └─ LiquidityDrainAnalyzer.AnalyzeAsync()
      → Разбиение на непересекающиеся окна по 10 минут
      → Для каждого окна:
         - Линейная регрессия по BidDepth, AskDepth, CostToMove
         - Проверка R² ≥ 0.3
         - Проверка волатильности
         - Детекция событий (slope ≤ -3%/мин или ≥ 5%/мин)

4. Загрузка OrderBook snapshots:
   └─ GetSnapshotsAsync(symbol, startTime, endTime)

5. Создание контекста:
   SignalRuleContext {
     Symbol, Interval, AnalysisTimeUtc,
     VelocityMetrics, LiquidityDrainEvents,
     VolumeAnomalies, OrderBookSnapshots
   }

6. Оценка правил (параллельно):
   ├─ PriceVelocitySpikeRule.EvaluateAsync()
   │  → Фильтрация velocity метрик (последний час)
   │  → Проверка положительной velocity
   │  → Проверка качества (аномальные значения, тренд)
   │  → Расчёт уровня и confidence
   │
   ├─ LiquiditySqueezeRule.EvaluateAsync()
   │  → Фильтрация drain событий (последний час)
   │  → Валидация события (длительность, depth)
   │  → Расчёт уровня и confidence
   │
   ├─ VolumeDivergenceRule.EvaluateAsync()
   │  → Фильтрация аномалий (последний час)
   │  → Сопоставление с velocity метриками
   │  → Проверка расхождения (стабильная цена)
   │  → Расчёт уровня и confidence
   │
   └─ WhaleAccumulationRule.EvaluateAsync()
      → Анализ крупных ордеров в последнем snapshot
      → Анализ тренда накопления
      → Расчёт уровня и confidence

7. Фильтрация сигналов:
   └─ Только сигналы ≥ MinSignalLevel (из конфигурации)

8. Сохранение в БД:
   └─ PumpSignalRepository.CreateAsync(signals)

9. Отправка в Telegram:
   └─ TelegramNotifier.SendSignalNotificationsAsync(signals)
      → Для каждого сигнала:
         - Форматирование сообщения (HTML)
         - Определение направления (LONG/SHORT)
         - Отправка через Telegram Bot API
```

---

## 📝 Ключевые алгоритмические особенности

### 1. Оптимизация производительности:

**Скользящее окно (VolumeAnomalyDetector):**
- Использование `Queue<decimal>` вместо пересчёта всего окна
- Сложность: O(n) вместо O(n²)

**QuickSelect для медианы:**
- O(n) в среднем вместо O(n log n) для сортировки
- Используется для расчёта медианы и MAD

**Параллельная обработка:**
- До 10 токенов одновременно
- Параллельная оценка правил
- Контроль через `SemaphoreSlim`

### 2. Робастность алгоритмов:

**Робастная статистика:**
- Медиана и MAD устойчивы к выбросам
- Автоматический выбор метода на основе данных

**Фильтры качества:**
- R² для оценки качества тренда
- Коэффициент вариации для проверки волатильности
- Проверка на вырожденные случаи

**Обработка edge cases:**
- Нулевые значения
- Некорректные временные метки
- Пустые окна
- NaN/Infinity значения

### 3. Статистическая корректность:

**Z-score расчёт:**
- Корректная нормализация
- Поддержка робастного метода
- Автоматический выбор метода

**Линейная регрессия:**
- Метод наименьших квадратов
- Корректный расчёт R²
- Обработка вырожденных случаев

**Нормализация по времени:**
- Учёт фактической длительности между свечами
- Корректные единицы измерения (%/мин)

---

## 🎓 Математические формулы

### Z-score (классический):
```
z = (x - μ) / σ

где:
  μ = среднее = Σ(xᵢ) / n
  σ = стандартное отклонение = √(Σ(xᵢ - μ)² / n)
```

### Z-score (робастный):
```
z = (x - median) / MAD_scaled

где:
  median = средний элемент отсортированного массива
  MAD = median(|xᵢ - median|)
  MAD_scaled = MAD × 1.4826
```

### Линейная регрессия:
```
y = slope × x + intercept

slope = (n × Σ(xy) - Σ(x) × Σ(y)) / (n × Σ(x²) - (Σ(x))²)
intercept = (Σ(y) - slope × Σ(x)) / n

R² = correlation²
correlation = (n × Σ(xy) - Σ(x) × Σ(y)) / √((n × Σ(x²) - (Σ(x))²) × (n × Σ(y²) - (Σ(y))²))
```

### Velocity (первая производная):
```
velocity = (current_value - previous_value) / previous_value × 100% / time_minutes
```

### Acceleration (вторая производная):
```
acceleration = current_velocity - previous_velocity
```

---

## 🔧 Конфигурация

Все пороги настраиваются через `appsettings.json`:

```json
{
  "TokenSelection": {
    "TopCount": 100
  },
  "SignalRuleThresholds": {
    "PriceVelocitySpike": {
      "ObservationPriceVelocity": 2.0,
      "WarningPriceVelocity": 4.0,
      "EntryPriceVelocity": 6.0,
      "EntryAcceleration": 2.0,
      "MinVolumeVelocity": 50.0,
      "MaxReasonablePriceVelocity": 50.0,
      "MinimumPositivePeriods": 2,
      "TrendConfirmationBonus": 5.0
    },
    "LiquiditySqueeze": {
      "ObservationBidDrain": -3.0,
      "WarningBidDrain": -5.0,
      "EntryBidDrain": -8.0,
      "EntryCostVelocity": 10.0,
      "MinimumEventDurationMinutes": 2.0,
      "MinimumInitialDepth": 0.1,
      "BidirectionalSqueezeBonus": 10.0
    },
    "VolumeDivergence": {
      "MinZScore": 2.5,
      "MaxPriceChange": 2.0,
      "MinimumAbsoluteVolume": 1000.0,
      "VelocityMatchingWindowMinutes": 2.0
    },
    "WhaleAccumulation": {
      "ObservationLargeOrderSize": 1.0,
      "WarningLargeOrderSize": 2.0,
      "EntryLargeOrderSize": 3.0,
      "EntryBidAskAsymmetry": 2.5
    }
  }
}
```

---

## 📊 Примеры работы системы

### Пример 1: Детекция pump сигнала

**Входные данные:**
- Токен: BTCUSDT
- Время: 10:30:00
- Свечи: последние 48 часов

**Обработка:**

1. **VolumeAnomalyDetector:**
   - Окно: последние 15 свечей
   - Средний объём: 1,200
   - Текущий объём: 5,000
   - Z-score = (5000 - 1200) / 450 = 8.44 → **АНОМАЛИЯ**

2. **VelocityMetricsCalculator:**
   - PriceVelocity = 7.5%/период
   - PriceAcceleration = 2.3%/период²
   - VolumeVelocity = 60%/период

3. **LiquidityDrainAnalyzer:**
   - BidDrainSpeed = -9.2%/мин
   - CostToMoveVelocity = 12%/мин

4. **Правила:**

   **PriceVelocitySpikeRule:**
   - ✅ PriceVelocity = 7.5% ≥ 6.0% (Entry)
   - ✅ PriceAcceleration = 2.3% ≥ 2.0%
   - ✅ VolumeVelocity = 60% ≥ 50%
   - ✅ Тренд подтверждён
   - **Результат:** Entry, Confidence = 90%

   **LiquiditySqueezeRule:**
   - ✅ BidDrainSpeed = -9.2% ≤ -8% (Entry)
   - ✅ CostToMoveVelocity = 12% ≥ 10%
   - **Результат:** Entry, Confidence = 88%

   **VolumeDivergenceRule:**
   - ✅ Z-score = 8.44 ≥ 5.0 (Entry)
   - ✅ PriceVelocity = 0.8% ≤ 2% (расхождение)
   - **Результат:** Entry, Confidence = 92%

5. **Итоговый результат:**
   - Сгенерировано 3 сигнала уровня Entry
   - Отправлено 3 уведомления в Telegram
   - Сохранено в БД

---

## 🎯 Рекомендации по настройке

### Для высоковолатильных инструментов (BTC, ETH):
- Увеличить пороги PriceVelocity: 3.0/6.0/9.0
- Увеличить пороги VolumeVelocity: 60-80%

### Для низковолатильных инструментов:
- Уменьшить пороги PriceVelocity: 1.5/3.0/5.0
- Уменьшить пороги VolumeVelocity: 30-50%

### Для агрессивной стратегии:
- Уменьшить все пороги на 20-30%
- Уменьшить MinSignalLevel до 1 (Observation)

### Для консервативной стратегии:
- Увеличить все пороги на 20-30%
- Увеличить MinSignalLevel до 3 (Entry)

---

## 📚 Дополнительные ресурсы

- **API Документация:** `API_DOCUMENTATION.md`
- **Следующие шаги:** `NEXT_STEPS.md`
- **Текущий статус:** `CURRENT_STATUS.md`
- **Swagger UI:** `http://localhost:5036/swagger`

---

*Документация обновлена: 2024*

