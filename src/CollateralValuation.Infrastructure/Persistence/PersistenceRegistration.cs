using CollateralValuation.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CollateralValuation.Infrastructure.Persistence;

public static class PersistenceRegistration
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
                               ?? throw new InvalidOperationException("ConnectionStrings:Default не задан.");

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddScoped<ICollateralCaseRepository, CollateralCaseRepository>();
        services.AddScoped<IValuationRepository, ValuationRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IReferenceRepository, ReferenceRepository>();
        services.AddScoped<IAttachmentRepository, AttachmentRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
        return services;
    }
}

/// <summary>Применяет миграции (если они есть) или создаёт схему БД.</summary>
public class DatabaseInitializer(AppDbContext db, ILogger<DatabaseInitializer> logger) : IDatabaseInitializer
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (db.Database.GetMigrations().Any())
        {
            logger.LogInformation("Применяю миграции EF Core…");
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            logger.LogInformation("Миграций нет — создаю схему через EnsureCreated.");
            await db.Database.EnsureCreatedAsync(ct);
        }
    }
}
