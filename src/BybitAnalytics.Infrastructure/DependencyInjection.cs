using System.Net.Http;
using BybitAnalytics.Application.Abstractions;
using BybitAnalytics.Application.Configuration;
using BybitAnalytics.Application.Notifications;
using BybitAnalytics.Infrastructure.Configuration;
using BybitAnalytics.Infrastructure.Http;
using BybitAnalytics.Infrastructure.Persistence;
using BybitAnalytics.Infrastructure.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace BybitAnalytics.Infrastructure;

/// <summary>
/// Регистрация инфраструктурных зависимостей: БД, репозитории, HttpClient.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<BybitOptions>(configuration.GetSection(BybitOptions.SectionName));
        services.Configure<OrderBookIngestionOptions>(configuration.GetSection(OrderBookIngestionOptions.SectionName));
        services.Configure<MarketDataIngestionOptions>(configuration.GetSection(MarketDataIngestionOptions.SectionName));
        services.Configure<TokenSelectionOptions>(configuration.GetSection(TokenSelectionOptions.SectionName));
        services.Configure<SignalGenerationOptions>(configuration.GetSection(SignalGenerationOptions.SectionName));
        services.Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.SectionName));
        services.Configure<SignalRuleThresholdsOptions>(configuration.GetSection(SignalRuleThresholdsOptions.SectionName));
        services.Configure<Application.Configuration.TokenQualityFilterOptions>(configuration.GetSection(Application.Configuration.TokenQualityFilterOptions.SectionName));
        services.Configure<MLOptions>(configuration.GetSection(MLOptions.SectionName));

        services.AddDbContext<AnalyticsDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("Analytics")
                                   ?? "Host=localhost;Port=5432;Database=bybit_analytics;Username=postgres;Password=postgres";
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IMarketDataRepository, MarketDataRepository>();
        services.AddScoped<IPumpEventRepository, PumpEventRepository>();
        services.AddScoped<IOrderBookDepthRepository, OrderBookDepthRepository>();
        services.AddScoped<IPumpSignalRepository, PumpSignalRepository>();
        services.AddScoped<ITokenSelectionService, BybitSymbolClient>();
        services.AddSingleton<ISymbolHttpClientFactory, SymbolHttpClientFactory>();

        services.AddHttpClient("BybitSymbols", (provider, client) =>
        {
            var bybitOptions = provider.GetRequiredService<IOptions<BybitOptions>>().Value;
            client.BaseAddress = new Uri(bybitOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddHostedService<HostedServices.OrderBookDepthIngestionHostedService>();
        services.AddHostedService<HostedServices.MarketDataIngestionHostedService>();
        services.AddHostedService<HostedServices.SignalGenerationHostedService>();

        // Typed HttpClient с политиками устойчивости к временным ошибкам и Limit Rate/429.
        services.AddHttpClient<IMarketDataProvider, BybitApiClient>((provider, client) =>
            {
                var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BybitOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .AddPolicyHandler(GetRetryPolicy());

        // Telegram Bot Client (для внутреннего использования TelegramNotifier)
        services.AddHttpClient<TelegramBotClient>((provider, client) =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Telegram Notifier (главная реализация ITelegramNotifier)
        services.AddScoped<ITelegramNotifier, Telegram.TelegramNotifier>();

        return services;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy() =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(response => (int)response.StatusCode == 429)
            .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
}

