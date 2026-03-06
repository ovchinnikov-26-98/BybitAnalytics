-- Скрипт для проверки работы системы сбора данных стакана
-- Использование: psql -U postgres -d bybit_analytics_dev -f check_data.sql

-- 1. Проверка количества записей в таблице OrderBookDepthSnapshots
SELECT 
    'Общее количество записей' as check_name,
    COUNT(*) as value
FROM "OrderBookDepthSnapshots";

-- 2. Проверка последних записей
SELECT 
    'Последние 10 записей' as check_name,
    "Symbol",
    "CapturedAtUtc",
    "BestBidPrice",
    "BestAskPrice",
    "SpreadPercent",
    "TotalBidVolume",
    "TotalAskVolume",
    "BidAskRatio"
FROM "OrderBookDepthSnapshots"
ORDER BY "CapturedAtUtc" DESC
LIMIT 10;

-- 3. Проверка тикеров, по которым собираются данные
SELECT 
    'Уникальные тикеры' as check_name,
    COUNT(DISTINCT "Symbol") as unique_symbols_count
FROM "OrderBookDepthSnapshots";

SELECT DISTINCT "Symbol" 
FROM "OrderBookDepthSnapshots"
ORDER BY "Symbol";

-- 4. Проверка скорости сбора данных (за последние 5 минут)
SELECT 
    'Скорость сбора данных за последние 5 минут' as check_name,
    "Symbol",
    COUNT(*) as snapshot_count,
    MIN("CapturedAtUtc") as first_snapshot,
    MAX("CapturedAtUtc") as last_snapshot,
    EXTRACT(EPOCH FROM (MAX("CapturedAtUtc") - MIN("CapturedAtUtc"))) / NULLIF(COUNT(*), 0) as avg_interval_seconds
FROM "OrderBookDepthSnapshots"
WHERE "CapturedAtUtc" > NOW() - INTERVAL '5 minutes'
GROUP BY "Symbol"
ORDER BY snapshot_count DESC;

-- 5. Проверка метрик для одного тикера (BTCUSDT)
SELECT 
    'Метрики для BTCUSDT' as check_name,
    "Symbol",
    "BestBidPrice",
    "BestAskPrice",
    "SpreadAbsolute",
    "SpreadPercent",
    "TotalBidVolume",
    "TotalAskVolume",
    "BidAskRatio",
    "BidDepth01Percent",
    "AskDepth01Percent",
    "BidDepth05Percent",
    "AskDepth05Percent",
    "BidDepth1Percent",
    "AskDepth1Percent",
    "CostToMoveBid1Percent",
    "CostToMoveAsk1Percent"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 5;

-- 6. Проверка изменений метрик во времени (за последние 10 минут)
SELECT 
    'Изменения метрик во времени' as check_name,
    "CapturedAtUtc",
    "Symbol",
    "SpreadPercent",
    "BidAskRatio",
    "TotalBidVolume",
    "TotalAskVolume"
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
  AND "CapturedAtUtc" > NOW() - INTERVAL '10 minutes'
ORDER BY "CapturedAtUtc" ASC;

-- 7. Проверка размера базы данных
SELECT 
    'Размер таблицы OrderBookDepthSnapshots' as check_name,
    pg_size_pretty(pg_total_relation_size('"OrderBookDepthSnapshots"')) as table_size;

-- 8. Проверка количества записей за последний час
SELECT 
    'Статистика за последний час' as check_name,
    COUNT(*) as total_records,
    COUNT(DISTINCT "Symbol") as unique_symbols,
    MIN("CapturedAtUtc") as first_record,
    MAX("CapturedAtUtc") as last_record,
    EXTRACT(EPOCH FROM (MAX("CapturedAtUtc") - MIN("CapturedAtUtc"))) / NULLIF(COUNT(*), 0) as avg_interval_seconds
FROM "OrderBookDepthSnapshots"
WHERE "CapturedAtUtc" > NOW() - INTERVAL '1 hour";

-- 9. Проверка JSON данных стакана (структура)
SELECT 
    'Структура JSON данных' as check_name,
    "Symbol",
    jsonb_array_length("BidsJson"::jsonb) as bids_count,
    jsonb_array_length("AsksJson"::jsonb) as asks_count,
    "BidsJson"::jsonb->0->>'Price' as first_bid_price,
    "AsksJson"::jsonb->0->>'Price' as first_ask_price
FROM "OrderBookDepthSnapshots"
WHERE "Symbol" = 'BTCUSDT'
ORDER BY "CapturedAtUtc" DESC
LIMIT 1;

-- 10. Проверка на наличие ошибок (пустые значения в критических полях)
SELECT 
    'Проверка на ошибки' as check_name,
    COUNT(*) as records_with_errors
FROM "OrderBookDepthSnapshots"
WHERE "BestBidPrice" IS NULL
   OR "BestAskPrice" IS NULL
   OR "SpreadPercent" IS NULL
   OR "TotalBidVolume" IS NULL
   OR "TotalAskVolume" IS NULL
   OR "BidsJson" IS NULL
   OR "AsksJson" IS NULL;

-- 11. Статистика по тикерам (топ-10 по количеству записей)
SELECT 
    'Топ-10 тикеров по количеству записей' as check_name,
    "Symbol",
    COUNT(*) as record_count,
    MIN("CapturedAtUtc") as first_record,
    MAX("CapturedAtUtc") as last_record
FROM "OrderBookDepthSnapshots"
GROUP BY "Symbol"
ORDER BY record_count DESC
LIMIT 10;

