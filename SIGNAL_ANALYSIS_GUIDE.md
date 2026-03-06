# Руководство по анализу сигналов и расчету Win Rate

## 📊 Новый функционал

Реализован сервис для анализа всех сигналов за период и расчета **теоретического win rate** на основе реальных движений цены.

## 🎯 Что делает анализ

1. **Получает все сигналы** за указанный период
2. **Проверяет реальное движение цены** после каждого сигнала (в течение 2 часов)
3. **Определяет успешность сигнала**:
   - Сигнал считается успешным, если цена изменилась на **минимум 2%** в ожидаемом направлении
   - Для LONG сигналов: цена должна вырасти на 2%+
   - Для SHORT сигналов: цена должна упасть на 2%+
4. **Рассчитывает статистику**:
   - Общий win rate
   - Win rate по уровням (Entry/Warning/Observation)
   - Win rate по правилам (LiquiditySqueeze, VolumeDivergence, и т.д.)
   - Win rate по символам
   - Среднее изменение цены для успешных сигналов
   - Топ успешных и неудачных сигналов

## 🚀 Как использовать

### API Endpoint

```
GET /api/Signals/analyze?startTime={startTime}&endTime={endTime}
```

**Параметры:**
- `startTime` (опционально) - Начальное время в формате ISO 8601 (по умолчанию: 7 дней назад)
- `endTime` (опционально) - Конечное время в формате ISO 8601 (по умолчанию: сейчас)

**Примеры:**

```bash
# Анализ сигналов за последние 7 дней
GET /api/Signals/analyze

# Анализ сигналов за последнюю неделю
GET /api/Signals/analyze?startTime=2025-11-17T00:00:00Z&endTime=2025-11-24T00:00:00Z

# Анализ сигналов за конкретный период
GET /api/Signals/analyze?startTime=2025-11-20T00:00:00Z&endTime=2025-11-21T23:59:59Z
```

### Пример ответа

```json
{
  "startTime": "2025-11-17T00:00:00Z",
  "endTime": "2025-11-24T00:00:00Z",
  "totalSignals": 1250,
  "successfulSignals": 487,
  "winRate": 38.96,
  "averagePriceChange": 4.23,
  "averageConfidence": 65.5,
  "byLevel": {
    "Entry": {
      "total": 150,
      "successful": 78,
      "winRate": 52.0,
      "averagePriceChange": 5.8,
      "averageConfidence": 82.3
    },
    "Warning": {
      "total": 450,
      "successful": 180,
      "winRate": 40.0,
      "averagePriceChange": 4.2,
      "averageConfidence": 68.5
    },
    "Observation": {
      "total": 650,
      "successful": 229,
      "winRate": 35.23,
      "averagePriceChange": 3.5,
      "averageConfidence": 55.2
    }
  },
  "byRule": {
    "PriceVelocitySpikeRule": {
      "total": 320,
      "successful": 145,
      "winRate": 45.31,
      "averagePriceChange": 4.8,
      "averageConfidence": 72.1
    },
    "LiquiditySqueezeRule": {
      "total": 280,
      "successful": 112,
      "winRate": 40.0,
      "averagePriceChange": 4.1,
      "averageConfidence": 68.5
    },
    "VolumeDivergenceRule": {
      "total": 400,
      "successful": 156,
      "winRate": 39.0,
      "averagePriceChange": 3.9,
      "averageConfidence": 62.3
    },
    "WhaleAccumulationRule": {
      "total": 250,
      "successful": 74,
      "winRate": 29.6,
      "averagePriceChange": 3.2,
      "averageConfidence": 58.7
    }
  },
  "bySymbol": {
    "BTCUSDT": {
      "total": 45,
      "successful": 18,
      "winRate": 40.0,
      "averagePriceChange": 3.5
    },
    "ETHUSDT": {
      "total": 38,
      "successful": 15,
      "winRate": 39.47,
      "averagePriceChange": 3.8
    }
  },
  "byDirection": {
    "LONG": {
      "total": 1100,
      "successful": 432,
      "winRate": 39.27,
      "averagePriceChange": 4.1
    },
    "SHORT": {
      "total": 150,
      "successful": 55,
      "winRate": 36.67,
      "averagePriceChange": 3.8
    }
  },
  "topSuccessfulSignals": [
    {
      "signalId": "...",
      "symbol": "BTCUSDT",
      "level": "Entry",
      "ruleName": "PriceVelocitySpikeRule",
      "detectedAt": "2025-11-20T14:30:00Z",
      "confidence": 95.5,
      "priceChangePercent": 12.5,
      "direction": "LONG"
    }
  ],
  "topFailedSignals": [
    {
      "signalId": "...",
      "symbol": "ETHUSDT",
      "level": "Warning",
      "ruleName": "VolumeDivergenceRule",
      "detectedAt": "2025-11-19T10:15:00Z",
      "confidence": 70.2,
      "priceChangePercent": 0.8,
      "direction": "LONG"
    }
  ]
}
```

## 📈 Интерпретация результатов

### Общий Win Rate
- **> 50%** - Отличный результат, стратегия работает хорошо
- **40-50%** - Хороший результат, можно оптимизировать
- **30-40%** - Средний результат, нужна настройка порогов
- **< 30%** - Низкий результат, требуется серьезная оптимизация

### Win Rate по уровням
- **Entry сигналы** должны иметь самый высокий win rate (50%+)
- **Warning сигналы** - средний win rate (35-45%)
- **Observation сигналы** - могут иметь более низкий win rate (30-40%)

### Win Rate по правилам
- Сравните эффективность разных правил
- Правила с высоким win rate - более надежные
- Правила с низким win rate - требуют настройки порогов

### Среднее изменение цены
- Показывает среднюю прибыльность успешных сигналов
- Чем выше, тем лучше
- Учитывайте комиссии (обычно 0.1-0.2% за сделку)

## 🔧 Настройка параметров

Параметры анализа можно изменить в `SignalAnalysisService.cs`:

```csharp
// Минимальное изменение цены для успешного сигнала (2%)
private const decimal MinPriceChangePercent = 2.0m;

// Максимальное время после сигнала для проверки движения (2 часа)
private const int MaxLookaheadMinutes = 120;

// Минимальное время после сигнала для проверки движения (5 минут)
private const int MinLookaheadMinutes = 5;
```

## 💡 Рекомендации по использованию

1. **Анализируйте сигналы за разные периоды**:
   - За неделю
   - За месяц
   - За разные рыночные условия (бычий/медвежий рынок)

2. **Сравнивайте результаты**:
   - По уровням сигналов
   - По правилам
   - По символам

3. **Используйте для оптимизации**:
   - Настройте пороги правил на основе win rate
   - Отключите или скорректируйте правила с низким win rate
   - Увеличьте вес правил с высоким win rate

4. **Учитывайте контекст**:
   - Win rate может варьироваться в зависимости от рыночных условий
   - Высокий win rate не всегда означает высокую прибыльность (если среднее изменение цены низкое)
   - Низкий win rate может быть приемлемым, если среднее изменение цены высокое

## 📊 Примеры использования

### PowerShell

```powershell
# Анализ за последние 7 дней
$response = Invoke-RestMethod -Uri "http://localhost:5036/api/Signals/analyze" -Method Get
Write-Host "Win Rate: $($response.winRate)%"
Write-Host "Успешных сигналов: $($response.successfulSignals) из $($response.totalSignals)"

# Анализ за конкретную неделю
$start = "2025-11-17T00:00:00Z"
$end = "2025-11-24T00:00:00Z"
$response = Invoke-RestMethod -Uri "http://localhost:5036/api/Signals/analyze?startTime=$start&endTime=$end" -Method Get
```

### cURL

```bash
# Анализ за последние 7 дней
curl "http://localhost:5036/api/Signals/analyze"

# Анализ за конкретный период
curl "http://localhost:5036/api/Signals/analyze?startTime=2025-11-17T00:00:00Z&endTime=2025-11-24T00:00:00Z"
```

### JavaScript/TypeScript

```typescript
// Анализ за последние 7 дней
const response = await fetch('http://localhost:5036/api/Signals/analyze');
const data = await response.json();
console.log(`Win Rate: ${data.winRate}%`);
console.log(`Успешных: ${data.successfulSignals} из ${data.totalSignals}`);
```

## ⚠️ Важные замечания

1. **Теоретический win rate** - это оценка на основе исторических данных, не гарантия будущих результатов
2. **Учитывайте комиссии** - реальная прибыльность может быть ниже из-за комиссий биржи
3. **Slippage** - реальное исполнение может отличаться от теоретического
4. **Рыночные условия** - win rate может меняться в зависимости от волатильности рынка
5. **Время проверки** - анализ проверяет движение цены в течение 2 часов после сигнала, более долгосрочные движения не учитываются

## 🎯 Следующие шаги

После получения результатов анализа:

1. **Проанализируйте win rate по правилам** - какие правила работают лучше
2. **Настройте пороги** в `appsettings.json` на основе результатов
3. **Отключите или скорректируйте** правила с низким win rate
4. **Повторите анализ** после изменений для проверки улучшений

---

**Готово! Теперь вы можете анализировать эффективность ваших сигналов и оптимизировать стратегию! 🚀**

