using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Configuration;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.Http;

public sealed class BybitSymbolClient(ISymbolHttpClientFactory clientFactory, IOptions<TokenSelectionOptions> options, ILogger<BybitSymbolClient> logger) : ITokenSelectionService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly ISymbolHttpClientFactory _clientFactory = clientFactory;
    private readonly TokenSelectionOptions _options = options.Value;
    private readonly ILogger<BybitSymbolClient> _logger = logger;

    public async Task<IReadOnlyList<string>> GetTopSymbolsAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return [];
        }

        var client = _clientFactory.CreateClient();
        
        // Сортируем по изменению цены за 24 часа (price24hPcnt) для выбора растущих токенов
        var query = new Dictionary<string, string?>
        {
            ["category"] = _options.Category,
            ["bizType"] = "contract",
            ["sortBy"] = "price24hPcnt",  // Сортировка по росту за 24 часа
            ["order"] = "desc",           // По убыванию (от большего роста к меньшему)
            ["limit"] = "200"
        };

        var uri = QueryHelpers.AddQueryString("/v5/market/tickers", query);

        using var response = await client.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<BybitTickersEnvelope>(SerializerOptions, cancellationToken);
        if (payload is null || payload.Result?.List is null)
        {
            _logger.LogWarning("Не удалось получить список тикеров от Bybit.");
            return [];
        }

        // Важно: сортируем исходный массив по price24hPcnt по убыванию сразу после получения от API
        // Это гарантирует правильный порядок, даже если API не вернул отсортированные данные
        var sortedTickers = (payload.Result.List ?? Array.Empty<BybitTickerItem>())
            .OrderByDescending(t => 
            {
                // Парсим price24hPcnt для сортировки
                if (decimal.TryParse(t.Price24HPcnt, NumberStyles.Float, CultureInfo.InvariantCulture, out var priceChange))
                {
                    return priceChange;
                }
                return decimal.MinValue; // Если не удалось распарсить, ставим в конец
            })
            .ToList();

        var filtered = sortedTickers
            .Select(t => new SymbolStat(
                t.Symbol, 
                decimal.TryParse(t.Turnover24Hrs, NumberStyles.Float, CultureInfo.InvariantCulture, out var turnover) ? turnover : 0m, 
                decimal.TryParse(t.Price24HPcnt, NumberStyles.Float, CultureInfo.InvariantCulture, out var change) ? change : 0m))
            .Where(stat => stat.Symbol.EndsWith(_options.SymbolSuffixFilter, StringComparison.OrdinalIgnoreCase))
            .Where(stat => !_options.IgnoreSymbols.Contains(stat.Symbol, StringComparer.OrdinalIgnoreCase))
            .Where(stat => stat.PriceChangePercent >= _options.MinPriceChangePercent)  // Только растущие токены (выше минимального порога)
            // Сортировка уже выполнена выше, но оставляем для гарантии правильного порядка
            .OrderByDescending(stat => stat.PriceChangePercent)  // Сортировка по росту (от большего к меньшему)
            .Take(Math.Max(1, _options.TopCount))
            .Select(stat => stat.Symbol)
            .ToList();
        
        _logger.LogInformation(
            "Автоматически выбрано {Count} топ растущих токенов (минимум роста: {MinPercent}%). Символы: {Symbols}",
            filtered.Count,
            _options.MinPriceChangePercent,
            string.Join(", ", filtered));

        return filtered;
    }

    private sealed record SymbolStat(string Symbol, decimal Turnover24h, decimal PriceChangePercent);

    private sealed record BybitTickersEnvelope([property: JsonPropertyName("result")] BybitTickerResult? Result);

    private sealed record BybitTickerResult([property: JsonPropertyName("list")] IReadOnlyList<BybitTickerItem>? List);

    private sealed record BybitTickerItem(
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("turnover24h")] string Turnover24Hrs,
        [property: JsonPropertyName("price24hPcnt")] string Price24HPcnt);
}

