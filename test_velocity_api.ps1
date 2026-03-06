# PowerShell скрипт для быстрого тестирования Velocity метрик через API
# Использование: .\test_velocity_api.ps1 -Symbol BTCUSDT

param(
    [string]$Symbol = "BTCUSDT",
    [string]$Interval = "60",
    [int]$LookbackHours = 24,
    [string]$BaseUrl = "https://localhost:7122"
)

Write-Host "=== Тестирование Velocity метрик ===" -ForegroundColor Green
Write-Host ""

Write-Host "Параметры запроса:" -ForegroundColor Yellow
Write-Host "  Symbol: $Symbol" -ForegroundColor Cyan
Write-Host "  Interval: $Interval" -ForegroundColor Cyan
Write-Host "  LookbackHours: $LookbackHours" -ForegroundColor Cyan
Write-Host "  BaseUrl: $BaseUrl" -ForegroundColor Cyan
Write-Host ""

# Отключение проверки SSL для локального тестирования
if (-not ([System.Management.Automation.PSTypeName]'TrustAllCertsPolicy').Type) {
    $TrustAllCertsPolicy = @"
    using System.Net;
    using System.Security.Cryptography.X509Certificates;
    public class TrustAllCertsPolicy : ICertificatePolicy {
        public bool CheckValidationResult(
            ServicePoint srvPoint, X509Certificate certificate,
            WebRequest request, int certificateProblem) {
            return true;
        }
    }
"@
    Add-Type -TypeDefinition $TrustAllCertsPolicy
}
[System.Net.ServicePointManager]::CertificatePolicy = New-Object TrustAllCertsPolicy

try {
    Write-Host "Отправка запроса к API..." -ForegroundColor Yellow
    
    $url = "$BaseUrl/api/dashboard?symbol=$Symbol&interval=$Interval&lookbackHours=$LookbackHours"
    
    $response = Invoke-RestMethod -Uri $url -Method Get -ContentType "application/json" -ErrorAction Stop
    
    Write-Host "✓ Запрос выполнен успешно" -ForegroundColor Green
    Write-Host ""
    
    # Проверка структуры ответа
    Write-Host "=== Проверка структуры ответа ===" -ForegroundColor Green
    Write-Host ""
    
    Write-Host "Символ: $($response.symbol)" -ForegroundColor Cyan
    Write-Host "Интервал: $($response.interval)" -ForegroundColor Cyan
    Write-Host ""
    
    # Проверка свечей
    if ($response.candles) {
        Write-Host "✓ Свечи: $($response.candles.Count) записей" -ForegroundColor Green
    } else {
        Write-Host "✗ Свечи: отсутствуют" -ForegroundColor Red
    }
    
    # Проверка аномалий
    if ($response.volumeAnomalies) {
        Write-Host "✓ Аномалии объёма: $($response.volumeAnomalies.Count) записей" -ForegroundColor Green
    } else {
        Write-Host "⚠ Аномалии объёма: отсутствуют" -ForegroundColor Yellow
    }
    
    # Проверка velocity метрик
    if ($response.velocityMetrics) {
        Write-Host "✓ Velocity метрики: $($response.velocityMetrics.Count) записей" -ForegroundColor Green
        
        if ($response.velocityMetrics.Count -gt 0) {
            Write-Host "  Пример первой записи:" -ForegroundColor Cyan
            $first = $response.velocityMetrics[0]
            Write-Host "    OpenTime: $($first.openTime)" -ForegroundColor Gray
            Write-Host "    PriceVelocity: $($first.priceVelocity)" -ForegroundColor Gray
            Write-Host "    PriceAcceleration: $($first.priceAcceleration)" -ForegroundColor Gray
            Write-Host "    VolumeVelocity: $($first.volumeVelocity)" -ForegroundColor Gray
            Write-Host "    VolumeAcceleration: $($first.volumeAcceleration)" -ForegroundColor Gray
        }
    } else {
        Write-Host "✗ Velocity метрики: отсутствуют" -ForegroundColor Red
        Write-Host "  Возможные причины:" -ForegroundColor Yellow
        Write-Host "    - Недостаточно свечей (< 3)" -ForegroundColor Yellow
        Write-Host "    - Данные не собраны" -ForegroundColor Yellow
    }
    
    # Проверка событий истощения ликвидности
    if ($response.liquidityDrainEvents) {
        Write-Host "✓ События истощения ликвидности: $($response.liquidityDrainEvents.Count) записей" -ForegroundColor Green
        
        if ($response.liquidityDrainEvents.Count -gt 0) {
            Write-Host "  Пример первого события:" -ForegroundColor Cyan
            $first = $response.liquidityDrainEvents[0]
            Write-Host "    StartTime: $($first.startTime)" -ForegroundColor Gray
            Write-Host "    EndTime: $($first.endTime)" -ForegroundColor Gray
            Write-Host "    BidDrainSpeed: $($first.bidDrainSpeedPercentPerMinute) %/min" -ForegroundColor Gray
            Write-Host "    AskDrainSpeed: $($first.askDrainSpeedPercentPerMinute) %/min" -ForegroundColor Gray
            Write-Host "    IsSignificant: $($first.isSignificant)" -ForegroundColor Gray
            Write-Host "    TriggerReason: $($first.triggerReason)" -ForegroundColor Gray
        }
    } else {
        Write-Host "⚠ События истощения ликвидности: отсутствуют" -ForegroundColor Yellow
        Write-Host "  Это нормально, если нет значимых событий" -ForegroundColor Gray
    }
    
    # Проверка статистики
    if ($response.statistics) {
        Write-Host ""
        Write-Host "=== Статистика ===" -ForegroundColor Green
        Write-Host "  AverageVolume: $($response.statistics.averageVolume)" -ForegroundColor Cyan
        Write-Host "  AverageSpread: $($response.statistics.averageSpread)" -ForegroundColor Cyan
        Write-Host "  AverageReturn: $($response.statistics.averageReturn)" -ForegroundColor Cyan
        
        if ($response.statistics.averagePriceVelocity -ne $null) {
            Write-Host ""
            Write-Host "  Velocity метрики:" -ForegroundColor Yellow
            Write-Host "    AveragePriceVelocity: $($response.statistics.averagePriceVelocity)" -ForegroundColor Cyan
            Write-Host "    AveragePriceAcceleration: $($response.statistics.averagePriceAcceleration)" -ForegroundColor Cyan
            Write-Host "    AverageVolumeVelocity: $($response.statistics.averageVolumeVelocity)" -ForegroundColor Cyan
            Write-Host "    AverageVolumeAcceleration: $($response.statistics.averageVolumeAcceleration)" -ForegroundColor Cyan
        } else {
            Write-Host "  ⚠ Velocity метрики в статистике отсутствуют" -ForegroundColor Yellow
        }
    } else {
        Write-Host "✗ Статистика: отсутствует" -ForegroundColor Red
    }
    
    Write-Host ""
    Write-Host "=== Проверка завершена ===" -ForegroundColor Green
    
    # Сохранение ответа в файл для детального анализа
    $outputFile = "dashboard_response_$(Get-Date -Format 'yyyyMMdd_HHmmss').json"
    $response | ConvertTo-Json -Depth 10 | Out-File -FilePath $outputFile -Encoding UTF8
    Write-Host "Полный ответ сохранён в: $outputFile" -ForegroundColor Cyan
    
} catch {
    Write-Host "✗ Ошибка при запросе к API" -ForegroundColor Red
    Write-Host "  Детали: $($_.Exception.Message)" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Проверьте:" -ForegroundColor Yellow
    Write-Host "  1. Приложение запущено ($BaseUrl)" -ForegroundColor Cyan
    Write-Host "  2. Данные собраны для символа $Symbol" -ForegroundColor Cyan
    Write-Host "  3. SSL сертификат (для localhost)" -ForegroundColor Cyan
    exit 1
}

