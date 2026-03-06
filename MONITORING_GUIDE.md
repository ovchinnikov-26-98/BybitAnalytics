# Руководство по мониторингу и сбору статистики

## 🚀 Запуск системы

### 1. Запустить приложение

```bash
# Из корневой директории проекта
dotnet run --project src/BybitAnalytics.Api/BybitAnalytics.Api.csproj
```

Или через Visual Studio / Rider - просто запустить проект `BybitAnalytics.Api`

### 2. Проверить, что всё работает

#### Проверка Health Checks:
```bash
# Общая проверка здоровья
curl http://localhost:5036/health

# Проверка готовности (БД, API)
curl http://localhost:5036/health/ready

# Проверка жизнеспособности
curl http://localhost:5036/health/live
```

**Ожидаемый результат:** `Healthy` или `Degraded` (не `Unhealthy`)

#### Проверка Swagger:
Откройте в браузере: `http://localhost:5036/swagger`

---

## 📊 Мониторинг работы системы

### Ежедневные проверки (первые 1-2 недели)

#### 1. Проверка метрик производительности

**API Endpoint:** `GET /api/Metrics/symbol-processing`

**Пример запроса:**
```bash
curl http://localhost:5036/api/Metrics/symbol-processing
```

**Что смотреть:**
- `totalProcessed` - сколько токенов обработано
- `averageTime` - среднее время обработки (должно быть < 5 секунд)
- `totalSignalsGenerated` - сколько сигналов сгенерировано
- `symbolsWithSignals` - для скольких токенов найдены сигналы

**Пример ответа:**
```json
{
  "totalProcessed": 1500,
  "averageTime": "00:00:02.345",
  "minTime": "00:00:00.123",
  "maxTime": "00:00:05.678",
  "totalSignalsGenerated": 45,
  "symbolsWithSignals": 12
}
```

#### 2. Статистика по правилам

**API Endpoint:** `GET /api/Metrics/rules`

**Пример запроса:**
```bash
curl http://localhost:5036/api/Metrics/rules
```

**Что смотреть:**
- `triggerRate` - процент срабатываний каждого правила
- `totalTriggers` - сколько раз правило сработало
- `triggersByLevel` - распределение по уровням

**Пример ответа:**
```json
{
  "PriceVelocitySpike": {
    "ruleName": "PriceVelocitySpike",
    "totalEvaluations": 1500,
    "totalTriggers": 120,
    "triggerRate": 8.0,
    "triggersByLevel": {
      "Observation": 80,
      "Warning": 30,
      "Entry": 10
    }
  }
}
```

#### 3. Статистика по сигналам

**API Endpoint:** `GET /api/Signals/statistics`

**Пример запроса:**
```bash
# За последние 7 дней
curl "http://localhost:5036/api/Signals/statistics?startTime=2024-01-01T00:00:00Z&endTime=2024-01-08T00:00:00Z"

# За последние 24 часа (по умолчанию)
curl http://localhost:5036/api/Signals/statistics
```

**Что смотреть:**
- `totalSignals` - общее количество сигналов
- `signalsByLevel` - распределение по уровням
- `signalsByRule` - распределение по правилам
- `topSymbols` - топ токенов по количеству сигналов

**Пример ответа:**
```json
{
  "totalSignals": 45,
  "signalsByLevel": {
    "Observation": 25,
    "Warning": 15,
    "Entry": 5
  },
  "signalsByRule": {
    "PriceVelocitySpike": 20,
    "LiquiditySqueeze": 15,
    "VolumeDivergence": 7,
    "WhaleAccumulation": 3
  },
  "topSymbols": [
    { "symbol": "BTCUSDT", "count": 8 },
    { "symbol": "ETHUSDT", "count": 6 }
  ]
}
```

#### 4. Последние сигналы

**API Endpoint:** `GET /api/Signals/latest`

**Пример запроса:**
```bash
# Последние 10 сигналов
curl "http://localhost:5036/api/Signals/latest?limit=10"

# Только Entry уровень
curl "http://localhost:5036/api/Signals/latest?limit=10&minLevel=Entry"
```

**Что смотреть:**
- Какие токены дают сигналы
- Какие правила срабатывают
- Уровни confidence
- Время обнаружения

---

## 📝 Что записывать (дневник наблюдений)

### Ежедневно записывать:

1. **Общая статистика:**
   - Дата и время проверки
   - Количество обработанных токенов
   - Количество сгенерированных сигналов
   - Среднее время обработки

2. **Распределение сигналов:**
   - По уровням: Observation / Warning / Entry
   - По правилам: какое правило сработало чаще
   - По токенам: какие токены дают больше сигналов

3. **Наблюдения:**
   - Много ли ложных срабатываний?
   - Какие токены чаще дают сигналы?
   - Есть ли паттерны по времени дня?
   - Какие правила работают лучше?

4. **Проблемы (если есть):**
   - Ошибки в логах
   - Проблемы с Telegram уведомлениями
   - Медленная обработка
   - Отсутствие сигналов (если ожидались)

### Пример записи:

```
📅 2024-01-15

✅ Система работает нормально
📊 Обработано: 1500 токенов
📈 Сигналов: 45 (Observation: 25, Warning: 15, Entry: 5)
⏱️ Среднее время: 2.3 сек

🔍 Наблюдения:
- PriceVelocitySpike срабатывает чаще всего (20 сигналов)
- BTCUSDT дал 8 сигналов (самый активный)
- Большинство сигналов уровня Observation
- Нет проблем с производительностью

⚠️ Проблемы:
- Нет
```

---

## 🎯 Что делать с собранной статистикой

### Через 1 неделю:

1. **Проанализировать распределение:**
   - Если слишком много сигналов → повысить пороги
   - Если слишком мало сигналов → понизить пороги
   - Если только Observation → пороги Warning/Entry слишком высокие

2. **Настроить пороги в `appsettings.json`:**
   ```json
   {
     "SignalRuleThresholds": {
       "PriceVelocitySpike": {
         "ObservationPriceVelocity": 2.0,  // Увеличить если много сигналов
         "WarningPriceVelocity": 4.0,
         "EntryPriceVelocity": 6.0
       }
     }
   }
   ```

3. **Повторить цикл:**
   - Запустить с новыми порогами
   - Собрать статистику ещё неделю
   - Снова проанализировать

### Через 2 недели:

1. **Оценить качество сигналов:**
   - Если есть размеченные события → сравнить с сигналами
   - Запустить backtesting на исторических данных
   - Посчитать Precision/Recall

2. **Принять решение:**
   - Если качество хорошее → переходить к Фазе 2
   - Если нужно улучшить → продолжить настройку порогов

---

## 🔍 Детальная проверка работы

### Проверка Background Services

#### 1. OrderBookDepthIngestionHostedService
**Что делает:** Собирает стаканы каждые 3 секунды

**Как проверить:**
```sql
-- В базе данных
SELECT COUNT(*), MAX("CapturedAtUtc") 
FROM "OrderBookDepthSnapshots" 
WHERE "Symbol" = 'BTCUSDT';
```

Должны быть свежие записи (последняя не старше 5 минут).

#### 2. SignalGenerationHostedService
**Что делает:** Генерирует сигналы каждые 60 секунд

**Как проверить:**
- Проверить логи: должны быть записи о генерации сигналов
- Проверить API: `GET /api/Signals/latest` - должны быть свежие сигналы
- Проверить метрики: `GET /api/Metrics/symbol-processing` - должно расти `totalProcessed`

### Проверка Telegram уведомлений

1. **Проверить настройки:**
   - `Telegram:Enabled = true`
   - `Telegram:BotToken` заполнен
   - `Telegram:ChatId` заполнен

2. **Проверить логи:**
   - Должны быть записи "✅ Telegram уведомление отправлено"
   - Не должно быть ошибок "❌ Ошибка при отправке"

3. **Проверить в Telegram:**
   - Должны приходить уведомления о сигналах
   - Должно быть уведомление о запуске бота

---

## 📊 Автоматизация мониторинга

### Скрипт для ежедневной проверки (PowerShell):

```powershell
# daily-check.ps1
$baseUrl = "http://localhost:5036"

Write-Host "🔍 Проверка системы..." -ForegroundColor Cyan

# Health Check
$health = Invoke-RestMethod "$baseUrl/health"
Write-Host "Health: $($health.Status)" -ForegroundColor $(if ($health.Status -eq "Healthy") { "Green" } else { "Yellow" })

# Метрики
$metrics = Invoke-RestMethod "$baseUrl/api/Metrics/symbol-processing"
Write-Host "📊 Обработано токенов: $($metrics.totalProcessed)"
Write-Host "📈 Сигналов: $($metrics.totalSignalsGenerated)"
Write-Host "⏱️ Среднее время: $($metrics.averageTime)"

# Статистика сигналов
$stats = Invoke-RestMethod "$baseUrl/api/Signals/statistics"
Write-Host "📊 Всего сигналов: $($stats.totalSignals)"
Write-Host "   - Observation: $($stats.signalsByLevel.Observation)"
Write-Host "   - Warning: $($stats.signalsByLevel.Warning)"
Write-Host "   - Entry: $($stats.signalsByLevel.Entry)"

# Последние сигналы
$latest = Invoke-RestMethod "$baseUrl/api/Signals/latest?limit=5"
Write-Host "`n🔔 Последние 5 сигналов:"
$latest | ForEach-Object {
    Write-Host "   - $($_.symbol): $($_.level) ($($_.ruleName))" -ForegroundColor Yellow
}
```

**Запуск:**
```powershell
.\daily-check.ps1
```

---

## ⚠️ Что делать если что-то не работает

### Сигналы не генерируются:
1. Проверить логи на ошибки
2. Проверить, что есть данные в БД (свечи, стаканы)
3. Проверить, что background services запущены
4. Проверить пороги в `appsettings.json` (может быть слишком высокие)

### Telegram уведомления не приходят:
1. Проверить настройки в `appsettings.json`
2. Проверить логи на ошибки отправки
3. Проверить, что бот добавлен в чат
4. Проверить rate limits Telegram API

### Медленная обработка:
1. Проверить метрики: `GET /api/Metrics/symbol-processing`
2. Проверить логи на ошибки
3. Проверить подключение к БД
4. Проверить подключение к Bybit API

---

## 📅 Рекомендуемый график

### День 1-3: Первичная проверка
- ✅ Запустить систему
- ✅ Проверить health checks
- ✅ Убедиться, что сигналы генерируются
- ✅ Проверить Telegram уведомления

### День 4-7: Ежедневный мониторинг
- 📊 Ежедневно собирать статистику
- 📝 Записывать наблюдения
- 🔍 Анализировать паттерны

### Неделя 2: Анализ и настройка
- 📈 Проанализировать собранную статистику
- ⚙️ Настроить пороги
- 🔄 Повторить цикл

### Неделя 3+: Принятие решения
- ✅ Если качество хорошее → Фаза 2
- ⚙️ Если нужно улучшить → продолжить настройку

---

## 🎯 Итоговая цель

**Через 1-2 недели у вас должно быть:**
- ✅ Понимание, как часто генерируются сигналы
- ✅ Понимание, какие правила работают лучше
- ✅ Настроенные пороги для оптимального баланса
- ✅ Готовность к переходу на Фазу 2 (улучшение аналитики)

**Не нужно просто ждать - нужно активно мониторить и анализировать!** 📊




