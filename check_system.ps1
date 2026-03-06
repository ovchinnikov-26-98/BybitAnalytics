# Скрипт для проверки работы системы сбора данных стакана
# Использование: .\check_system.ps1

Write-Host "=== Проверка работы системы сбора данных стакана ===" -ForegroundColor Green
Write-Host ""

# 1. Проверка наличия логов
$logsPath = "src\BybitAnalytics.Api\Logs"
if (Test-Path $logsPath) {
    $logFiles = Get-ChildItem -Path $logsPath -Filter "api-*.log" | Sort-Object LastWriteTime -Descending
    if ($logFiles.Count -gt 0) {
        Write-Host "✓ Логи найдены:" -ForegroundColor Green
        $latestLog = $logFiles[0]
        Write-Host "  Последний лог: $($latestLog.Name)" -ForegroundColor Cyan
        Write-Host "  Размер: $([math]::Round($latestLog.Length / 1KB, 2)) KB" -ForegroundColor Cyan
        Write-Host "  Последнее изменение: $($latestLog.LastWriteTime)" -ForegroundColor Cyan
        Write-Host ""
        
        # Проверка последних записей в логе
        Write-Host "Последние 10 записей из лога:" -ForegroundColor Yellow
        Get-Content $latestLog.FullName -Tail 10 | ForEach-Object {
            if ($_ -match "Сохранено.*снимков стакана") {
                Write-Host "  $_" -ForegroundColor Green
            }
            elseif ($_ -match "Collecting order book snapshots") {
                Write-Host "  $_" -ForegroundColor Cyan
            }
            elseif ($_ -match "ERROR|ERR") {
                Write-Host "  $_" -ForegroundColor Red
            }
            else {
                Write-Host "  $_" -ForegroundColor Gray
            }
        }
        Write-Host ""
    }
    else {
        Write-Host "✗ Логи не найдены" -ForegroundColor Red
        Write-Host ""
    }
}
else {
    Write-Host "✗ Папка с логами не найдена: $logsPath" -ForegroundColor Red
    Write-Host ""
}

# 2. Проверка конфигурации
$configPath = "src\BybitAnalytics.Api\appsettings.Development.json"
if (Test-Path $configPath) {
    Write-Host "✓ Конфигурация найдена:" -ForegroundColor Green
    $config = Get-Content $configPath | ConvertFrom-Json
    Write-Host "  OrderBookIngestion.Enabled: $($config.OrderBookIngestion.Enabled)" -ForegroundColor Cyan
    Write-Host "  OrderBookIngestion.IntervalSeconds: $($config.OrderBookIngestion.IntervalSeconds)" -ForegroundColor Cyan
    Write-Host "  OrderBookIngestion.Symbols: $($config.OrderBookIngestion.Symbols -join ', ')" -ForegroundColor Cyan
    Write-Host "  TokenSelection.Enabled: $($config.TokenSelection.Enabled)" -ForegroundColor Cyan
    Write-Host "  TokenSelection.TopCount: $($config.TokenSelection.TopCount)" -ForegroundColor Cyan
    Write-Host ""
}
else {
    Write-Host "✗ Конфигурация не найдена: $configPath" -ForegroundColor Red
    Write-Host ""
}

# 3. Проверка базы данных (требует подключения к PostgreSQL)
Write-Host "=== Проверка базы данных ===" -ForegroundColor Green
Write-Host "Для проверки базы данных выполните SQL скрипт check_data.sql" -ForegroundColor Yellow
Write-Host "Или подключитесь к PostgreSQL и выполните запросы из TESTING_GUIDE.md" -ForegroundColor Yellow
Write-Host ""

# 4. Проверка запущенного процесса
Write-Host "=== Проверка запущенного процесса ===" -ForegroundColor Green
$process = Get-Process -Name "dotnet" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*BybitAnalytics*" -or $_.CommandLine -like "*BybitAnalytics.Api*" }
if ($process) {
    Write-Host "✓ Процесс dotnet найден:" -ForegroundColor Green
    Write-Host "  PID: $($process.Id)" -ForegroundColor Cyan
    Write-Host "  CPU: $([math]::Round($process.CPU, 2)) секунд" -ForegroundColor Cyan
    Write-Host "  Память: $([math]::Round($process.WorkingSet64 / 1MB, 2)) MB" -ForegroundColor Cyan
    Write-Host ""
}
else {
    Write-Host "✗ Процесс dotnet не найден (приложение не запущено)" -ForegroundColor Red
    Write-Host "  Запустите приложение: dotnet run --project src/BybitAnalytics.Api" -ForegroundColor Yellow
    Write-Host ""
}

# 5. Рекомендации
Write-Host "=== Рекомендации ===" -ForegroundColor Green
Write-Host "1. Убедитесь, что PostgreSQL запущен и доступен" -ForegroundColor Yellow
Write-Host "2. Проверьте строку подключения в appsettings.Development.json" -ForegroundColor Yellow
Write-Host "3. Запустите приложение и подождите несколько минут" -ForegroundColor Yellow
Write-Host "4. Проверьте логи на наличие ошибок" -ForegroundColor Yellow
Write-Host "5. Выполните SQL запросы из check_data.sql для проверки данных" -ForegroundColor Yellow
Write-Host ""

Write-Host "=== Проверка завершена ===" -ForegroundColor Green

