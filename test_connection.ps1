# PowerShell скрипт для проверки подключения к базе данных PostgreSQL
# Использование: .\test_connection.ps1

param(
    [string]$DatabaseName = "bybit_analytics_dev",
    [string]$Username = "postgres",
    [string]$Password = "postgres",
    [string]$Host = "localhost",
    [int]$Port = 5432
)

Write-Host "=== Проверка подключения к базе данных PostgreSQL ===" -ForegroundColor Green
Write-Host ""

# Проверка наличия psql
$psqlPath = Get-Command psql -ErrorAction SilentlyContinue
if (-not $psqlPath) {
    Write-Host "✗ PostgreSQL client (psql) не найден в PATH" -ForegroundColor Red
    Write-Host "  Убедитесь, что PostgreSQL установлен и добавлен в PATH" -ForegroundColor Yellow
    exit 1
}

Write-Host "✓ PostgreSQL client найден: $($psqlPath.Path)" -ForegroundColor Green
Write-Host ""

# Настройка переменной окружения для пароля
$env:PGPASSWORD = $Password

# Проверка подключения к PostgreSQL
Write-Host "Проверка подключения к PostgreSQL..." -ForegroundColor Yellow
Write-Host "  Host: $Host" -ForegroundColor Cyan
Write-Host "  Port: $Port" -ForegroundColor Cyan
Write-Host "  Username: $Username" -ForegroundColor Cyan
Write-Host "  Database: postgres" -ForegroundColor Cyan
Write-Host ""

$testQuery = "SELECT version();"
$result = psql -U $Username -h $Host -p $Port -d postgres -c $testQuery 2>&1

if ($LASTEXITCODE -ne 0) {
    Write-Host "✗ Ошибка при подключении к PostgreSQL" -ForegroundColor Red
    Write-Host "  Детали ошибки:" -ForegroundColor Yellow
    Write-Host $result -ForegroundColor Red
    Write-Host ""
    Write-Host "Проверьте:" -ForegroundColor Yellow
    Write-Host "  1. PostgreSQL запущен" -ForegroundColor Cyan
    Write-Host "  2. Порт 5432 открыт" -ForegroundColor Cyan
    Write-Host "  3. Пароль пользователя '$Username' правильный" -ForegroundColor Cyan
    Write-Host "  4. Служба PostgreSQL запущена в Windows Services" -ForegroundColor Cyan
    exit 1
}

Write-Host "✓ Подключение к PostgreSQL успешно" -ForegroundColor Green
Write-Host ""

# Проверка существования базы данных
Write-Host "Проверка существования базы данных '$DatabaseName'..." -ForegroundColor Yellow

$checkDbQuery = "SELECT 1 FROM pg_database WHERE datname = '$DatabaseName';"
$dbExists = psql -U $Username -h $Host -p $Port -d postgres -t -c $checkDbQuery 2>&1

if ($LASTEXITCODE -ne 0) {
    Write-Host "✗ Ошибка при проверке существования базы данных" -ForegroundColor Red
    exit 1
}

$dbExists = $dbExists.Trim()
if ($dbExists -eq "1") {
    Write-Host "✓ База данных '$DatabaseName' существует" -ForegroundColor Green
    Write-Host ""
    
    # Проверка подключения к базе данных
    Write-Host "Проверка подключения к базе данных '$DatabaseName'..." -ForegroundColor Yellow
    
    $testQuery = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = 'public';"
    $result = psql -U $Username -h $Host -p $Port -d $DatabaseName -t -c $testQuery 2>&1
    
    if ($LASTEXITCODE -ne 0) {
        Write-Host "✗ Ошибка при подключении к базе данных" -ForegroundColor Red
        Write-Host "  Детали ошибки:" -ForegroundColor Yellow
        Write-Host $result -ForegroundColor Red
        exit 1
    }
    
    Write-Host "✓ Подключение к базе данных успешно" -ForegroundColor Green
    Write-Host ""
    
    # Проверка таблиц
    Write-Host "Проверка таблиц в базе данных..." -ForegroundColor Yellow
    
    $tablesQuery = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name;"
    $tables = psql -U $Username -h $Host -p $Port -d $DatabaseName -t -c $tablesQuery 2>&1
    
    if ($LASTEXITCODE -ne 0) {
        Write-Host "✗ Ошибка при получении списка таблиц" -ForegroundColor Red
        exit 1
    }
    
    $tablesList = $tables -split "`n" | Where-Object { $_.Trim() -ne "" } | ForEach-Object { $_.Trim() }
    
    if ($tablesList.Count -eq 0) {
        Write-Host "⚠ Таблицы не найдены в базе данных" -ForegroundColor Yellow
        Write-Host "  Примените миграции EF Core:" -ForegroundColor Cyan
        Write-Host "    dotnet ef database update --project src/BybitAnalytics.Infrastructure/BybitAnalytics.Infrastructure.csproj --startup-project src/BybitAnalytics.Api/BybitAnalytics.Api.csproj" -ForegroundColor Cyan
    }
    else {
        Write-Host "✓ Найдено таблиц: $($tablesList.Count)" -ForegroundColor Green
        Write-Host "  Таблицы:" -ForegroundColor Cyan
        foreach ($table in $tablesList) {
            Write-Host "    - $table" -ForegroundColor Cyan
        }
    }
}
else {
    Write-Host "✗ База данных '$DatabaseName' не существует" -ForegroundColor Red
    Write-Host ""
    Write-Host "Создайте базу данных одним из способов:" -ForegroundColor Yellow
    Write-Host "  1. Запустите скрипт: .\setup_database.ps1" -ForegroundColor Cyan
    Write-Host "  2. Или выполните SQL команду:" -ForegroundColor Cyan
    Write-Host "     CREATE DATABASE $DatabaseName;" -ForegroundColor Cyan
    Write-Host "  3. Или используйте SQL файл: psql -U $Username -f create_database.sql" -ForegroundColor Cyan
}

Write-Host ""

# Проверка строки подключения в конфигурации
Write-Host "=== Проверка конфигурации приложения ===" -ForegroundColor Green
Write-Host ""

$configPath = "src\BybitAnalytics.Api\appsettings.Development.json"
if (Test-Path $configPath) {
    Write-Host "✓ Файл конфигурации найден: $configPath" -ForegroundColor Green
    
    $config = Get-Content $configPath | ConvertFrom-Json
    $connectionString = $config.ConnectionStrings.Analytics
    
    Write-Host "  ConnectionString: $connectionString" -ForegroundColor Cyan
    Write-Host ""
    
    if ($connectionString -match "Database=$DatabaseName") {
        Write-Host "✓ Строка подключения настроена правильно" -ForegroundColor Green
    }
    else {
        Write-Host "⚠ Строка подключения не соответствует имени базы данных" -ForegroundColor Yellow
        Write-Host "  Ожидаемая база данных: $DatabaseName" -ForegroundColor Cyan
    }
}
else {
    Write-Host "⚠ Файл конфигурации не найден: $configPath" -ForegroundColor Yellow
}

Write-Host ""

# Очистка переменной окружения
Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue

Write-Host "=== Проверка завершена ===" -ForegroundColor Green

