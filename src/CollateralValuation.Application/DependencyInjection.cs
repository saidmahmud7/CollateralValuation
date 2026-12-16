using CollateralValuation.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CollateralValuation.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<AuditService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<BranchService>();
        services.AddScoped<ReferenceService>();
        services.AddScoped<CollateralCaseService>();
        services.AddScoped<ValuationService>();
        services.AddScoped<DocumentService>();
        services.AddScoped<MonitoringService>();
        return services;
    }
}
