using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Services;
using CollateralValuation.Infrastructure.Documents;
using CollateralValuation.Infrastructure.Ocr;
using CollateralValuation.Infrastructure.Persistence;
using CollateralValuation.Infrastructure.Seed;
using CollateralValuation.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CollateralValuation.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);

        services.Configure<FileStorageOptions>(configuration.GetSection("FileStorage"));
        services.Configure<NbtOptions>(configuration.GetSection("Nbt"));
        services.Configure<GoogleVisionOptions>(configuration.GetSection("GoogleVision"));
        services.Configure<TesseractOptions>(configuration.GetSection("Tesseract"));

        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IDocumentGenerator, DocumentGenerator>();
        services.AddHttpClient<IExchangeRateProvider, NbtExchangeRateProvider>();
        // Движок распознавания техпаспорта: "Tesseract" (локально, по умолчанию) или "Google" (Cloud Vision)
        var ocrProvider = configuration["Ocr:Provider"] ?? "Tesseract";
        if (ocrProvider.Equals("Google", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<ITechPassportOcr, GoogleVisionTechPassportOcr>();
        else
            services.AddSingleton<ITechPassportOcr, TesseractTechPassportOcr>();

        services.AddScoped<DataSeeder>();
        services.AddHostedService<MonitoringBackgroundService>();
        return services;
    }
}

/// <summary>Раз в сутки создаёт напоминания о переоценке (п. 27 политики).</summary>
public class MonitoringBackgroundService(IServiceScopeFactory scopeFactory, ILogger<MonitoringBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<MonitoringService>();
                var created = await service.GenerateRemindersAsync(AppClock.Today, stoppingToken);
                if (created > 0) logger.LogInformation("Мониторинг: создано напоминаний — {Count}", created);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Ошибка фоновой задачи мониторинга");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}