# Руководство по использованию ML.NET для увеличения винрейта

## 📊 Обзор

Интегрирована ML.NET модель для предсказания успешности сигналов. Модель использует алгоритм FastTree и анализирует 25 признаков для предсказания вероятности успешности сигнала.

## 🎯 Основные компоненты

### 1. **SignalPredictionService**
Сервис для предсказания успешности сигналов на основе ML модели.

**Основные методы:**
- `PredictAsync()` - предсказывает вероятность успешности сигнала
- `TrainModelAsync()` - обучает модель на исторических данных
- `LoadModelAsync()` - загружает предобученную модель
- `SaveModelAsync()` - сохраняет модель в файл

### 2. **MLEnhancedSignalEngine**
Обертка над `SignalRuleEngine`, которая использует ML для фильтрации сигналов.

**Основные методы:**
- `EvaluateWithMLAsync()` - оценивает правила и фильтрует сигналы с помощью ML
- `GetApprovedSignalsAsync()` - возвращает только одобренные ML сигналы

### 3. **MLModelTrainingService**
Сервис для обучения модели на исторических данных.

**Основные методы:**
- `TrainOnHistoricalDataAsync()` - обучает модель на исторических сигналах и событиях

## ⚙️ Конфигурация

Добавьте настройки ML в `appsettings.json`:

```json
{
  "ML": {
    "Enabled": true,
    "ModelPath": "models/signal_prediction_model.zip",
    "MinConfidenceThreshold": 0.6,
    "AutoLoadOnStartup": true,
    "UseMLFiltering": true
  }
}
```

**Параметры:**
- `Enabled` - включить/выключить ML фильтрацию
- `ModelPath` - путь к файлу модели
- `MinConfidenceThreshold` - минимальный порог уверенности (0.0-1.0)
- `AutoLoadOnStartup` - автоматически загружать модель при старте
- `UseMLFiltering` - использовать ML фильтрацию в SignalGenerationHostedService

## 🚀 Быстрый старт

### Шаг 1: Обучение модели

Отправьте POST запрос на `/api/ML/train`:

```json
{
  "symbol": "BTCUSDT",
  "startTime": "2024-11-01T00:00:00Z",
  "endTime": "2024-12-01T00:00:00Z",
  "interval": "15"
}
```

**Ответ:**
```json
{
  "success": true,
  "message": "Модель успешно обучена на 150 примерах",
  "trainingExamplesCount": 150,
  "successfulExamplesCount": 89,
  "failedExamplesCount": 61
}
```

### Шаг 2: Сохранение модели

После обучения сохраните модель:

```json
POST /api/ML/save
{
  "modelPath": "models/signal_prediction_model.zip"
}
```

### Шаг 3: Загрузка модели при старте приложения

При запуске приложения загрузите модель:

```json
POST /api/ML/load
{
  "modelPath": "models/signal_prediction_model.zip"
}
```

### Шаг 4: Автоматическая интеграция

ML фильтрация **уже интегрирована** в `SignalGenerationHostedService`! 

Если `ML.Enabled = true` и `ML.UseMLFiltering = true` в конфигурации, все сигналы будут автоматически фильтроваться ML моделью при генерации.

### Шаг 5: Ручное использование ML-фильтрации

Для ручного использования `MLEnhancedSignalEngine`:

```csharp
var mlEngine = serviceProvider.GetRequiredService<MLEnhancedSignalEngine>();
var approvedSignals = await mlEngine.GetApprovedSignalsAsync(context);
```

## 📈 Признаки модели

Модель использует следующие 25 признаков:

1. **Тренд:**
   - `TrendSlope` - наклон тренда
   - `TrendRSquared` - коэффициент детерминации R²
   - `TrendAngleDegrees` - угол наклона в градусах
   - `TrendStrength` - сила тренда (0-4)
   - `TrendDirection` - направление тренда (-2 to 2)

2. **Мультитаймфрейм анализ:**
   - `ShortTermTrend` - краткосрочный тренд (15m-1h)
   - `MediumTermTrend` - среднесрочный тренд (4h-1d)
   - `LongTermTrend` - долгосрочный тренд (1d-1w)

3. **Сигнал:**
   - `Confidence` - уверенность сигнала (0-100)
   - `SignalLevel` - уровень сигнала (1-3)

4. **Цена и объем:**
   - `PriceChangePercent` - изменение цены в %
   - `VolumeChangePercent` - изменение объема в %
   - `AverageVolume` - средний объем
   - `VolumeVolatility` - волатильность объема
   - `PriceVolatility` - волатильность цены

5. **Velocity метрики:**
   - `VelocityBuy` - скорость покупок
   - `VelocitySell` - скорость продаж
   - `VelocityNet` - чистая скорость

6. **События:**
   - `LiquidityDrainCount` - количество событий истощения ликвидности
   - `VolumeAnomalyCount` - количество аномалий объема

7. **Технические индикаторы:**
   - `SMA20` - простая скользящая средняя за 20 периодов
   - `SMA50` - простая скользящая средняя за 50 периодов
   - `RSI` - индекс относительной силы (14 периодов)
   - `PricePosition` - позиция цены в диапазоне (0-1)

## ⚙️ Настройка

### Порог уверенности ML

По умолчанию используется порог 0.6 (60%). Можно изменить при создании `MLEnhancedSignalEngine`:

```csharp
var mlEngine = new MLEnhancedSignalEngine(
    signalRuleEngine,
    predictionService,
    logger,
    minMLConfidenceThreshold: 0.7f // 70%
);
```

### Параметры обучения

Параметры модели можно изменить в `SignalPredictionService.TrainModelAsync()`:

```csharp
.Append(_mlContext.BinaryClassification.Trainers.FastTree(
    labelColumnName: nameof(SignalPredictionInput.Label),
    numberOfLeaves: 20,        // Количество листьев
    numberOfTrees: 100,        // Количество деревьев
    minimumExampleCountPerLeaf: 10)); // Минимум примеров на лист
```

## 📊 Метрики модели

После обучения модель выводит следующие метрики:

- **Accuracy** - точность классификации
- **AUC** - площадь под ROC кривой
- **F1Score** - F1 метрика

Пример лога:
```
Обучение завершено. Метрики: Accuracy=78.50%, AUC=0.82, F1=0.76
```

## 🔄 Интеграция в существующий код

### Вариант 1: Использование MLEnhancedSignalEngine

Замените использование `SignalRuleEngine` на `MLEnhancedSignalEngine`:

```csharp
// Было:
var signals = await _signalRuleEngine.EvaluateAllRulesAsync(context);

// Стало:
var enhancedSignals = await _mlEngine.EvaluateWithMLAsync(context);
var signals = enhancedSignals
    .Where(s => s.IsMLApproved)
    .Select(s => s.Signal)
    .ToList();
```

### Вариант 2: Ручная фильтрация

Используйте `ISignalPredictionService` напрямую:

```csharp
var signals = await _signalRuleEngine.EvaluateAllRulesAsync(context);
var filteredSignals = new List<PumpSignal>();

foreach (var signal in signals)
{
    var prediction = await _predictionService.PredictAsync(signal, context);
    if (prediction.IsSuccessful && prediction.Probability >= 0.6f)
    {
        filteredSignals.Add(signal);
    }
}
```

## 🎯 Рекомендации

1. **Минимум данных для обучения:** Не менее 100 примеров (желательно 200+)
2. **Баланс классов:** Старайтесь иметь примерно равное количество успешных и неуспешных сигналов
3. **Регулярное переобучение:** Переобучайте модель раз в неделю/месяц на новых данных
4. **Мониторинг метрик:** Отслеживайте Accuracy и F1Score - они должны быть > 70%
5. **Порог уверенности:** Начните с 0.6, затем настройте в зависимости от результатов

## 🐛 Устранение неполадок

### Модель не загружается

Проверьте путь к файлу модели и права доступа:
```bash
GET /api/ML/status
```

### Низкая точность модели

1. Увеличьте количество обучающих примеров
2. Проверьте баланс классов (успешные/неуспешные)
3. Убедитесь, что данные актуальны и релевантны

### Модель отклоняет все сигналы

Снизьте порог уверенности:
```csharp
minMLConfidenceThreshold: 0.5f // 50%
```

## 📝 Примеры использования

### Обучение на нескольких символах

```csharp
var symbols = new[] { "BTCUSDT", "ETHUSDT", "BNBUSDT" };
var trainingData = new List<(PumpSignal, SignalRuleContext, bool)>();

foreach (var symbol in symbols)
{
    var result = await trainingService.TrainOnHistoricalDataAsync(
        symbol,
        startTime,
        endTime,
        "15",
        cancellationToken);
    
    // Соберите данные для объединенного обучения
}
```

### Автоматическая загрузка модели при старте

Автоматическая загрузка модели **уже реализована** в `Program.cs`! 

Если `ML.AutoLoadOnStartup = true` в конфигурации, модель будет автоматически загружена при старте приложения.

## 🎉 Результаты

После интеграции ML модели ожидается:

- **Увеличение винрейта** на 10-20%
- **Снижение ложных сигналов** на 30-40%
- **Улучшение качества сигналов** за счет фильтрации низкокачественных

---

**Готово! Теперь ваша система использует ML для увеличения винрейта! 🚀**

