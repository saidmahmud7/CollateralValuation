using CollateralValuation.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CollateralValuation.Infrastructure.Persistence;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasIndex(x => x.Login).IsUnique();
        b.Property(x => x.Login).HasMaxLength(50);
        b.Property(x => x.FullName).HasMaxLength(200);
        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.ToTable("branches");
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Code).HasMaxLength(20);
    }
}

public class CollateralCaseConfiguration : IEntityTypeConfiguration<CollateralCase>
{
    public void Configure(EntityTypeBuilder<CollateralCase> b)
    {
        b.ToTable("collateral_cases");
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.Status);
        b.HasIndex(x => x.NextRevaluationDate);
        b.Property(x => x.Number).HasMaxLength(30);
        b.Property(x => x.RejectReason).HasMaxLength(2000);

        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreditExpert).WithMany().HasForeignKey(x => x.CreditExpertId).OnDelete(DeleteBehavior.Restrict);

        b.OwnsOne(x => x.Pledgor, p =>
        {
            p.Property(x => x.FullName).HasMaxLength(200);
            p.Property(x => x.Phone).HasMaxLength(30);
        });
        b.Navigation(x => x.Pledgor).IsRequired();

        b.OwnsOne(x => x.Vehicle, v =>
        {
            v.ToTable("case_vehicles");
            v.WithOwner().HasForeignKey("CollateralCaseId");
            v.Property(x => x.Brand).HasMaxLength(100);
            v.Property(x => x.Model).HasMaxLength(100);
            v.Property(x => x.Vin).HasMaxLength(32);
            v.Property(x => x.TechPassportVin).HasMaxLength(32);
            v.Property(x => x.PlateNumber).HasMaxLength(20);
            v.HasIndex(x => x.Vin);
            v.HasIndex(x => x.PlateNumber);
        });

        b.OwnsOne(x => x.RealEstate, r =>
        {
            r.ToTable("case_real_estates");
            r.WithOwner().HasForeignKey("CollateralCaseId");
        });

        b.HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.CollateralCaseId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Valuations).WithOne(x => x.CollateralCase).HasForeignKey(x => x.CollateralCaseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VehicleValuationConfiguration : IEntityTypeConfiguration<VehicleValuation>
{
    public void Configure(EntityTypeBuilder<VehicleValuation> b)
    {
        b.ToTable("vehicle_valuations");
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.Status);
        b.Property(x => x.Number).HasMaxLength(30);
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.CoefficientJustification).HasMaxLength(2000);
        b.Property(x => x.BlockReasons).HasMaxLength(2000);
        b.Property(x => x.ReturnComment).HasMaxLength(2000);
        b.Property(x => x.UsdRate).HasPrecision(18, 4);
        b.Property(x => x.Coefficient).HasPrecision(5, 3);
        b.Property(x => x.BaseCoefficient).HasPrecision(5, 3);
        b.PrimitiveCollection(x => x.JustificationFactors);   // integer[] в PostgreSQL

        b.HasOne(x => x.Appraiser).WithMany().HasForeignKey(x => x.AppraiserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.Restrict);

        b.OwnsOne(x => x.StopFactors, s => s.ToTable("valuation_stop_factors"));
        b.Navigation(x => x.StopFactors).IsRequired();

        b.HasMany(x => x.Analogs).WithOne().HasForeignKey(x => x.ValuationId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.ValuationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ValuationAnalogConfiguration : IEntityTypeConfiguration<ValuationAnalog>
{
    public void Configure(EntityTypeBuilder<ValuationAnalog> b)
    {
        b.ToTable("valuation_analogs");
        b.Property(x => x.Url).HasMaxLength(1000);
        b.Property(x => x.Brand).HasMaxLength(100);
        b.Property(x => x.Model).HasMaxLength(100);
        b.OwnsOne(x => x.Adjustments, a =>
        {
            a.Property(x => x.SaleConditions).HasPrecision(7, 2);
            a.Property(x => x.Year).HasPrecision(7, 2);
            a.Property(x => x.Condition).HasPrecision(7, 2);
            a.Property(x => x.Engine).HasPrecision(7, 2);
            a.Property(x => x.Technical).HasPrecision(7, 2);
            a.Property(x => x.Body).HasPrecision(7, 2);
            a.Property(x => x.Mileage).HasPrecision(7, 2);
        });
        b.Navigation(x => x.Adjustments).IsRequired();
    }
}

public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> b)
    {
        b.ToTable("attachments");
        b.Property(x => x.FileName).HasMaxLength(260);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.StoragePath).HasMaxLength(500);
        b.HasIndex(x => x.AnalogId);
    }
}

public class CoefficientRuleConfiguration : IEntityTypeConfiguration<CoefficientRule>
{
    public void Configure(EntityTypeBuilder<CoefficientRule> b)
    {
        b.ToTable("ref_coefficients");
        b.HasIndex(x => new { x.Category, x.CountryGroup, x.AgeBucket }).IsUnique();
        b.Property(x => x.Coefficient).HasPrecision(5, 3);
    }
}

public class CarBrandConfiguration : IEntityTypeConfiguration<CarBrand>
{
    public void Configure(EntityTypeBuilder<CarBrand> b)
    {
        b.ToTable("ref_car_brands");
        b.HasIndex(x => x.Name).IsUnique();
        b.Property(x => x.Name).HasMaxLength(100);
    }
}

public class AdjustmentRuleConfiguration : IEntityTypeConfiguration<AdjustmentRule>
{
    public void Configure(EntityTypeBuilder<AdjustmentRule> b)
    {
        b.ToTable("ref_adjustment_rules");
        b.HasIndex(x => x.Type).IsUnique();
    }
}

public class ValuationSettingsConfiguration : IEntityTypeConfiguration<ValuationSettings>
{
    public void Configure(EntityTypeBuilder<ValuationSettings> b) => b.ToTable("valuation_settings");
}

public class ReminderConfiguration : IEntityTypeConfiguration<Reminder>
{
    public void Configure(EntityTypeBuilder<Reminder> b)
    {
        b.ToTable("reminders");
        b.HasIndex(x => new { x.CollateralCaseId, x.DueDate }).IsUnique();
        b.HasOne(x => x.CollateralCase).WithMany().HasForeignKey(x => x.CollateralCaseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.ToTable("audit_log");
        b.HasIndex(x => x.Timestamp);
        b.HasIndex(x => new { x.EntityType, x.EntityId });
        b.Property(x => x.Details).HasMaxLength(8000);
    }
}
