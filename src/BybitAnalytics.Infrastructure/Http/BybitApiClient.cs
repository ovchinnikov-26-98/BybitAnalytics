using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Contracts;
using BybitAnalytics.Infrastructure.Configuration;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BybitAnalytics.Infrastructure.Http;

/// <summary>
/// HTTP-клиент, инкапсулирующий обращения к REST API Bybit.
/// </summary>
public sealed class BybitApiClient : IMarketDataProvider
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly HttpClient _httpClient;
    private readonly BybitOptions _options;
    private readonly ILogger<BybitApiClient> _logger;

    public BybitApiClient(HttpClient httpClient, IOptions<BybitOptions> options, ILogger<BybitApiClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Возвращает список свечей с учётом пагинации и cursor API.
    /// </summary>
    public async Task<IReadOnlyList<RawCandleSlice>> GetKlinesAsync(
        string symbol,
        string interval,
        DateTimeOffset startTime,
        DateTimeOffset? endTime,
        CancellationToken cancellationToken)
    {
        var entries = new List<RawCandleSlice>();
        var cursor = default(string);
        var requestInterval = interval;
        var effectiveEnd = endTime ?? DateTimeOffset.UtcNow;
        var intervalDuration = ResolveInterval(requestInterval);

        do
        {
            var query = new Dictionary<string, string?>
            {
                ["category"] = _options.Category,
                ["symbol"] = symbol,
                ["interval"] = requestInterval,
                ["start"] = startTime.ToUnixTimeMilliseconds().ToString(),
                ["end"] = effectiveEnd.ToUnixTimeMilliseconds().ToString(),
                ["limit"] = _options.MaxKlineLimit.ToString(),
                ["cursor"] = cursor
            };

            var uri = QueryHelpers.AddQueryString("/v5/market/kline", query!);
            using var response = await _httpClient.GetAsync(uri, cancellationToken);
            response.EnsureSuccessStatusCode();

            var envelope = await response.Content.ReadFromJsonAsync<BybitEnvelope<BybitKlineResult>>(SerializerOptions, cancellationToken);
            if (envelope is null)
            {
                throw new InvalidOperationException("Не удалось распарсить ответ Bybit (kline).");
            }

            if (envelope.RetCode != 0)
            {
                throw new InvalidOperationException($"Bybit вернул ошибку {envelope.RetCode}: {envelope.RetMsg}");
            }

            if (envelope.Result?.List is null || envelope.Result.List.Count == 0)
            {
                break;
            }

            entries.AddRange(envelope.Result.List.Select(item => Convert(item, intervalDuration)));
            cursor = envelope.Result.NextPageCursor;
        } while (!string.IsNullOrWhiteSpace(cursor));

        return entries
            .OrderBy(e => e.OpenTime)
            .ToList();

        static RawCandleSlice Convert(IReadOnlyList<string> source, TimeSpan intervalDuration)
        {
            if (source.Count < 7)
            {
                throw new InvalidOperationException("Некорректный формат kline списка.");
            }

            var openTime = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(source[0]));
            var open = decimal.Parse(source[1], CultureInfo.InvariantCulture);
            var high = decimal.Parse(source[2], CultureInfo.InvariantCulture);
            var low = decimal.Parse(source[3], CultureInfo.InvariantCulture);
            var close = decimal.Parse(source[4], CultureInfo.InvariantCulture);
            var volume = decimal.Parse(source[5], CultureInfo.InvariantCulture);
            var turnover = decimal.Parse(source[6], CultureInfo.InvariantCulture);

            return new RawCandleSlice(openTime, openTime.Add(intervalDuration), open, high, low, close, volume, turnover);
        }
    }

    /// <summary>
    /// Загружает текущий снимок стакана (top N) и возвращает null в случае ошибки API.
    /// </summary>
    public async Task<OrderBookDepth?> GetOrderBookAsync(
        string symbol,
        CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string?>
        {
            ["category"] = _options.Category,
            ["symbol"] = symbol,
            ["limit"] = _options.OrderBookDepth.ToString()
        };

        var uri = QueryHelpers.AddQueryString("/v5/market/orderbook", query!);
        using var response = await _httpClient.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();

        var envelope = await response.Content.ReadFromJsonAsync<BybitEnvelope<BybitOrderBookResult>>(SerializerOptions, cancellationToken);
        if (envelope is null)
        {
            throw new InvalidOperationException("Не удалось распарсить ответ Bybit (orderbook).");
        }

        if (envelope.RetCode != 0)
        {
            _logger.LogWarning("Bybit orderbook error {RetCode}: {Message}", envelope.RetCode, envelope.RetMsg);
            return null;
        }

        var result = envelope.Result;
        if (result is null)
        {
            return null;
        }

        var timestamp = result.Timestamp.HasValue
            ? DateTimeOffset.FromUnixTimeMilliseconds(result.Timestamp.Value)
            : DateTimeOffset.UtcNow;

        return new OrderBookDepth(
            Symbol: symbol,
            Timestamp: timestamp,
            Bids: ConvertLevels(result.Bids),
            Asks: ConvertLevels(result.Asks));

        static IReadOnlyList<OrderBookLevel> ConvertLevels(IReadOnlyList<IReadOnlyList<string>> levels)
        {
            return levels
                .Select(level => new OrderBookLevel(
                    Price: decimal.Parse(level[0], CultureInfo.InvariantCulture),
                    Quantity: decimal.Parse(level[1], CultureInfo.InvariantCulture)))
                .ToList();
        }
    }

    private static TimeSpan ResolveInterval(string interval) =>
        interval.ToUpperInvariant() switch
        {
            "1" => TimeSpan.FromMinutes(1),
            "3" => TimeSpan.FromMinutes(3),
            "5" => TimeSpan.FromMinutes(5),
            "15" => TimeSpan.FromMinutes(15),
            "30" => TimeSpan.FromMinutes(30),
            "60" => TimeSpan.FromHours(1),
            "120" => TimeSpan.FromHours(2),
            "240" => TimeSpan.FromHours(4),
            "360" => TimeSpan.FromHours(6),
            "720" => TimeSpan.FromHours(12),
            "D" => TimeSpan.FromDays(1),
            "W" => TimeSpan.FromDays(7),
            "M" => TimeSpan.FromDays(30),
            _ => TimeSpan.FromMinutes(1)
        };

    private sealed record BybitEnvelope<TResult>
    (
        [property: JsonPropertyName("retCode")] int RetCode,
        [property: JsonPropertyName("retMsg")] string RetMsg,
        [property: JsonPropertyName("result")] TResult? Result
    );

    private sealed record BybitKlineResult(
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("symbol")] string Symbol,
        [property: JsonPropertyName("list")] IReadOnlyList<IReadOnlyList<string>> List,
        [property: JsonPropertyName("nextPageCursor")] string? NextPageCursor
    );

    private sealed record BybitOrderBookResult(
        [property: JsonPropertyName("b")] IReadOnlyList<IReadOnlyList<string>> Bids,
        [property: JsonPropertyName("a")] IReadOnlyList<IReadOnlyList<string>> Asks,
        [property: JsonPropertyName("ts")] long? Timestamp
    );
}

