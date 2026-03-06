using System.IO;
using BybitAnalytics.Application;
using BybitAnalytics.Application.Analysis;
using BybitAnalytics.Infrastructure;
using BybitAnalytics.Infrastructure.Configuration;
using BybitAnalytics.Infrastructure.Logging;
using BybitAnalytics.Infrastructure.Persistence;
using BybitAnalytics.Api.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var logsDirectory = Path.Combine(builder.Environment.ContentRootPath, "Logs");
Directory.CreateDirectory(logsDirectory);

builder.Logging.ClearProviders();
builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            Path.Combine(logsDirectory, "api-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14);

    // Добавляем Telegram sink для отправки ошибок
    var telegramSection = context.Configuration.GetSection("Telegram");
    var telegramLoggingSection = telegramSection.GetSection("Logging");
    var telegramEnabled = telegramLoggingSection.GetValue<bool>("Enabled", false);
    var telegramBotToken = telegramSection.GetValue<string>("BotToken");
    var telegramChatId = telegramSection.GetValue<string>("ChatId");
    var minLogLevelStr = telegramLoggingSection.GetValue<string>("MinLogLevel", "Error");
    
    if (telegramEnabled && !string.IsNullOrWhiteSpace(telegramBotToken) && !string.IsNullOrWhiteSpace(telegramChatId))
    {
        var minLogLevel = minLogLevelStr?.ToLowerInvariant() switch
        {
            "fatal" => Serilog.Events.LogEventLevel.Fatal,
            "error" => Serilog.Events.LogEventLevel.Error,
            "warning" => Serilog.Events.LogEventLevel.Warning,
            "information" => Serilog.Events.LogEventLevel.Information,
            _ => Serilog.Events.LogEventLevel.Error
        };

        configuration.WriteTo.Sink(
            new TelegramSink(
                telegramBotToken!,
                telegramChatId!,
                minLogLevel,
                batchSizeLimit: 10,
                period: TimeSpan.FromSeconds(5),
                maxMessageLength: 4000),
            minLogLevel);
    }
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddControllers();

// Health Checks
builder.Services.AddHttpClient<BybitApiHealthCheck>((provider, client) =>
{
    var options = provider.GetRequiredService<IOptions<BybitOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AnalyticsDbContext>("database", tags: new[] { "ready" })
    .AddCheck<BybitApiHealthCheck>("bybit_api", tags: new[] { "ready" });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Включаем XML комментарии для Swagger документации
    // Путь к XML файлу документации API проекта
    var apiXmlFile = Path.Combine(
        AppContext.BaseDirectory,
        $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(apiXmlFile))
    {
        options.IncludeXmlComments(apiXmlFile, includeControllerXmlComments: true);
    }

    // Путь к XML файлу документации Application проекта
    var applicationAssembly = typeof(VolumeAnomalyDetector).Assembly;
    var applicationXmlFile = Path.Combine(
        AppContext.BaseDirectory,
        $"{applicationAssembly.GetName().Name}.xml");
    if (File.Exists(applicationXmlFile))
    {
        options.IncludeXmlComments(applicationXmlFile);
    }

    // Настройка информации о API
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Bybit Analytics API",
        Version = "v1",
        Description = """
            API для анализа аномальных объёмов, velocity метрик и истощения ликвидности на бирже Bybit.
            
            ## Основные возможности:
            - 📊 **Сбор данных**: автоматический сбор свечей и стакана заказов
            - 📈 **Анализ метрик**: расчёт скорости и ускорения изменения цены/объёма
            - 🔍 **Детекция сигналов**: автоматическая генерация сигналов на основе правил
            - 📱 **Уведомления**: интеграция с Telegram для отправки сигналов
            - 📉 **Backtesting**: тестирование стратегий на исторических данных
            
            ## Быстрый старт:
            1. Проверьте здоровье системы: `GET /health`
            2. Получите метрики производительности: `GET /api/Metrics/symbol-processing`
            3. Просмотрите статистику сигналов: `GET /api/Signals/statistics`
            """,
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "Bybit Analytics",
        },
        License = new Microsoft.OpenApi.Models.OpenApiLicense
        {
            Name = "MIT"
        }
    });

    // Группировка по тегам для лучшей организации
    options.TagActionsBy(api => new[] { api.GroupName ?? api.ActionDescriptor.RouteValues["controller"] ?? "Default" });
    
    // Настройка для лучшего отображения
    options.CustomSchemaIds(type => type.FullName?.Replace("+", ".") ?? type.Name);
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    // Применяем миграции/создаём схемы в PostgreSQL при запуске.
    var dbContext = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
    await dbContext.Database.MigrateAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Bybit Analytics API v1");
    options.RoutePrefix = "swagger"; // Swagger UI будет доступен по /swagger
    options.DisplayRequestDuration();
    options.EnableDeepLinking();
    options.EnableFilter();
    options.EnableValidator();
    options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.List);
    options.DefaultModelsExpandDepth(2);
    options.DefaultModelRendering(Swashbuckle.AspNetCore.SwaggerUI.ModelRendering.Model);
    options.ShowExtensions();
    options.EnableTryItOutByDefault();
});

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapControllers();

// Health Checks endpoints
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false // Liveness check - всегда здоров, если приложение запущено
});

// Загружаем ML модель при старте (если включено)
await using (var scope = app.Services.CreateAsyncScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var mlOptions = scope.ServiceProvider.GetService<IOptions<BybitAnalytics.Infrastructure.Configuration.MLOptions>>()?.Value;
    
    if (mlOptions?.Enabled == true && mlOptions.AutoLoadOnStartup)
    {
        try
        {
            var predictionService = scope.ServiceProvider.GetRequiredService<BybitAnalytics.Application.ML.ISignalPredictionService>();
            var modelPath = mlOptions.ModelPath;
            
            if (File.Exists(modelPath))
            {
                await predictionService.LoadModelAsync(modelPath);
                logger.LogInformation("✅ ML модель успешно загружена из {ModelPath}", modelPath);
            }
            else
            {
                logger.LogWarning("⚠️ ML модель не найдена по пути {ModelPath}. Модель будет работать без предсказаний до обучения.", modelPath);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Ошибка при загрузке ML модели при старте приложения");
        }
    }
    else
    {
        logger.LogInformation("ML модель не загружается при старте (Enabled={Enabled}, AutoLoadOnStartup={AutoLoad})", 
            mlOptions?.Enabled ?? false, 
            mlOptions?.AutoLoadOnStartup ?? false);
    }
}

// Отправляем уведомление о запуске бота в Telegram
await using (var scope = app.Services.CreateAsyncScope())
{
    var telegramNotifier = scope.ServiceProvider.GetService<BybitAnalytics.Application.Notifications.ITelegramNotifier>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var mlOptions = scope.ServiceProvider.GetService<IOptions<BybitAnalytics.Infrastructure.Configuration.MLOptions>>()?.Value;
    var predictionService = scope.ServiceProvider.GetService<BybitAnalytics.Application.ML.ISignalPredictionService>();
    
    if (telegramNotifier != null)
    {
        try
        {
            var mlStatus = predictionService?.IsModelLoaded == true ? "✅ Загружена" : "❌ Не загружена";
            var startupMessage = $"""
                ✅ <b>Bybit Analytics Bot запущен</b>
                
                🕐 <b>Время запуска:</b> {DateTimeOffset.UtcNow:dd.MM.yyyy HH:mm:ss} UTC
                🌐 <b>Окружение:</b> {app.Environment.EnvironmentName}
                
                📊 <b>Сервисы активны:</b>
                • Сбор рыночных данных
                • Анализ аномалий объема
                • Генерация сигналов
                • Уведомления в Telegram
                • ML модель: {mlStatus}
                
                <i>Бот готов к работе!</i>
                """;
            
            await telegramNotifier.SendMessageAsync(startupMessage);
            logger.LogInformation("Уведомление о запуске бота отправлено в Telegram");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось отправить уведомление о запуске бота в Telegram");
        }
    }
    else
    {
        logger.LogInformation("Telegram уведомления отключены или не настроены");
    }
}

app.Run();
