# Скрипт для поиска токенов с ростом для тестирования Velocity метрик
# Использование: .\find_growing_tokens.ps1

param(
    [decimal]$MinGrowthPercent = 5.0,      # Минимальный рост в процентах
    [int]$Limit = 20,                      # Количество токенов для вывода
    [string]$Category = "linear"           # Категория (linear, spot, option)
)

Write-Host "Поиск токенов с ростом для тестирования Velocity метрик..." -ForegroundColor Cyan
Write-Host "Минимальный рост: $MinGrowthPercent%" -ForegroundColor Yellow
Write-Host ""

try {
    # Получаем список токенов с Bybit API
    $uri = "https://api.bybit.com/v5/market/tickers"
    $queryParams = @{
        category = $Category
        sortBy = "price24hPcnt"
        order = "desc"
        limit = "100"
    }
    
    $fullUri = $uri + "?" + (($queryParams.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join "&")
    
    Write-Host "Запрос к Bybit API: $fullUri" -ForegroundColor Gray
    $response = Invoke-RestMethod -Uri $fullUri -Method Get -ErrorAction Stop
    
    if (-not $response.result -or -not $response.result.list) {
        Write-Host "Ошибка: не удалось получить данные от Bybit API" -ForegroundColor Red
        exit 1
    }
    
    # Фильтруем токены по критериям
    $growingTokens = $response.result.list | Where-Object { 
        $priceChange = [decimal]0
        $turnover = [decimal]0
        
        if ([decimal]::TryParse($_.price24hPcnt, [ref]$priceChange) -and
            [decimal]::TryParse($_.turnover24h, [ref]$turnover)) {
            
            $priceChange -gt $MinGrowthPercent -and
            $_.symbol -like "*USDT" -and
            $_.symbol -ne "USDCUSDT" -and
            $turnover -gt 1000000  # Минимум 1M USD оборот за 24ч
        }
    } | ForEach-Object {
        $priceChange = [decimal]::TryParse($_.price24hPcnt, [ref]$null) ? [decimal]$_.price24hPcnt : 0
        $turnover = [decimal]::TryParse($_.turnover24h, [ref]$null) ? [decimal]$_.turnover24h : 0
        
        [PSCustomObject]@{
            Symbol = $_.symbol
            PriceChange24h = [math]::Round($priceChange, 2)
            Turnover24h = $turnover
            Price = $_.lastPrice
        }
    } | Sort-Object -Property PriceChange24h -Descending | Select-Object -First $Limit
    
    if ($growingTokens.Count -eq 0) {
        Write-Host "Токены с ростом более $MinGrowthPercent% не найдены." -ForegroundColor Yellow
        Write-Host "Попробуйте уменьшить минимальный рост или проверить подключение к API." -ForegroundColor Yellow
        exit 0
    }
    
    # Выводим результаты
    Write-Host "Найдено токенов с ростом: $($growingTokens.Count)" -ForegroundColor Green
    Write-Host ""
    Write-Host ("=" * 80) -ForegroundColor Cyan
    Write-Host ("{0,-15} {1,12} {2,20} {3,15}" -f "Тикер", "Рост 24ч (%)", "Оборот 24ч (USD)", "Цена") -ForegroundColor Cyan
    Write-Host ("=" * 80) -ForegroundColor Cyan
    
    foreach ($token in $growingTokens) {
        $turnoverFormatted = if ($token.Turnover24h -ge 1000000) {
            "{0:N0}M" -f ($token.Turnover24h / 1000000)
        } else {
            "{0:N0}K" -f ($token.Turnover24h / 1000)
        }
        
        $color = if ($token.PriceChange24h -gt 20) { "Red" } 
                 elseif ($token.PriceChange24h -gt 10) { "Yellow" }
                 else { "Green" }
        
        Write-Host ("{0,-15} {1,12:+0.00;-0.00} {2,20} {3,15}" -f `
            $token.Symbol, `
            $token.PriceChange24h, `
            $turnoverFormatted, `
            $token.Price) -ForegroundColor $color
    }
    
    Write-Host ("=" * 80) -ForegroundColor Cyan
    Write-Host ""
    
    # Рекомендации по тестированию
    Write-Host "Рекомендации по тестированию Velocity метрик:" -ForegroundColor Magenta
    Write-Host ""
    
    $topToken = $growingTokens[0]
    Write-Host "⭐ Топ токен для тестирования: $($topToken.Symbol)" -ForegroundColor Yellow
    Write-Host "   Рост: +$($topToken.PriceChange24h)%"
    Write-Host "   Оборот: $($topToken.Turnover24h / 1000000)N0 M USD"
    Write-Host ""
    
    Write-Host "Для тестирования выполните:" -ForegroundColor Cyan
    Write-Host "1. Соберите данные для токена $($topToken.Symbol):"
    Write-Host "   - Через форму 'Сбор данных' на https://localhost:7122"
    Write-Host "   - Или через API: POST /api/marketdata/ingest"
    Write-Host ""
    Write-Host "2. Постройте dashboard для анализа:"
    Write-Host "   - GET /api/dashboard?symbol=$($topToken.Symbol)&interval=60&lookbackHours=24"
    Write-Host ""
    
    Write-Host "3. Что искать в Velocity метриках:" -ForegroundColor Green
    Write-Host "   ✅ Price Velocity > 0 (рост цены)"
    Write-Host "   ✅ Price Acceleration > 0 (ускорение роста)"
    Write-Host "   ✅ Volume Velocity > 50% (всплеск объёма)"
    Write-Host "   ✅ Liquidity Drain Events (при активных покупках)"
    Write-Host ""
    
    # Сохраняем список в файл
    $outputFile = "growing_tokens_$(Get-Date -Format 'yyyyMMdd_HHmmss').txt"
    $growingTokens | Format-Table -AutoSize | Out-File -FilePath $outputFile -Encoding UTF8
    Write-Host "Список сохранён в файл: $outputFile" -ForegroundColor Gray
    
} catch {
    Write-Host "Ошибка при выполнении запроса: $_" -ForegroundColor Red
    Write-Host "Проверьте подключение к интернету и доступность Bybit API." -ForegroundColor Yellow
    exit 1
}

