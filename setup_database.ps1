# PowerShell скрипт для создания базы данных PostgreSQL
# Использование: .\setup_database.ps1

param(
    [string]$DatabaseName = "bybit_analytics_dev",
    [string]$Username = "postgres",
    [string]$Password = "postgres",
    [string]$Host = "localhost",
    [int]$Port = 5432
)

Write-Host "=== Создание базы данных PostgreSQL ===" -ForegroundColor Green
Write-Host ""

# Проверка наличия psql
$psqlPath = Get-Command psql -ErrorAction SilentlyContinue
if (-not $psqlPath) {
    Write-Host "✗ PostgreSQL client (psql) не найден в PATH" -ForegroundColor Red
    Write-Host "  Убедитесь, что PostgreSQL установлен и добавлен в PATH" -ForegroundColor Yellow
    Write-Host "  Или укажите полный путь к psql.exe" -ForegroundColor Yellow
    exit 1
}

Write-Host "✓ PostgreSQL client найден: $($psqlPath.Path)" -ForegroundColor Green
Write-Host ""

# Настройка переменной окружения для пароля
$env:PGPASSWORD = $Password

# Проверка существования базы данных
Write-Host "Проверка существования базы данных '$DatabaseName'..." -ForegroundColor Yellow

$checkDbQuery = "SELECT 1 FROM pg_database WHERE datname = '$DatabaseName';"
$dbExists = psql -U $Username -h $Host -p $Port -d postgres -t -c $checkDbQuery 2>&1

if ($LASTEXITCODE -ne 0) {
    Write-Host "✗ Ошибка при проверке существования базы данных" -ForegroundColor Red
    Write-Host "  Проверьте подключение к PostgreSQL:" -ForegroundColor Yellow
    Write-Host "    - Host: $Host" -ForegroundColor Yellow
    Write-Host "    - Port: $Port" -ForegroundColor Yellow
    Write-Host "    - Username: $Username" -ForegroundColor Yellow
    Write-Host "    - Password: $Password" -ForegroundColor Yellow
    exit 1
}

$dbExists = $dbExists.Trim()
if ($dbExists -eq "1") {
    Write-Host "✓ База данных '$DatabaseName' уже существует" -ForegroundColor Green
    Write-Host ""
    Write-Host "Выберите действие:" -ForegroundColor Yellow
    Write-Host "  1. Пропустить создание (использовать существующую базу)" -ForegroundColor Cyan
    Write-Host "  2. Удалить и создать заново" -ForegroundColor Cyan
    Write-Host "  3. Выход" -ForegroundColor Cyan
    Write-Host ""
    $choice = Read-Host "Введите номер действия (1-3)"
    
    if ($choice -eq "2") {
        Write-Host "Удаление базы данных '$DatabaseName'..." -ForegroundColor Yellow
        $dropDbQuery = "DROP DATABASE IF EXISTS `"$DatabaseName`";"
        psql -U $Username -h $Host -p $Port -d postgres -c $dropDbQuery 2>&1 | Out-Null
        
        if ($LASTEXITCODE -ne 0) {
            Write-Host "✗ Ошибка при удалении базы данных" -ForegroundColor Red
            exit 1
        }
        
        Write-Host "✓ База данных удалена" -ForegroundColor Green
    }
    elseif ($choice -eq "3") {
        Write-Host "Выход..." -ForegroundColor Yellow
        exit 0
    }
    else {
        Write-Host "✓ Использование существующей базы данных" -ForegroundColor Green
        $skipCreate = $true
    }
}
else {
    Write-Host "✓ База данных '$DatabaseName' не существует, будет создана" -ForegroundColor Green
    $skipCreate = $false
}

Write-Host ""

# Создание базы данных (если нужно)
if (-not $skipCreate) {
    Write-Host "Создание базы данных '$DatabaseName'..." -ForegroundColor Yellow
    
    $createDbQuery = @"
CREATE DATABASE `"$DatabaseName`"
    WITH 
    OWNER = $Username
    ENCODING = 'UTF8'
    TABLESPACE = pg_default
    CONNECTION LIMIT = -1;
"@
    
    $result = psql -U $Username -h $Host -p $Port -d postgres -c $createDbQuery 2>&1
    
    if ($LASTEXITCODE -ne 0) {
        Write-Host "✗ Ошибка при создании базы данных" -ForegroundColor Red
        Write-Host "  Детали ошибки:" -ForegroundColor Yellow
        Write-Host $result -ForegroundColor Red
        exit 1
    }
    
    Write-Host "✓ База данных '$DatabaseName' создана успешно" -ForegroundColor Green
}

Write-Host ""

# Добавление комментария к базе данных
Write-Host "Добавление комментария к базе данных..." -ForegroundColor Yellow

$commentQuery = "COMMENT ON DATABASE `"$DatabaseName`" IS 'База данных для аналитики Bybit: свечи, стаканы, аномалии объемов, события пампов/дампов';"

$result = psql -U $Username -h $Host -p $Port -d $DatabaseName -c $commentQuery 2>&1

if ($LASTEXITCODE -ne 0) {
    Write-Host "⚠ Не удалось добавить комментарий (не критично)" -ForegroundColor Yellow
}
else {
    Write-Host "✓ Комментарий добавлен" -ForegroundColor Green
}

Write-Host ""

# Проверка подключения к базе данных
Write-Host "Проверка подключения к базе данных..." -ForegroundColor Yellow

$testQuery = "SELECT version();"
$result = psql -U $Username -h $Host -p $Port -d $DatabaseName -c $testQuery 2>&1

if ($LASTEXITCODE -ne 0) {
    Write-Host "✗ Ошибка при подключении к базе данных" -ForegroundColor Red
    Write-Host "  Детали ошибки:" -ForegroundColor Yellow
    Write-Host $result -ForegroundColor Red
    exit 1
}

Write-Host "✓ Подключение к базе данных успешно" -ForegroundColor Green
Write-Host ""

# Проверка строки подключения в конфигурации
Write-Host "=== Проверка конфигурации приложения ===" -ForegroundColor Green
Write-Host ""

$configPath = "src\BybitAnalytics.Api\appsettings.Development.json"
if (Test-Path $configPath) {
    Write-Host "✓ Файл конфигурации найден: $configPath" -ForegroundColor Green
    
    $config = Get-Content $configPath | ConvertFrom-Json
    $connectionString = $config.ConnectionStrings.Analytics
    
    if ($connectionString -match "Database=$DatabaseName") {
        Write-Host "✓ Строка подключения настроена правильно" -ForegroundColor Green
        Write-Host "  ConnectionString: $connectionString" -ForegroundColor Cyan
    }
    else {
        Write-Host "⚠ Строка подключения не соответствует имени базы данных" -ForegroundColor Yellow
        Write-Host "  Текущая строка: $connectionString" -ForegroundColor Cyan
        Write-Host "  Ожидаемая база данных: $DatabaseName" -ForegroundColor Cyan
        Write-Host ""
        Write-Host "Обновить строку подключения? (Y/N)" -ForegroundColor Yellow
        $update = Read-Host
        
        if ($update -eq "Y" -or $update -eq "y") {
            $newConnectionString = "Host=$Host;Port=$Port;Database=$DatabaseName;Username=$Username;Password=$Password"
            $config.ConnectionStrings.Analytics = $newConnectionString
            $config | ConvertTo-Json -Depth 10 | Set-Content $configPath
            Write-Host "✓ Строка подключения обновлена" -ForegroundColor Green
        }
    }
}
else {
    Write-Host "⚠ Файл конфигурации не найден: $configPath" -ForegroundColor Yellow
    Write-Host "  Создайте файл конфигурации вручную" -ForegroundColor Yellow
}

Write-Host ""

# Итоговая информация
Write-Host "=== База данных готова к использованию ===" -ForegroundColor Green
Write-Host ""
Write-Host "Следующие шаги:" -ForegroundColor Yellow
Write-Host "  1. Применить миграции EF Core (автоматически при запуске приложения)" -ForegroundColor Cyan
Write-Host "  2. Запустить приложение: dotnet run --project src/BybitAnalytics.Api" -ForegroundColor Cyan
Write-Host "  3. Проверить создание таблиц в базе данных" -ForegroundColor Cyan
Write-Host ""
Write-Host "Для применения миграций вручную выполните:" -ForegroundColor Yellow
Write-Host "  dotnet ef database update --project src/BybitAnalytics.Infrastructure/BybitAnalytics.Infrastructure.csproj --startup-project src/BybitAnalytics.Api/BybitAnalytics.Api.csproj" -ForegroundColor Cyan
Write-Host ""

# Очистка переменной окружения
Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue

Write-Host "=== Готово ===" -ForegroundColor Green

