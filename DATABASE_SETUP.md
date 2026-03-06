# Инструкция по созданию базы данных PostgreSQL

## Проблема
База данных `bybit_analytics_dev` отсутствует, есть только стандартная база `postgres`.

## Решение: Создание базы данных

Есть несколько способов создать базу данных. Выберите наиболее удобный для вас.

---

## Способ 1: Через командную строку (psql) - Рекомендуется

### Шаг 1: Откройте командную строку (PowerShell или Command Prompt)

### Шаг 2: Подключитесь к PostgreSQL

```bash
psql -U postgres
```

Если потребуется пароль, введите пароль пользователя `postgres`.

### Шаг 3: Создайте базу данных

```sql
CREATE DATABASE bybit_analytics_dev
    WITH 
    OWNER = postgres
    ENCODING = 'UTF8'
    LC_COLLATE = 'en_US.UTF-8'
    LC_CTYPE = 'en_US.UTF-8'
    TABLESPACE = pg_default
    CONNECTION LIMIT = -1;
```

### Шаг 4: Проверьте создание базы данных

```sql
\l
```

Вы должны увидеть базу данных `bybit_analytics_dev` в списке.

### Шаг 5: Выход из psql

```sql
\q
```

---

## Способ 2: Через SQL файл

### Шаг 1: Откройте командную строку в папке проекта

```bash
cd C:\Users\Lenovo\source\analizGrafica
```

### Шаг 2: Выполните SQL скрипт

```bash
psql -U postgres -f create_database.sql
```

Если потребуется пароль, введите пароль пользователя `postgres`.

### Шаг 3: Проверьте создание базы данных

```bash
psql -U postgres -c "\l" | findstr bybit_analytics_dev
```

Вы должны увидеть базу данных `bybit_analytics_dev` в списке.

---

## Способ 3: Через DB Viewer (DBeaver, pgAdmin, DataGrip)

### Шаг 1: Откройте DB Viewer (например, DBeaver)

### Шаг 2: Подключитесь к PostgreSQL

- Host: `localhost`
- Port: `5432`
- Database: `postgres` (подключаемся к стандартной базе)
- Username: `postgres`
- Password: `postgres` (или ваш пароль)

### Шаг 3: Создайте базу данных

#### В DBeaver:
1. Правой кнопкой мыши на "Databases" → "Create" → "Database"
2. Имя базы данных: `bybit_analytics_dev`
3. Owner: `postgres`
4. Encoding: `UTF8`
5. Нажмите "OK"

#### В pgAdmin:
1. Правой кнопкой мыши на "Databases" → "Create" → "Database"
2. Имя базы данных: `bybit_analytics_dev`
3. Owner: `postgres`
4. Encoding: `UTF8`
5. Нажмите "Save"

### Шаг 4: Проверьте создание базы данных

Вы должны увидеть базу данных `bybit_analytics_dev` в списке баз данных.

---

## Способ 4: Через командную строку одной командой

### Шаг 1: Откройте командную строку (PowerShell или Command Prompt)

### Шаг 2: Выполните команду

```bash
psql -U postgres -c "CREATE DATABASE bybit_analytics_dev WITH OWNER = postgres ENCODING = 'UTF8' LC_COLLATE = 'en_US.UTF-8' LC_CTYPE = 'en_US.UTF-8' TABLESPACE = pg_default CONNECTION LIMIT = -1;"
```

Если потребуется пароль, введите пароль пользователя `postgres`.

### Шаг 3: Проверьте создание базы данных

```bash
psql -U postgres -c "\l" | findstr bybit_analytics_dev
```

---

## После создания базы данных

### Шаг 1: Проверьте конфигурацию

Убедитесь, что в `src/BybitAnalytics.Api/appsettings.Development.json` указана правильная строка подключения:

```json
{
  "ConnectionStrings": {
    "Analytics": "Host=localhost;Port=5432;Database=bybit_analytics_dev;Username=postgres;Password=postgres"
  }
}
```

**Важно:** Замените `postgres` на ваш пароль, если он отличается.

### Шаг 2: Примените миграции

После создания базы данных нужно применить миграции EF Core для создания таблиц:

```bash
cd src/BybitAnalytics.Api
dotnet ef database update --project ../BybitAnalytics.Infrastructure/BybitAnalytics.Infrastructure.csproj
```

Или просто запустите приложение - миграции применятся автоматически при запуске (см. `Program.cs`):

```bash
dotnet run --project src/BybitAnalytics.Api
```

### Шаг 3: Проверьте создание таблиц

Подключитесь к базе данных `bybit_analytics_dev` и проверьте таблицы:

```sql
\c bybit_analytics_dev
\dt
```

Вы должны увидеть следующие таблицы:
- `Candles`
- `OrderBookSnapshots`
- `VolumeAnomalies`
- `PumpEvents`
- `OrderBookDepthSnapshots`
- `__EFMigrationsHistory`

---

## Проверка подключения

### Шаг 1: Проверьте подключение к базе данных

```bash
psql -U postgres -d bybit_analytics_dev
```

Если подключение успешно, вы увидите приглашение:
```
bybit_analytics_dev=#
```

### Шаг 2: Проверьте таблицы

```sql
\dt
```

### Шаг 3: Выход из psql

```sql
\q
```

---

## Возможные проблемы и решения

### Проблема 1: Ошибка "база данных уже существует"

**Решение:**
Если база данных уже существует, вы можете:
1. Удалить её и создать заново:
   ```sql
   DROP DATABASE bybit_analytics_dev;
   CREATE DATABASE bybit_analytics_dev;
   ```
2. Или просто использовать существующую базу данных.

### Проблема 2: Ошибка "permission denied"

**Решение:**
Убедитесь, что пользователь `postgres` имеет права на создание баз данных:
```sql
ALTER USER postgres CREATEDB;
```

### Проблема 3: Ошибка "password authentication failed"

**Решение:**
Проверьте пароль пользователя `postgres`. Если вы забыли пароль, вы можете:
1. Сбросить пароль в `pg_hba.conf`
2. Или создать нового пользователя с правами на создание баз данных

### Проблема 4: Ошибка "could not connect to server"

**Решение:**
1. Убедитесь, что PostgreSQL запущен
2. Проверьте, что порт 5432 открыт
3. Проверьте, что служба PostgreSQL запущена в Windows Services

### Проблема 5: Ошибка "encoding mismatch"

**Решение:**
Если у вас возникают проблемы с кодировкой, используйте:
```sql
CREATE DATABASE bybit_analytics_dev
    WITH 
    OWNER = postgres
    ENCODING = 'UTF8'
    TEMPLATE = template0;
```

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

---

## Дополнительная информация

### Изменение пароля в конфигурации

Если ваш пароль PostgreSQL отличается от `postgres`, обновите строку подключения в `appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "Analytics": "Host=localhost;Port=5432;Database=bybit_analytics_dev;Username=postgres;Password=ВАШ_ПАРОЛЬ"
  }
}
```

### Использование другой базы данных

Если вы хотите использовать другое имя базы данных, например `bybit_analytics`, обновите:
1. SQL скрипт создания базы данных
2. Строку подключения в `appsettings.Development.json`
3. Строку подключения в `appsettings.json`

---

## Следующие шаги

После создания базы данных:
1. ✅ Примените миграции (автоматически при запуске приложения)
2. ✅ Проверьте создание таблиц
3. ✅ Запустите приложение
4. ✅ Проверьте работу системы сбора данных

Подробнее см. `QUICK_START.md` и `TESTING_GUIDE.md`.

