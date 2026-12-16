using CollateralValuation.Application.Abstractions;
using CollateralValuation.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CollateralValuation.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<CollateralCase> CollateralCases => Set<CollateralCase>();
    public DbSet<VehicleValuation> Valuations => Set<VehicleValuation>();
    public DbSet<ValuationAnalog> ValuationAnalogs => Set<ValuationAnalog>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<CoefficientRule> CoefficientRules => Set<CoefficientRule>();
    public DbSet<CarBrand> CarBrands => Set<CarBrand>();
    public DbSet<AdjustmentRule> AdjustmentRules => Set<AdjustmentRule>();
    public DbSet<ValuationSettings> ValuationSettings => Set<ValuationSettings>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Id (Guid) генерируется в домене (Entity.Id = Guid.NewGuid()).
        // Без ValueGenerated.Never EF посчитает новый дочерний объект (например, аналог, добавленный
        // в коллекцию) существующим и сделает UPDATE вместо INSERT.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(t => !t.IsOwned()))
        {
            var key = entityType.FindPrimaryKey();
            if (key is { Properties.Count: 1 } && key.Properties[0].ClrType == typeof(Guid))
                key.Properties[0].ValueGenerated = ValueGenerated.Never;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        configurationBuilder.Properties<string>().HaveMaxLength(500);
    }
}
