# Быстрый старт тестирования - Автоматический подбор растущих токенов

## 🚀 Суть изменений

**Система теперь автоматически выбирает топ растущих токенов за 24 часа** вместо хардкода списка символов.

### Что это означает:

- ✅ **Не нужно добавлять токены вручную** - система сама находит растущие токены
- ✅ **Актуальные данные** - токены обновляются при каждом запуске подбора
- ✅ **Фокус на росте** - анализируются именно растущие токены, а не только популярные
- ✅ **OrderBookDepthSnapshots собираются автоматически** для всех выбранных токенов

---

## 📋 Пошаговая инструкция

### Шаг 1: Проверьте конфигурацию

Откройте `src/BybitAnalytics.Api/appsettings.Development.json`:

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": []  // ← Пустой массив - используем автоматический подбор
  },
  "TokenSelection": {
    "Enabled": true,  // ← Должно быть true
    "TopCount": 15,  // ← Количество топ растущих токенов
    "MinPriceChangePercent": 0,  // ← Минимальный рост (0 = все растущие)
    "IgnoreSymbols": [ "USDCUSDT" ],
    "SymbolSuffixFilter": "USDT"
  }
}
```

### Шаг 2: Запустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### Шаг 3: Проверьте логи - узнайте, какие токены выбраны

В консоли должны появиться записи:

```
[INF] Автоматически выбрано 15 топ растущих токенов (минимум роста: 0%). Символы: SOLUSDT, DOGEUSDT, ADAUSDT, MATICUSDT, ...
[INF] Collecting order book snapshots for 15 symbols.
[INF] Сохранено 15 снимков стакана.
```

**Запишите список токенов** - они будут использоваться для анализа.

**Альтернативный способ узнать список токенов:**
```sql
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";
```

### Шаг 4: Подождите 1-2 минуты

Фоновый сервис собирает OrderBookDepthSnapshots каждые 3 секунды для всех выбранных токенов.

**Ожидаемый результат:**
- За 1 минуту должно быть примерно 20 snapshots для каждого токена
- В базе должны появиться записи для всех выбранных токенов

### Шаг 5: Выберите токен для тестирования

Выберите один токен из автоматически выбранных (например, первый в списке) для сбора свечей.

**Пример:** Если в логах: `Символы: SOLUSDT, DOGEUSDT, ADAUSDT, ...`
Используйте `SOLUSDT` для тестирования.

### Шаг 6: Соберите свечи для выбранного токена

**Через веб-интерфейс:**
1. Откройте: `https://localhost:7122`
2. В форме **"Сбор данных"** укажите:
   - **Символ**: выберите токен из автоматически выбранных (например, `SOLUSDT`)
   - **Интервал**: `60`
   - **Начальное время**: выберите время 2-3 дня назад
   - **Конечное время**: текущее время
   - ✅ Включите чекбокс **"Ордербук"**
3. Нажмите **"Собрать данные"**

**Через API:**
```powershell
# Замените 'SYMBOL' на токен из автоматически выбранных
$symbol = "SOLUSDT"  # Используйте токен из автоматически выбранных
$body = @{
    symbol = $symbol
    interval = "60"
    startTime = (Get-Date).AddDays(-2).ToString("yyyy-MM-ddTHH:mm:ss+03:00")
    endTime = (Get-Date).ToString("yyyy-MM-ddTHH:mm:ss+03:00")
    includeOrderBookSnapshot = $true
} | ConvertTo-Json

Invoke-RestMethod -Uri "https://localhost:7122/api/marketdata/ingest" `
    -Method POST `
    -Body $body `
    -ContentType "application/json" `
    -SkipCertificateCheck
```

### Шаг 7: Проверьте данные в базе

```sql
-- Список всех токенов, для которых собираются snapshots
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";

-- Проверка свечей для выбранного токена (замените 'SYMBOL')
SELECT COUNT(*) FROM "Candles" 
WHERE "Symbol" = 'SYMBOL' AND "Interval" = '60';

-- Проверка snapshots для выбранного токена (замените 'SYMBOL')
SELECT COUNT(*) FROM "OrderBookDepthSnapshots" 
WHERE "Symbol" = 'SYMBOL';
```

**Ожидаемый результат:**
- ✅ Минимум 3 свечи (для velocity метрик)
- ✅ Минимум 10-20 snapshots (для анализа истощения ликвидности)

### Шаг 8: Протестируйте через API

**Через PowerShell скрипт:**
```powershell
# Замените 'SYMBOL' на токен из автоматически выбранных
.\test_velocity_api.ps1 -Symbol SYMBOL -Interval 60 -LookbackHours 24
```

**Через браузер:**
```
https://localhost:7122/api/dashboard?symbol=SYMBOL&interval=60&lookbackHours=24
```

**Замените `SYMBOL` на токен из автоматически выбранных.**

---

## 🔍 Как проверить, какие токены выбраны

### Метод 1: Через логи приложения

В консоли должны быть записи:
```
[INF] Автоматически выбрано {Count} топ растущих токенов (минимум роста: {MinPercent}%). Символы: {Symbols}
```

### Метод 2: Через базу данных

```sql
SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";
```

### Метод 3: Через скрипт поиска

```powershell
.\find_growing_tokens.ps1 -MinGrowthPercent 0 -Limit 15
```

---

## ⚙️ Настройка автоматического подбора

### Изменить количество токенов

```json
{
  "TokenSelection": {
    "TopCount": 20  // Количество топ растущих токенов
  }
}
```

### Фильтр по минимальному росту

```json
{
  "TokenSelection": {
    "MinPriceChangePercent": 5.0  // Только токены с ростом >= 5%
  }
}
```

**Примеры:**
- `MinPriceChangePercent: 0` - все растущие токены (даже 0.01%)
- `MinPriceChangePercent: 5.0` - только токены с ростом >= 5%
- `MinPriceChangePercent: 10.0` - только токены с сильным ростом >= 10%

---

## ✅ Чек-лист готовности

- [ ] `OrderBookIngestion.Enabled = true` и `TokenSelection.Enabled = true`
- [ ] Приложение запущено
- [ ] В логах есть запись: `"Автоматически выбрано {Count} топ растущих токенов"`
- [ ] В логах есть записи о сборе snapshots каждые 3 секунды
- [ ] Проверен список автоматически выбранных токенов (через логи или базу)
- [ ] Собраны свечи для одного из выбранных токенов (минимум 3 штуки)
- [ ] В базе есть OrderBookDepthSnapshots для выбранных токенов (минимум 10 штук на токен)
- [ ] API `/api/dashboard?symbol=SYMBOL&interval=60&lookbackHours=24` возвращает velocity метрики

---

## 📝 Важные замечания

1. **Токены выбираются автоматически** - не нужно добавлять их вручную в конфигурацию
2. **OrderBookDepthSnapshots собираются автоматически** для всех выбранных токенов
3. **Свечи нужно собрать вручную** для конкретного токена через форму или API
4. **Список токенов может меняться** в зависимости от текущего рынка
5. **Для тестирования используйте токены из автоматически выбранных**

---

## 🔗 Дополнительная информация

- Подробная инструкция: `TESTING_VELOCITY_METRICS.md`
- Автоматический подбор токенов: `AUTOMATIC_TOKEN_SELECTION.md`
- Поиск растущих токенов: `find_growing_tokens.ps1`

