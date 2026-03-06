# Документация API BybitAnalytics

## Health Checks

### `/health`
Общая проверка здоровья системы. Возвращает статус всех health checks.

**Пример запроса:**
```bash
GET /health
```

**Ответ:**
```json
{
  "status": "Healthy",
  "totalDuration": "00:00:00.1234567",
  "entries": {
    "database": {
      "status": "Healthy",
      "duration": "00:00:00.0123456"
    },
    "bybit_api": {
      "status": "Healthy",
      "duration": "00:00:00.0987654"
    }
  }
}
```

### `/health/ready`
Проверка готовности системы (readiness). Проверяет критичные зависимости (БД, Bybit API).

### `/health/live`
Проверка жизнеспособности (liveness). Всегда возвращает Healthy, если приложение запущено.

---

## Метрики производительности

### `GET /api/Metrics/symbol-processing`
Получает статистику обработки символов.

**Пример запроса:**
```bash
GET /api/Metrics/symbol-processing
```

**Ответ:**
```json
{
  "totalProcessed": 100,
  "averageTime": "00:00:00.123",
  "minTime": "00:00:00.045",
  "maxTime": "00:00:00.567",
  "totalSignalsGenerated": 15,
  "symbolsWithSignals": 8
}
```

### `GET /api/Metrics/rules`
Получает статистику по правилам детекции сигналов.

**Пример запроса:**
```bash
GET /api/Metrics/rules
```

**Ответ:**
```json
{
  "PriceVelocitySpike": {
    "ruleName": "PriceVelocitySpike",
    "totalEvaluations": 400,
    "totalTriggers": 25,
    "triggerRate": 6.25,
    "triggersByLevel": {
      "Observation": 15,
      "Warning": 8,
      "Entry": 2
    }
  },
  "LiquiditySqueeze": {
    "ruleName": "LiquiditySqueeze",
    "totalEvaluations": 400,
    "totalTriggers": 12,
    "triggerRate": 3.0,
    "triggersByLevel": {
      "Observation": 8,
      "Warning": 3,
      "Entry": 1
    }
  }
}
```

### `POST /api/Metrics/reset`
Сбрасывает все метрики производительности.

**Пример запроса:**
```bash
POST /api/Metrics/reset
```

**Ответ:**
```json
{
  "message": "Metrics reset successfully",
  "resetTime": "2024-01-15T10:30:00Z"
}
```

---

## Сигналы

### `GET /api/Signals/statistics`
Получает статистику по сигналам за указанный период.

**Параметры запроса:**
- `startTime` (опционально) - начальное время (по умолчанию: 7 дней назад)
- `endTime` (опционально) - конечное время (по умолчанию: сейчас)
- `symbol` (опционально) - фильтр по символу

**Пример запроса:**
```bash
GET /api/Signals/statistics?startTime=2024-01-01T00:00:00Z&endTime=2024-01-15T00:00:00Z&symbol=BTCUSDT
```

**Ответ:**
```json
{
  "totalSignals": 45,
  "startTime": "2024-01-01T00:00:00Z",
  "endTime": "2024-01-15T00:00:00Z",
  "symbol": "BTCUSDT",
  "byLevel": {
    "Observation": 20,
    "Warning": 15,
    "Entry": 10
  },
  "byRule": {
    "PriceVelocitySpike": 18,
    "LiquiditySqueeze": 12,
    "VolumeDivergence": 10,
    "WhaleAccumulation": 5
  },
  "confirmedSignals": 8,
  "averageConfidence": 72.5,
  "topSymbols": {
    "BTCUSDT": 15,
    "ETHUSDT": 12,
    "SOLUSDT": 8
  }
}
```

### `GET /api/Signals/latest`
Получает последние сигналы.

**Параметры запроса:**
- `symbol` (опционально) - фильтр по символу
- `count` (опционально) - количество сигналов (по умолчанию: 20)
- `level` (опционально) - фильтр по уровню (1=Observation, 2=Warning, 3=Entry)

**Пример запроса:**
```bash
GET /api/Signals/latest?count=10&level=3
```

**Ответ:**
```json
[
  {
    "id": "123e4567-e89b-12d3-a456-426614174000",
    "symbol": "BTCUSDT",
    "level": 3,
    "detectedAtUtc": "2024-01-15T10:30:00Z",
    "ruleName": "PriceVelocitySpike",
    "confidence": 85.5,
    "reason": "Сильный всплеск скорости цены: 8.5%/мин",
    "isConfirmed": false
  }
]
```

### `GET /api/Signals/active-tokens`
Получает список активных токенов (токены с данными за последний период).

**Параметры запроса:**
- `hours` (опционально) - период в часах (по умолчанию: из конфигурации SignalGeneration.LookbackHours)

**Пример запроса:**
```bash
GET /api/Signals/active-tokens?hours=24
```

**Ответ:**
```json
{
  "totalTokens": 100,
  "lookbackHours": 24,
  "tokens": [
    {
      "symbol": "BTCUSDT",
      "signalCount": 5,
      "lastSignalTime": "2024-01-15T10:30:00Z",
      "signalsByLevel": {
        "Observation": 2,
        "Warning": 2,
        "Entry": 1
      }
    },
    {
      "symbol": "ETHUSDT",
      "signalCount": 3,
      "lastSignalTime": "2024-01-15T09:15:00Z",
      "signalsByLevel": {
        "Observation": 1,
        "Warning": 1,
        "Entry": 1
      }
    }
  ]
}
```

---

## Использование для мониторинга

### Рекомендуемые проверки:

1. **Ежедневная проверка метрик:**
   ```bash
   # Проверка производительности
   curl http://localhost:5036/api/Metrics/symbol-processing
   
   # Проверка статистики правил
   curl http://localhost:5036/api/Metrics/rules
   
   # Статистика сигналов за последние 7 дней
   curl http://localhost:5036/api/Signals/statistics
   ```

2. **Мониторинг здоровья системы:**
   ```bash
   # Общая проверка
   curl http://localhost:5036/health
   
   # Проверка готовности
   curl http://localhost:5036/health/ready
   ```

3. **Анализ эффективности правил:**
   - Используйте `GET /api/Metrics/rules` для получения trigger rate каждого правила
   - Если trigger rate слишком высокий (>10%) - возможно, пороги слишком низкие
   - Если trigger rate слишком низкий (<1%) - возможно, пороги слишком высокие

4. **Оптимизация порогов:**
   - Соберите статистику за 1-2 недели через `GET /api/Signals/statistics`
   - Проанализируйте распределение сигналов по уровням и правилам
   - Настройте пороги в `appsettings.json` → `SignalRuleThresholds`
   - Сбросьте метрики через `POST /api/Metrics/reset` и соберите новые данные

---

## Swagger UI

Полная документация API доступна через Swagger UI:
```
http://localhost:5036/swagger
```

