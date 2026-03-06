# План развития системы анализа pump/dump событий

## ✅ Что уже реализовано

### 1. Базовая инфраструктура
- ✅ Многослойная архитектура (Core, Application, Infrastructure, API)
- ✅ PostgreSQL база данных с миграциями
- ✅ Интеграция с Bybit API (REST)
- ✅ Логирование (Serilog, файлы + консоль)
- ✅ Московское время для отображения

### 2. Сбор данных
- ✅ Сбор свечей (candles) через Bybit API
- ✅ Сбор стакана (order book) через Bybit API
- ✅ Автоматический подбор топ-тикеров по объёму торговли
- ✅ Фоновый сервис для непрерывного сбора данных стакана

### 3. Анализ данных
- ✅ Обнаружение аномалий объёма (Z-score, окно 15 свечей)
- ✅ Расчёт метрик стакана:
  - Spread (абсолютный и процентный)
  - Bid/Ask ratio
  - Depth на уровнях 0.1%, 0.5%, 1%
  - Cost to Move Price на 1%

### 4. UI и управление
- ✅ Дашборд с графиками (цена, объём, аномалии)
- ✅ Ручная разметка pump/dump событий
- ✅ Управление событиями (создание, просмотр, удаление)
- ✅ Выбор временного интервала для дашборда

---

## 🚧 Что нужно реализовать дальше

### Приоритет 1: Velocity метрики и динамика ликвидности

#### 1.1. Velocity метрики
- [ ] **Price Acceleration** - ускорение изменения цены
  - Расчёт второй производной цены (d²P/dt²)
  - Определение фаз ускорения/замедления роста
  
- [ ] **Volume Acceleration** - ускорение изменения объёма
  - Анализ скорости роста объёма торговли
  - Выявление резких всплесков объёма

- [ ] **Liquidity Drain Speed** - скорость истощения ликвидности
  - Изменение depth во времени
  - Скорость изменения cost-to-move
  - Анализ истощения стакана перед пампом

#### 1.2. Динамика стакана
- [ ] **Whale Detection** - обнаружение крупных ордеров
  - Анализ больших ордеров в стакане
  - Отслеживание изменений крупных позиций
  
- [ ] **Order Book Imbalance Changes** - изменения дисбаланса
  - Скорость изменения Bid/Ask ratio
  - Анализ накопления/распределения

**Файлы для создания:**
- `src/BybitAnalytics.Application/Analysis/VelocityMetricsCalculator.cs`
- `src/BybitAnalytics.Application/Analysis/LiquidityDrainAnalyzer.cs`
- `src/BybitAnalytics.Application/Analysis/WhaleDetector.cs`
- `src/BybitAnalytics.Core/Models/VelocityMetrics.cs`
- `src/BybitAnalytics.Core/Models/LiquidityDrainEvent.cs`

---

### Приоритет 2: Rule-based Signaling Engine

#### 2.1. Многоуровневая система сигналов
- [ ] **Level 1: Observation** - наблюдение
  - Слабые сигналы (начало накопления)
  - Пороговые значения для метрик
  
- [ ] **Level 2: Warning** - предупреждение
  - Средние сигналы (активная фаза)
  - Комбинация нескольких индикаторов
  
- [ ] **Level 3: Entry** - точка входа
  - Сильные сигналы (готовность к пампу)
  - Высокая вероятность события

#### 2.2. Правила детекции
- [ ] **Liquidity Squeeze** - сжатие ликвидности
  - Быстрое уменьшение depth
  - Рост cost-to-move
  
- [ ] **Whale Accumulation** - накопление китов
  - Появление крупных ордеров
  - Изменение структуры стакана
  
- [ ] **Volume Divergence** - расхождение объёмов
  - Аномальный объём при стабильной цене
  - Z-score > порога
  
- [ ] **Price Velocity Spike** - всплеск скорости цены
  - Резкое ускорение роста цены
  - Комбинация с объёмом

**Файлы для создания:**
- `src/BybitAnalytics.Application/Signals/SignalLevel.cs` (enum)
- `src/BybitAnalytics.Application/Signals/PumpSignal.cs` (модель)
- `src/BybitAnalytics.Application/Signals/SignalRuleEngine.cs`
- `src/BybitAnalytics.Application/Signals/Rules/LiquiditySqueezeRule.cs`
- `src/BybitAnalytics.Application/Signals/Rules/WhaleAccumulationRule.cs`
- `src/BybitAnalytics.Application/Signals/Rules/VolumeDivergenceRule.cs`
- `src/BybitAnalytics.Application/Signals/Rules/PriceVelocityRule.cs`
- `src/BybitAnalytics.Infrastructure/Persistence/SignalRepository.cs`
- `src/BybitAnalytics.Core/Models/PumpSignal.cs`

---

### Приоритет 3: Telegram алерты

#### 3.1. Интеграция с Telegram
- [ ] Настройка Telegram Bot API
- [ ] Хранение chat_id пользователей
- [ ] Отправка алертов по уровням сигналов

#### 3.2. Формат алертов
- [ ] Структурированные сообщения с метриками
- [ ] Графики/скриншоты (опционально)
- [ ] Ссылки на дашборд

**Файлы для создания:**
- `src/BybitAnalytics.Infrastructure/Telegram/TelegramOptions.cs`
- `src/BybitAnalytics.Infrastructure/Telegram/TelegramBotClient.cs`
- `src/BybitAnalytics.Application/Notifications/ITelegramNotifier.cs`
- `src/BybitAnalytics.Application/Notifications/TelegramNotifier.cs`
- `src/BybitAnalytics.Api/Controllers/TelegramController.cs` (для регистрации пользователей)

---

### Приоритет 4: Backtesting и исторический анализ

#### 4.1. Backtesting модуль
- [ ] Загрузка исторических данных
- [ ] Симуляция применения правил на истории
- [ ] Расчёт метрик (Precision, Recall, Lead Time, Profit Factor)

#### 4.2. Анализ паттернов
- [ ] Кластеризация инструментов по волатильности
- [ ] Временные паттерны (время дня, день недели)
- [ ] Корреляционный анализ

**Файлы для создания:**
- `src/BybitAnalytics.Application/Backtesting/BacktestRequest.cs`
- `src/BybitAnalytics.Application/Backtesting/BacktestResult.cs`
- `src/BybitAnalytics.Application/Backtesting/BacktestEngine.cs`
- `src/BybitAnalytics.Application/Backtesting/BacktestMetrics.cs`
- `src/BybitAnalytics.Api/Controllers/BacktestingController.cs`

---

### Приоритет 5: ML модуль (после сбора данных)

#### 5.1. Подготовка данных
- [ ] Feature engineering
- [ ] Нормализация данных
- [ ] Разделение на train/test/validation

#### 5.2. Модели
- [ ] Классификация (pump/no-pump)
- [ ] Регрессия (предсказание времени до пампы)
- [ ] Ансамбли моделей

**Файлы для создания:**
- `src/BybitAnalytics.ML/` (новый проект)
- `src/BybitAnalytics.ML/Models/PumpPredictionModel.cs`
- `src/BybitAnalytics.ML/Training/ModelTrainer.cs`
- `src/BybitAnalytics.ML/Inference/PredictionService.cs`

---

## 📋 Рекомендуемый порядок реализации

### Фаза 1: Velocity метрики (1-2 недели)
1. Реализовать расчёт velocity метрик
2. Добавить анализ динамики ликвидности
3. Интегрировать в дашборд
4. Протестировать на реальных данных

### Фаза 2: Signaling Engine (2-3 недели)
1. Создать систему правил
2. Реализовать многоуровневые сигналы
3. Добавить конфигурацию порогов
4. Интегрировать с UI

### Фаза 3: Telegram алерты (1 неделя)
1. Настроить Telegram Bot
2. Реализовать отправку алертов
3. Добавить управление подписками
4. Протестировать доставку

### Фаза 4: Backtesting (2-3 недели)
1. Реализовать backtesting движок
2. Добавить метрики оценки
3. Создать UI для запуска бэктестов
4. Проанализировать результаты

### Фаза 5: ML модуль (3-4 недели, после сбора данных)
1. Подготовить данные для обучения
2. Реализовать feature engineering
3. Обучить модели
4. Интегрировать в систему

---

## 🎯 Ближайшие задачи (следующие 2 недели)

### Неделя 1: Velocity метрики
- [ ] Реализовать `VelocityMetricsCalculator`
- [ ] Добавить расчёт Price Acceleration
- [ ] Добавить расчёт Volume Acceleration
- [ ] Добавить расчёт Liquidity Drain Speed
- [ ] Интегрировать в дашборд

### Неделя 2: Начало Signaling Engine
- [ ] Создать структуру правил
- [ ] Реализовать базовые правила (Liquidity Squeeze, Volume Divergence)
- [ ] Добавить систему уровней сигналов
- [ ] Интегрировать с UI

---

## 📊 Метрики успеха

### Технические метрики
- Скорость обработки данных: < 100ms на тикер
- Точность детекции: Precision > 70%, Recall > 60%
- Lead Time: предсказание за 5-15 минут до пампы

### Бизнес метрики
- Количество ложных срабатываний: < 30%
- Время отклика системы: < 1 секунда
- Покрытие тикеров: топ-50 по объёму

---

## 🔄 Итеративный подход

1. **Реализовать** минимальную версию функции
2. **Протестировать** на реальных данных
3. **Собрать обратную связь** (метрики, ложные срабатывания)
4. **Улучшить** алгоритмы и пороги
5. **Повторить** цикл

---

## 📝 Примечания

- ML модуль реализуется после сбора достаточного количества размеченных данных (минимум 100-200 pump/dump событий)
- Социальные сигналы (Telegram каналы, Twitter) - отложены на более поздний этап
- WebSocket для real-time данных стакана - можно добавить для улучшения точности

---

## 🚀 Готовы начать?

Следующий шаг: **Реализация Velocity метрик**

Начнём с создания `VelocityMetricsCalculator` для расчёта ускорения цены и объёма?

