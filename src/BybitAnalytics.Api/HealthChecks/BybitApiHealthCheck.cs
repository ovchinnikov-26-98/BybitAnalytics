using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using BybitAnalytics.Infrastructure.Configuration;

namespace BybitAnalytics.Api.HealthChecks;

/// <summary>
/// Health check для проверки доступности Bybit API.
/// </summary>
public sealed class BybitApiHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    private readonly BybitOptions _options;
    private readonly ILogger<BybitApiHealthCheck> _logger;

    public BybitApiHealthCheck(
        HttpClient httpClient,
        IOptions<BybitOptions> options,
        ILogger<BybitApiHealthCheck> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Простая проверка доступности API через получение списка инструментов
            var url = $"{_options.BaseUrl}/v5/market/instruments-info?category={_options.Category}&limit=1";
            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return HealthCheckResult.Healthy("Bybit API доступен");
            }

            return HealthCheckResult.Degraded($"Bybit API вернул статус {response.StatusCode}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при проверке здоровья Bybit API");
            return HealthCheckResult.Unhealthy("Bybit API недоступен", ex);
        }
    }
}

