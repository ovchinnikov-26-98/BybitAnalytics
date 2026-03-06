# Быстрый старт: Проверка работы системы

## Шаг 1: Запуск приложения

```bash
cd src/BybitAnalytics.Api
dotnet run
```

**Что должно произойти:**
- Приложение запустится на `http://localhost:5036` и `https://localhost:7122`
- В консоли появятся логи о запуске
- Фоновый сервис начнёт собирать данные стакана каждые 3 секунды

## Шаг 2: Проверка логов

### В консоли вы должны увидеть:

```
[INF] Application started. Press Ctrl+C to shut down.
[INF] Now listening on: http://localhost:5036
[INF] Now listening on: https://localhost:7122
[INF] Collecting order book snapshots for {Count} symbols.
[INF] Сохранено {Count} снимков стакана.
```

### В файле логов (`src/BybitAnalytics.Api/Logs/api-*.log`):

Откройте последний файл лога и проверьте:
- Логи должны повторяться каждые 3 секунды
- Должны быть записи о сборе стаканов для разных тикеров
- Не должно быть ошибок (ERROR, ERR)

## Шаг 3: Проверка данных в базе данных

### Вариант 1: Через DB Viewer (рекомендуется)

1. Откройте DB Viewer (DBeaver, pgAdmin, DataGrip)
2. Подключитесь к PostgreSQL:
   - Host: `localhost`
   - Port: `5432`
   - Database: `bybit_analytics_dev`
   - Username: `postgres`
   - Password: `postgres`

3. Выполните SQL запрос:
   ```sql
   SELECT COUNT(*) FROM "OrderBookDepthSnapshots";
   ```

4. Ожидаемый результат:
   - Количество записей должно увеличиваться каждые 3 секунды
   - За 1 минуту должно быть примерно 20 записей (для каждого тикера)

### Вариант 2: Через командную строку

```bash
# Подключение к PostgreSQL
psql -U postgres -d bybit_analytics_dev

# Выполнение SQL запроса
SELECT COUNT(*) FROM "OrderBookDepthSnapshots";
```

### Вариант 3: Использование SQL скрипта

```bash
# Выполнение проверочного скрипта
psql -U postgres -d bybit_analytics_dev -f check_data.sql
```

## Шаг 4: Проверка автоматического подбора тикеров

1. Откройте `src/BybitAnalytics.Api/appsettings.Development.json`
2. Проверьте настройки:
   ```json
   "TokenSelection": {
     "Enabled": true,
     "TopCount": 10
   }
   ```

3. Выполните SQL запрос:
   ```sql
   SELECT DISTINCT "Symbol" 
   FROM "OrderBookDepthSnapshots"
   ORDER BY "Symbol";
   ```

4. Ожидаемый результат:
   - Должны быть тикеры из конфигурации: `BTCUSDT`, `ETHUSDT`, `SOLUSDT`
   - Должны быть топ-10 тикеров по объёму торговли (автоматически выбранные)
   - Общее количество тикеров должно быть примерно 10-15

## Шаг 5: Проверка метрик стакана

Выполните SQL запрос:

```sql
SELECT 
    "Symbol",
    "BestBidPrice",
    "BestAskPrice",
    "SpreadPercent",
    "TotalBidVolume",
    "TotalAskVolume",
    "BidAskRatio",
    "BidDepth1Percent",
    "AskDepth1Percent"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 5;
```

**Ожидаемые значения:**
- `SpreadPercent` должен быть > 0 и обычно < 1%
- `BidAskRatio` должен быть близок к 1
- `BidDepth1Percent` и `AskDepth1Percent` должны быть > 0
- Значения должны изменяться во времени

## Шаг 6: Проверка работы API

1. Откройте Swagger UI: `https://localhost:7122/swagger`

2. Проверьте доступные endpoints:
   - `GET /api/dashboard` - получение данных дашборда
   - `POST /api/marketdata/ingest` - ручной сбор данных
   - `GET /api/pumpevents` - получение событий пампов/дампов

3. Проверьте главную страницу: `https://localhost:7122/`
   - Должна загрузиться страница с формой для сбора данных
   - Должна быть возможность построить дашборд

## Быстрая проверка через PowerShell

Выполните скрипт для быстрой проверки:

```powershell
.\check_system.ps1
```

Скрипт проверит:
- Наличие логов
- Конфигурацию
- Запущенный процесс
- Выведет рекомендации

## Что делать, если что-то не работает

### Проблема: Нет данных в базе

1. Проверьте, что PostgreSQL запущен
2. Проверьте строку подключения в `appsettings.Development.json`
3. Проверьте логи на наличие ошибок
4. Убедитесь, что миграции применены: `dotnet ef database update`

### Проблема: Нет логов о сборе стаканов

1. Проверьте `OrderBookIngestion.Enabled` в `appsettings.Development.json` (должно быть `true`)
2. Проверьте логи на наличие ошибок
3. Проверьте доступность API Bybit
4. Убедитесь, что есть интернет-соединение

### Проблема: Собираются только тикеры из конфигурации

1. Проверьте `TokenSelection.Enabled` в `appsettings.Development.json` (должно быть `true`)
2. Проверьте логи на наличие ошибок при запросе топ-тикеров
3. Проверьте доступность API Bybit

## Следующие шаги

После успешной проверки:
1. ✅ Система собирает данные стакана каждые 3 секунды
2. ✅ Данные сохраняются в базу данных
3. ✅ Автоматический подбор тикеров работает
4. ✅ Метрики рассчитываются правильно

Можно переходить к:
- Настройке правил для сигналов (pump/dump detection)
- Настройке алертов (Telegram, UI)
- Бэктестингу на исторических данных
- Обучению ML моделей

## Дополнительная информация

- Подробная инструкция: `TESTING_GUIDE.md`
- SQL скрипты для проверки: `check_data.sql`
- PowerShell скрипт для проверки: `check_system.ps1`

