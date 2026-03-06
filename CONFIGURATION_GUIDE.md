# Руководство по конфигурации приложения

## Обзор файлов конфигурации

Приложение использует два файла конфигурации:
- `appsettings.json` - базовая конфигурация для production
- `appsettings.Development.json` - конфигурация для development (переопределяет базовую)

---

## Структура конфигурации

### 1. ConnectionStrings

#### Настройка подключения к базе данных PostgreSQL

```json
{
  "ConnectionStrings": {
    "Analytics": "Host=localhost;Port=5432;Database=bybit_analytics_dev;Username=postgres;Password=postgres"
  }
}
```

**Параметры:**
- `Host` - адрес сервера PostgreSQL (по умолчанию: `localhost`)
- `Port` - порт PostgreSQL (по умолчанию: `5432`)
- `Database` - имя базы данных
  - Development: `bybit_analytics_dev`
  - Production: `bybit_analytics`
- `Username` - имя пользователя PostgreSQL (по умолчанию: `postgres`)
- `Password` - пароль пользователя PostgreSQL

**Важно:** 
- В production используйте переменные окружения для хранения пароля
- Не коммитьте файлы конфигурации с реальными паролями в Git

---

### 2. Bybit

#### Настройки API Bybit

```json
{
  "Bybit": {
    "BaseUrl": "https://api.bybit.com",
    "Category": "linear",
    "DefaultInterval": "60",
    "MaxKlineLimit": 200,
    "OrderBookDepth": 50
  }
}
```

**Параметры:**
- `BaseUrl` - базовый URL API Bybit (по умолчанию: `https://api.bybit.com`)
- `Category` - категория инструментов:
  - `linear` - линейные фьючерсы (USDT)
  - `inverse` - обратные фьючерсы (USD)
  - `spot` - спотовая торговля
  - `option` - опционы
- `DefaultInterval` - интервал свечей по умолчанию (в минутах):
  - `1`, `3`, `5`, `15`, `30`, `60`, `120`, `240`, `360`, `720`, `D`, `W`, `M`
- `MaxKlineLimit` - максимальное количество свечей за один запрос (по умолчанию: `200`)
- `OrderBookDepth` - глубина стакана (количество уровней, по умолчанию: `50`)

---

### 3. OrderBookIngestion

#### Настройки фонового сервиса сбора данных стакана

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT" ]
  }
}
```

**Параметры:**
- `Enabled` - включить/выключить фоновый сбор данных стакана:
  - `true` - сервис работает и собирает данные
  - `false` - сервис отключен
- `IntervalSeconds` - интервал сбора данных в секундах (по умолчанию: `3`)
  - Рекомендуется: `3-5` секунд для активного мониторинга
  - Минимум: `1` секунда (может привести к rate limiting)
- `Symbols` - список тикеров для сбора данных вручную
  - Если `TokenSelection.Enabled = true`, этот список объединяется с автоматически выбранными тикерами
  - Пример: `[ "BTCUSDT", "ETHUSDT", "SOLUSDT" ]`

**Примечание:**
- Если `TokenSelection.Enabled = true`, список тикеров будет дополнен автоматически выбранными топ-тикерами
- Дубликаты автоматически удаляются

---

### 4. TokenSelection

#### Настройки автоматического подбора тикеров

```json
{
  "TokenSelection": {
    "Enabled": true,
    "Category": "linear",
    "TopCount": 10,
    "IgnoreSymbols": [ "USDCUSDT" ],
    "SymbolSuffixFilter": "USDT"
  }
}
```

**Параметры:**
- `Enabled` - включить/выключить автоматический подбор тикеров:
  - `true` - система автоматически выбирает топ-тикеры по объёму торговли
  - `false` - используются только тикеры из `OrderBookIngestion.Symbols`
- `Category` - категория инструментов для поиска (по умолчанию: `linear`)
- `TopCount` - количество топ-тикеров для выбора (по умолчанию: `10`)
  - Рекомендуется: `10-20` для активного мониторинга
  - Больше тикеров = больше нагрузка на API и базу данных
- `IgnoreSymbols` - список тикеров для исключения из автоматического подбора
  - Пример: `[ "USDCUSDT", "BUSDUSDT" ]` - исключить стейблкоины
- `SymbolSuffixFilter` - фильтр по суффиксу тикера (по умолчанию: `USDT`)
  - Только тикеры, заканчивающиеся на этот суффикс, будут выбраны
  - Пример: `USDT` - только USDT пары

**Примечание:**
- Автоматический подбор выполняется каждые `IntervalSeconds` секунд
- Тикеры сортируются по объёму торговли за 24 часа (`turnover24h`)
- Игнорируются тикеры из списка `IgnoreSymbols`

---

### 5. Logging

#### Настройки логирования

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Information"
    }
  }
}
```

**Уровни логирования:**
- `Trace` - детальная отладочная информация
- `Debug` - отладочная информация
- `Information` - общая информация (по умолчанию)
- `Warning` - предупреждения
- `Error` - ошибки
- `Critical` - критические ошибки

**Категории:**
- `Default` - уровень по умолчанию для всех логов
- `Microsoft.AspNetCore` - логи ASP.NET Core (рекомендуется: `Warning`)
- `Microsoft.EntityFrameworkCore` - логи EF Core (рекомендуется: `Warning`)
- `Microsoft.EntityFrameworkCore.Database.Command` - SQL запросы (рекомендуется: `Information` для отладки)

**Примечание:**
- Логи записываются в консоль и файлы в папке `Logs/`
- Файлы логов ротируются ежедневно
- Хранятся последние 14 дней логов

---

## Различия между Development и Production

### appsettings.Development.json

**Особенности:**
- `DetailedErrors: true` - детальные ошибки в ответах API
- `Database: bybit_analytics_dev` - база данных для разработки
- `OrderBookIngestion.Enabled: true` - включен сбор данных стакана
- `TokenSelection.Enabled: true` - включен автоматический подбор тикеров
- Более детальное логирование

### appsettings.json

**Особенности:**
- `Database: bybit_analytics` - база данных для production
- `OrderBookIngestion.Enabled: false` - сбор данных стакана отключен по умолчанию
- `TokenSelection.Enabled: false` - автоматический подбор тикеров отключен по умолчанию
- Меньше деталей в логах (безопасность)

---

## Примеры конфигурации

### Пример 1: Активный мониторинг топ-20 тикеров

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 3,
    "Symbols": [ "BTCUSDT", "ETHUSDT" ]
  },
  "TokenSelection": {
    "Enabled": true,
    "TopCount": 20,
    "IgnoreSymbols": [ "USDCUSDT", "BUSDUSDT" ],
    "SymbolSuffixFilter": "USDT"
  }
}
```

### Пример 2: Мониторинг только определённых тикеров

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 5,
    "Symbols": [ "BTCUSDT", "ETHUSDT", "SOLUSDT", "ADAUSDT", "DOTUSDT" ]
  },
  "TokenSelection": {
    "Enabled": false
  }
}
```

### Пример 3: Минимальная нагрузка (только основные тикеры)

```json
{
  "OrderBookIngestion": {
    "Enabled": true,
    "IntervalSeconds": 10,
    "Symbols": [ "BTCUSDT", "ETHUSDT" ]
  },
  "TokenSelection": {
    "Enabled": false
  }
}
```

---

## Переменные окружения

Для production рекомендуется использовать переменные окружения вместо хранения паролей в файлах конфигурации.

### Windows (PowerShell)

```powershell
$env:ConnectionStrings__Analytics = "Host=localhost;Port=5432;Database=bybit_analytics;Username=postgres;Password=your_password"
```

### Linux/Mac (Bash)

```bash
export ConnectionStrings__Analytics="Host=localhost;Port=5432;Database=bybit_analytics;Username=postgres;Password=your_password"
```

### Docker

```yaml
environment:
  - ConnectionStrings__Analytics=Host=postgres;Port=5432;Database=bybit_analytics;Username=postgres;Password=your_password
```

---

## Проверка конфигурации

### Проверка через приложение

После запуска приложения проверьте логи:
- Должны появиться сообщения о подключении к базе данных
- Должны появиться сообщения о запуске фонового сервиса (если `OrderBookIngestion.Enabled = true`)
- Должны появиться сообщения о сборе данных стакана

### Проверка через API

```bash
# Проверка здоровья приложения
curl https://localhost:7122/health

# Проверка Swagger UI
https://localhost:7122/swagger
```

---

## Частые проблемы

### Проблема 1: Ошибка подключения к базе данных

**Решение:**
1. Проверьте строку подключения в `ConnectionStrings.Analytics`
2. Убедитесь, что PostgreSQL запущен
3. Проверьте пароль пользователя

### Проблема 2: Фоновый сервис не собирает данные

**Решение:**
1. Проверьте `OrderBookIngestion.Enabled = true`
2. Проверьте, что есть тикеры в `OrderBookIngestion.Symbols` или `TokenSelection.Enabled = true`
3. Проверьте логи на наличие ошибок

### Проблема 3: Автоматический подбор тикеров не работает

**Решение:**
1. Проверьте `TokenSelection.Enabled = true`
2. Проверьте доступность API Bybit
3. Проверьте логи на наличие ошибок при запросе топ-тикеров

---

## Дополнительная информация

- Документация по конфигурации ASP.NET Core: https://docs.microsoft.com/en-us/aspnet/core/fundamentals/configuration/
- Документация Bybit API: https://bybit-exchange.github.io/docs/v5/intro
- Документация PostgreSQL: https://www.postgresql.org/docs/

