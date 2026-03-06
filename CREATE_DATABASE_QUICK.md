# Быстрое создание базы данных PostgreSQL

## Проблема
База данных `bybit_analytics_dev` отсутствует, есть только стандартная база `postgres`.

## Решение: 3 простых способа

---

## Способ 1: Автоматический (PowerShell скрипт) - Рекомендуется ⭐

### Шаг 1: Откройте PowerShell в папке проекта

```powershell
cd C:\Users\Lenovo\source\analizGrafica
```

### Шаг 2: Запустите скрипт

```powershell
.\setup_database.ps1
```

### Шаг 3: Следуйте инструкциям

Скрипт автоматически:
- ✅ Проверит существование базы данных
- ✅ Создаст базу данных (если её нет)
- ✅ Проверит подключение
- ✅ Обновит конфигурацию (если нужно)

**Готово!** База данных создана.

---

## Способ 2: Через командную строку (psql)

### Шаг 1: Откройте командную строку

### Шаг 2: Подключитесь к PostgreSQL

```bash
psql -U postgres
```

Введите пароль пользователя `postgres`.

### Шаг 3: Создайте базу данных

```sql
CREATE DATABASE bybit_analytics_dev;
```

### Шаг 4: Выход

```sql
\q
```

**Готово!** База данных создана.

---

## Способ 3: Через SQL файл

### Шаг 1: Откройте командную строку в папке проекта

```bash
cd C:\Users\Lenovo\source\analizGrafica
```

### Шаг 2: Выполните SQL скрипт

```bash
psql -U postgres -f create_database.sql
```

Введите пароль пользователя `postgres`.

**Готово!** База данных создана.

---

## После создания базы данных

### Шаг 1: Примените миграции

Миграции применятся автоматически при запуске приложения:

```bash
dotnet run --project src/BybitAnalytics.Api
```

Или вручную:

```bash
dotnet ef database update --project src/BybitAnalytics.Infrastructure/BybitAnalytics.Infrastructure.csproj --startup-project src/BybitAnalytics.Api/BybitAnalytics.Api.csproj
```

### Шаг 2: Проверьте создание таблиц

```bash
psql -U postgres -d bybit_analytics_dev -c "\dt"
```

Вы должны увидеть таблицы:
- `Candles`
- `OrderBookSnapshots`
- `VolumeAnomalies`
- `PumpEvents`
- `OrderBookDepthSnapshots`
- `__EFMigrationsHistory`

### Шаг 3: Запустите приложение

```bash
dotnet run --project src/BybitAnalytics.Api
```

---

## Проверка подключения

### Проверьте строку подключения

Убедитесь, что в `src/BybitAnalytics.Api/appsettings.Development.json` указана правильная строка подключения:

```json
{
  "ConnectionStrings": {
    "Analytics": "Host=localhost;Port=5432;Database=bybit_analytics_dev;Username=postgres;Password=postgres"
  }
}
```

**Важно:** Замените `postgres` на ваш пароль, если он отличается.

### Проверьте подключение к базе данных

```bash
psql -U postgres -d bybit_analytics_dev
```

Если подключение успешно, вы увидите приглашение:
```
bybit_analytics_dev=#
```

---

## Возможные проблемы

### Проблема 1: Ошибка "база данных уже существует"

**Решение:** Это нормально. База данных уже существует, можно использовать её.

### Проблема 2: Ошибка "password authentication failed"

**Решение:** Проверьте пароль пользователя `postgres`. Если нужно, обновите строку подключения в `appsettings.Development.json`.

### Проблема 3: Ошибка "could not connect to server"

**Решение:** 
1. Убедитесь, что PostgreSQL запущен
2. Проверьте, что порт 5432 открыт
3. Проверьте службу PostgreSQL в Windows Services

### Проблема 4: Ошибка "psql не найден"

**Решение:** 
1. Убедитесь, что PostgreSQL установлен
2. Добавьте PostgreSQL в PATH
3. Или укажите полный путь к `psql.exe`

---

## Дополнительная информация

- Подробная инструкция: `DATABASE_SETUP.md`
- SQL скрипт: `create_database.sql`
- PowerShell скрипт: `setup_database.ps1`

---

## Быстрая проверка

После создания базы данных выполните:

```bash
# Проверка существования базы данных
psql -U postgres -c "\l" | findstr bybit_analytics_dev

# Подключение к базе данных
psql -U postgres -d bybit_analytics_dev -c "\dt"
```

Если команды выполняются без ошибок, база данных создана успешно!

