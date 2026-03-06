# Быстрый тест Velocity метрик

## Минимальный тест (5 минут)

### 1. Запустите приложение

```bash
cd src/BybitAnalytics.Api
dotnet run
```

### 2. Соберите данные

**Через браузер:**
1. Откройте `https://localhost:7122`
2. Проверьте логи приложения - там будет список автоматически выбранных растущих токенов
3. Выберите один токен из списка (например, первый)
4. В форме "Собрать данные" укажите:
   - Символ: выберите токен из автоматически выбранных (например, `SOLUSDT`, `DOGEUSDT`)
   - Интервал: `60`
   - Время: последние 2-3 дня (чтобы захватить период роста)
   - ✅ Включите чекбокс "Ордербук" (собирает простой snapshot стакана)
5. Нажмите "Собрать данные"

**Важно:** Для анализа истощения ликвидности нужны `OrderBookDepthSnapshots`, которые собираются **автоматически** фоновым сервисом для всех выбранных растущих токенов. Убедитесь, что:
- В `appsettings.Development.json` указано `"OrderBookIngestion": { "Enabled": true }` и `"TokenSelection": { "Enabled": true }`
- Фоновый сервис работает (собирает данные каждые 3 секунды)
- В логах есть запись: `"Автоматически выбрано {Count} топ растущих токенов"`
- В базе есть записи в таблице `OrderBookDepthSnapshots` для автоматически выбранных токенов

**Через API:**
```bash
# Замените 'SYMBOL' на токен из автоматически выбранных (см. логи приложения)
curl -X POST "https://localhost:7122/api/marketdata/ingest" \
  -H "Content-Type: application/json" \
  -k \
  -d '{
    "symbol": "SYMBOL",  // Используйте токен из автоматически выбранных
    "interval": "60",
    "startTime": "2025-01-10T00:00:00+03:00",
    "endTime": "2025-01-13T00:00:00+03:00",
    "includeOrderBookSnapshot": true
  }'
```

### 3. Проверьте через PowerShell скрипт

```powershell
.\test_velocity_api.ps1 -Symbol BTCUSDT -Interval 60 -LookbackHours 24
```

**Ожидаемый результат:**
- ✓ Velocity метрики: N записей (где N > 0)
- ✓ Статистика содержит velocity метрики

### 4. Проверьте через браузер

1. Откройте: `https://localhost:7122/api/dashboard?symbol=BTCUSDT&interval=60&lookbackHours=24`
2. Найдите в JSON ответе:
   - `"velocityMetrics": [...]` - должен быть не пустой массив
   - `"statistics"` → `"averagePriceVelocity"` - должно быть значение

---

## Быстрая проверка через SQL

```sql
-- Проверка velocity метрик в базе
SELECT COUNT(*) FROM "VelocityMetrics" WHERE "Symbol" = 'BTCUSDT';

-- Просмотр последних записей
SELECT 
    "OpenTime",
    "PriceVelocity",
    "PriceAcceleration",
    "VolumeVelocity",
    "VolumeAcceleration"
FROM "VelocityMetrics"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "OpenTime" DESC
LIMIT 5;
```

---

## Если что-то не работает

1. **Velocity метрики пустые** → Соберите больше данных (минимум 3 свечи)
2. **API не отвечает** → Проверьте, что приложение запущено
3. **Ошибки в логах** → Проверьте файл `Logs/api-*.log`

---

## Полная инструкция

См. `TESTING_VELOCITY_METRICS.md` для подробного тестирования.

