-- SQL скрипт для проверки существования базы данных bybit_analytics_dev
-- Использование: psql -U postgres -f check_database_exists.sql

-- Проверка существования базы данных
SELECT 
    datname as "Имя базы данных",
    pg_size_pretty(pg_database_size(datname)) as "Размер",
    datcollate as "Collate",
    datctype as "Ctype"
FROM pg_database
WHERE datname = 'bybit_analytics_dev';

-- Если база данных существует, вы увидите одну строку с её информацией
-- Если база данных не существует, результат будет пустым

-- Альтернативный способ - список всех баз данных
SELECT datname as "База данных"
FROM pg_database
WHERE datistemplate = false
ORDER BY datname;

