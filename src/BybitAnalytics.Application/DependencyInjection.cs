using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Application.Backtesting;
using BybitAnalytics.Application.Ingestion;
using BybitAnalytics.Application.ML;
using BybitAnalytics.Application.Signals;
using BybitAnalytics.Application.Signals.Rules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BybitAnalytics.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<VolumeAnomalyDetector>();
        services.AddScoped<VelocityMetricsCalculator>();
        services.AddScoped<LiquidityDrainAnalyzer>();
        services.AddScoped<MarketDataIngestionService>();
        services.AddScoped<DashboardQueryService>();
        services.AddScoped<Services.PumpEventService>();
        services.AddScoped<BacktestEngine>();
        services.AddScoped<SignalAnalysisService>();
        services.AddScoped<TokenQualityAnalyzer>();
        services.AddSingleton<Metrics.PerformanceMetrics>();

        // Регистрация сервисов анализа тренда
        services.AddScoped<Abstractions.ITrendAnalysisService, TrendAnalysisService>();
        services.AddScoped<Abstractions.ITrendBreakdownService, TrendBreakdownService>();

        // Регистрация ML сервиса
        services.AddSingleton<ISignalPredictionService, SignalPredictionService>();
        services.AddScoped<MLModelTrainingService>();

        // Регистрация ML-улучшенного движка сигналов
        services.AddScoped<MLEnhancedSignalEngine>();

        // Регистрация правил сигналов
        services.AddScoped<ISignalRule, LiquiditySqueezeRule>();
        services.AddScoped<ISignalRule, VolumeDivergenceRule>();
        services.AddScoped<ISignalRule, PriceVelocitySpikeRule>();
        services.AddScoped<ISignalRule, WhaleAccumulationRule>();
        services.AddScoped<ISignalRule, TrendBasedRule>();

        // Регистрация движка правил (с метриками производительности)
        services.AddScoped<SignalRuleEngine>(provider =>
        {
            var rules = provider.GetServices<ISignalRule>();
            var logger = provider.GetRequiredService<ILogger<SignalRuleEngine>>();
            var metrics = provider.GetService<Metrics.PerformanceMetrics>();
            return new SignalRuleEngine(rules, logger, metrics);
        });

        return services;
    }
}

