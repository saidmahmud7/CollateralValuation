using CollateralValuation.Application.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public record CaseFilter(
    string? Search,
    CaseStatus? Status,
    CollateralKind? Kind,
    Guid? BranchId,
    Guid? CreditExpertId,
    bool? IsProblemLoan,
    PageQuery Page);

public record ValuationFilter(
    ValuationStatus? Status,
    Guid? AppraiserId,
    Guid? BranchId,
    DateOnly? From,
    DateOnly? To,
    PageQuery Page);

public interface ICollateralCaseRepository
{
    /// <summary>С подразделением, кред. экспертом и вложениями.</summary>
    Task<CollateralCase?> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<CollateralCase>> SearchAsync(CaseFilter filter, CancellationToken ct = default);
    Task<int> CountCreatedInYearAsync(int year, CancellationToken ct = default);
    Task<List<CollateralCase>> GetDueForRevaluationAsync(DateOnly dueUntil, CancellationToken ct = default);
    void Add(CollateralCase entity);
}

public interface IValuationRepository
{
    /// <summary>С аналогами, вложениями, делом (подразделение, эксперт), оценщиком и согласующим.</summary>
    Task<VehicleValuation?> GetAsync(Guid id, CancellationToken ct = default);
    Task<List<VehicleValuation>> ListByCaseAsync(Guid caseId, CancellationToken ct = default);
    Task<PagedResult<VehicleValuation>> SearchAsync(ValuationFilter filter, CancellationToken ct = default);
    Task<int> CountCreatedInYearAsync(int year, CancellationToken ct = default);
    void Add(VehicleValuation entity);
}

public interface IUserRepository
{
    Task<User?> GetAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);
    Task<List<User>> ListAsync(UserRole? role, CancellationToken ct = default);
    Task<bool> AnyAsync(CancellationToken ct = default);
    void Add(User user);
}

public interface IBranchRepository
{
    Task<Branch?> GetAsync(Guid id, CancellationToken ct = default);
    Task<Branch?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<List<Branch>> ListAsync(CancellationToken ct = default);
    void Add(Branch branch);
}

public interface IReferenceRepository
{
    Task<List<CoefficientRule>> GetCoefficientRulesAsync(CancellationToken ct = default);
    Task<CoefficientRule?> GetCoefficientRuleAsync(Guid id, CancellationToken ct = default);
    void AddCoefficientRules(IEnumerable<CoefficientRule> rules);

    Task<List<CarBrand>> GetBrandsAsync(CancellationToken ct = default);
    Task<CarBrand?> GetBrandAsync(Guid id, CancellationToken ct = default);
    Task<CarBrand?> FindBrandAsync(string name, CancellationToken ct = default);
    void AddBrand(CarBrand brand);
    void RemoveBrand(CarBrand brand);

    Task<List<AdjustmentRule>> GetAdjustmentRulesAsync(CancellationToken ct = default);
    void AddAdjustmentRules(IEnumerable<AdjustmentRule> rules);

    Task<ValuationSettings?> GetSettingsAsync(CancellationToken ct = default);
    void AddSettings(ValuationSettings settings);
}

public interface IAttachmentRepository
{
    Task<Attachment?> GetAsync(Guid id, CancellationToken ct = default);
    void Add(Attachment attachment);
    void Remove(Attachment attachment);
}

public interface IReminderRepository
{
    Task<List<Reminder>> ListAsync(bool onlyOpen, CancellationToken ct = default);
    Task<List<Reminder>> ListOpenByCaseAsync(Guid caseId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid caseId, DateOnly dueDate, CancellationToken ct = default);
    void Add(Reminder reminder);
}

public record AuditFilter(string? EntityType, Guid? EntityId, Guid? UserId, DateTime? From, DateTime? To, PageQuery Page);

public interface IAuditRepository
{
    void Add(AuditEntry entry);
    Task<PagedResult<AuditEntry>> SearchAsync(AuditFilter filter, CancellationToken ct = default);
}

/// <summary>Создание/миграция БД при старте.</summary>
public interface IDatabaseInitializer
{
    Task InitializeAsync(CancellationToken ct = default);
}
