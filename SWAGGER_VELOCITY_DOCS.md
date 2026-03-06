# Swagger документация для Velocity метрик

## Обзор

Добавлена полная Swagger документация для Velocity метрик и всех связанных моделей ответа.

## Что было добавлено

### 1. XML комментарии для всех моделей

- ✅ **DashboardResponse** - основной ответ дашборда
- ✅ **VelocityMetricsPoint** - метрики скорости и ускорения цены/объёма
- ✅ **LiquidityDrainEventPoint** - события истощения ликвидности
- ✅ **CandlePoint** - данные свечей (OHLCV)
- ✅ **VolumeAnomalyPoint** - аномалии объёма
- ✅ **OrderBookPoint** - snapshot'ы стакана
- ✅ **DashboardStatistics** - агрегированная статистика

### 2. Улучшенная документация контроллера

- ✅ Подробные описания параметров запроса
- ✅ Описание ответов и кодов статусов
- ✅ Примеры использования

### 3. Настройка Swagger

- ✅ Включена генерация XML комментариев
- ✅ Настроено чтение XML файлов из проектов
- ✅ Добавлена информация об API (название, версия, описание)

## Как проверить Swagger документацию

### Шаг 1: Запустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### Шаг 2: Откройте Swagger UI

Откройте в браузере: `https://localhost:7122/swagger`

### Шаг 3: Найдите endpoint Dashboard

1. Найдите раздел **"Dashboard"**
2. Найдите endpoint **"GET /api/Dashboard"**
3. Кликните на него для просмотра документации

### Шаг 4: Проверьте документацию Velocity метрик

В разделе **"Responses"** → **"200"** → **"Schema"** вы увидите:

#### DashboardResponse
- `velocityMetrics` - массив `VelocityMetricsPoint`
  - `openTime` - время открытия свечи
  - `priceVelocity` - скорость изменения цены (%)
  - `priceAcceleration` - ускорение изменения цены
  - `volumeVelocity` - скорость изменения объёма (%)
  - `volumeAcceleration` - ускорение изменения объёма

- `liquidityDrainEvents` - массив `LiquidityDrainEventPoint`
  - `startTime` - время начала события
  - `endTime` - время окончания события
  - `bidDrainSpeedPercentPerMinute` - скорость истощения bid ликвидности
  - `askDrainSpeedPercentPerMinute` - скорость истощения ask ликвидности
  - `costToMoveBidVelocityPercentPerMinute` - скорость изменения cost-to-move для bid
  - `costToMoveAskVelocityPercentPerMinute` - скорость изменения cost-to-move для ask
  - `isSignificant` - флаг значимости события
  - `triggerReason` - причина детекции

- `statistics` - объект `DashboardStatistics`
  - `averagePriceVelocity` - средняя скорость изменения цены
  - `averagePriceAcceleration` - среднее ускорение изменения цены
  - `averageVolumeVelocity` - средняя скорость изменения объёма
  - `averageVolumeAcceleration` - среднее ускорение изменения объёма

### Шаг 5: Протестируйте endpoint

1. Кликните **"Try it out"** в Swagger UI
2. Заполните параметры:
   - `symbol`: `BTCUSDT`
   - `interval`: `60`
   - `lookbackHours`: `24`
   - `startTime` и `endTime` (опционально)
3. Кликните **"Execute"**
4. Проверьте ответ - должны быть `velocityMetrics` в JSON

## Пример ответа с Velocity метриками

```json
{
  "symbol": "BTCUSDT",
  "interval": "60",
  "candles": [...],
  "volumeAnomalies": [...],
  "orderBookSnapshots": [...],
  "velocityMetrics": [
    {
      "openTime": "2025-01-13T10:00:00+03:00",
      "priceVelocity": 0.5,
      "priceAcceleration": 0.1,
      "volumeVelocity": 15.3,
      "volumeAcceleration": 2.4
    }
  ],
  "liquidityDrainEvents": [
    {
      "startTime": "2025-01-13T10:00:00+03:00",
      "endTime": "2025-01-13T10:05:00+03:00",
      "bidDrainSpeedPercentPerMinute": -2.5,
      "askDrainSpeedPercentPerMinute": -1.8,
      "costToMoveBidVelocityPercentPerMinute": 1.2,
      "costToMoveAskVelocityPercentPerMinute": 0.9,
      "isSignificant": true,
      "triggerReason": "Bid depth decreased by 15% in 5 minutes"
    }
  ],
  "statistics": {
    "averageVolume": 1234567.89,
    "volumeStdDev": 234567.89,
    "averageSpread": 0.5,
    "averageImbalance": 1.1,
    "averageReturn": 0.3,
    "averagePriceVelocity": 0.2,
    "averagePriceAcceleration": 0.05,
    "averageVolumeVelocity": 8.5,
    "averageVolumeAcceleration": 1.2
  }
}
```

## Проверка XML комментариев

### Убедитесь, что XML файлы генерируются

После сборки должны появиться файлы:
- `src/BybitAnalytics.Api/bin/Debug/net8.0/BybitAnalytics.Api.xml`
- `src/BybitAnalytics.Application/bin/Debug/net8.0/BybitAnalytics.Application.xml`

### Проверьте наличие XML файлов

```powershell
# Проверка XML файлов
Test-Path "src/BybitAnalytics.Api/bin/Debug/net8.0/BybitAnalytics.Api.xml"
Test-Path "src/BybitAnalytics.Application/bin/Debug/net8.0/BybitAnalytics.Application.xml"
```

## Настройки в проектах

### BybitAnalytics.Api.csproj

```xml
<PropertyGroup>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  <NoWarn>$(NoWarn);1591</NoWarn>
</PropertyGroup>
```

### BybitAnalytics.Application.csproj

```xml
<PropertyGroup>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  <NoWarn>$(NoWarn);1591</NoWarn>
</PropertyGroup>
```

## Важные замечания

1. **XML комментарии обязательны** для Swagger документации
2. **После добавления комментариев** необходимо пересобрать проект
3. **Swagger UI автоматически обновляется** при запуске приложения
4. **Документация доступна** только после первого запуска приложения

## Структура документации в Swagger

```
Bybit Analytics API v1
├── Dashboard
│   └── GET /api/Dashboard
│       ├── Parameters
│       │   ├── symbol (required) - Биржевой тикер
│       │   ├── interval - Интервал свечей
│       │   ├── lookbackHours - Количество часов для анализа
│       │   ├── startTime - Начальное время (опционально)
│       │   └── endTime - Конечное время (опционально)
│       ├── Responses
│       │   ├── 200 - DashboardResponse
│       │   │   ├── velocityMetrics (VelocityMetricsPoint[])
│       │   │   ├── liquidityDrainEvents (LiquidityDrainEventPoint[])
│       │   │   └── statistics (DashboardStatistics)
│       │   └── 400 - Bad Request
│       └── Schemas
│           ├── DashboardResponse
│           ├── VelocityMetricsPoint
│           ├── LiquidityDrainEventPoint
│           └── DashboardStatistics
```

## Дополнительная информация

- Подробная документация по Velocity метрикам: `TESTING_VELOCITY_METRICS.md`
- Инструкция по тестированию: `QUICK_TEST_VELOCITY.md`
- API документация доступна по адресу: `https://localhost:7122/swagger`

