using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CollateralValuation.Infrastructure.Persistence;

internal static class QueryExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<T>(items, total, page.SafePage, page.SafePageSize);
    }

    public static (DateTime From, DateTime To) YearRange(int year) =>
        (new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc));
}

public class CollateralCaseRepository(AppDbContext db) : ICollateralCaseRepository
{
    private IQueryable<CollateralCase> WithDetails => db.CollateralCases
        .Include(x => x.Branch)
        .Include(x => x.CreditExpert)
        .Include(x => x.Attachments)
        .AsSplitQuery();

    public Task<CollateralCase?> GetAsync(Guid id, CancellationToken ct = default) =>
        WithDetails.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<PagedResult<CollateralCase>> SearchAsync(CaseFilter f, CancellationToken ct = default)
    {
        var q = db.CollateralCases.Include(x => x.Branch).Include(x => x.CreditExpert).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = $"%{f.Search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Number, s)
                             || EF.Functions.ILike(x.Pledgor.FullName, s)
                             || EF.Functions.ILike(x.Pledgor.Phone, s)
                             || (x.Vehicle != null && (EF.Functions.ILike(x.Vehicle.Vin!, s) || EF.Functions.ILike(x.Vehicle.PlateNumber!, s)))
                             || (x.RealEstate != null && EF.Functions.ILike(x.RealEstate.Address, s)));
        }
        if (f.Status is { } status) q = q.Where(x => x.Status == status);
        if (f.Kind is { } kind) q = q.Where(x => x.Kind == kind);
        if (f.BranchId is { } branchId) q = q.Where(x => x.BranchId == branchId);
        if (f.CreditExpertId is { } expertId) q = q.Where(x => x.CreditExpertId == expertId);
        if (f.IsProblemLoan is { } problem) q = q.Where(x => x.IsProblemLoan == problem);

        return q.OrderByDescending(x => x.CreatedAt).ToPagedAsync(f.Page, ct);
    }

    public Task<int> CountCreatedInYearAsync(int year, CancellationToken ct = default)
    {
        var (from, to) = QueryExtensions.YearRange(year);
        return db.CollateralCases.CountAsync(x => x.CreatedAt >= from && x.CreatedAt < to, ct);
    }

    public Task<List<CollateralCase>> GetDueForRevaluationAsync(DateOnly dueUntil, CancellationToken ct = default) =>
        db.CollateralCases
            .Where(x => x.Status == CaseStatus.Pledged && x.NextRevaluationDate != null && x.NextRevaluationDate <= dueUntil)
            .ToListAsync(ct);

    public void Add(CollateralCase entity) => db.CollateralCases.Add(entity);
}

public class ValuationRepository(AppDbContext db) : IValuationRepository
{
    public Task<VehicleValuation?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Valuations
            .Include(x => x.Analogs)
            .Include(x => x.Attachments)
            .Include(x => x.Appraiser)
            .Include(x => x.ApprovedBy)
            .Include(x => x.CollateralCase).ThenInclude(c => c.Branch)
            .Include(x => x.CollateralCase).ThenInclude(c => c.CreditExpert)
            .Include(x => x.CollateralCase).ThenInclude(c => c.Attachments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<VehicleValuation>> ListByCaseAsync(Guid caseId, CancellationToken ct = default) =>
        db.Valuations.Include(x => x.Appraiser).Where(x => x.CollateralCaseId == caseId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct);

    public Task<PagedResult<VehicleValuation>> SearchAsync(ValuationFilter f, CancellationToken ct = default)
    {
        var q = db.Valuations.AsNoTracking()
            .Include(x => x.Appraiser)
            .Include(x => x.CollateralCase).ThenInclude(c => c.Branch)
            .AsQueryable();

        if (f.Status is { } status) q = q.Where(x => x.Status == status);
        if (f.AppraiserId is { } appraiserId) q = q.Where(x => x.AppraiserId == appraiserId);
        if (f.BranchId is { } branchId) q = q.Where(x => x.CollateralCase.BranchId == branchId);
        if (f.From is { } from) q = q.Where(x => x.ValuationDate >= from);
        if (f.To is { } to) q = q.Where(x => x.ValuationDate <= to);

        return q.OrderByDescending(x => x.CreatedAt).ToPagedAsync(f.Page, ct);
    }

    public Task<int> CountCreatedInYearAsync(int year, CancellationToken ct = default)
    {
        var (from, to) = QueryExtensions.YearRange(year);
        return db.Valuations.CountAsync(x => x.CreatedAt >= from && x.CreatedAt < to, ct);
    }

    public void Add(VehicleValuation entity) => db.Valuations.Add(entity);
}

public class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Users.Include(x => x.Branch).FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default) =>
        db.Users.Include(x => x.Branch).FirstOrDefaultAsync(x => x.Login == login, ct);

    public Task<List<User>> ListAsync(UserRole? role, CancellationToken ct = default) =>
        db.Users.Include(x => x.Branch).Where(x => role == null || x.Role == role).OrderBy(x => x.FullName).ToListAsync(ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) => db.Users.AnyAsync(ct);

    public void Add(User user) => db.Users.Add(user);
}

public class BranchRepository(AppDbContext db) : IBranchRepository
{
    public Task<Branch?> GetAsync(Guid id, CancellationToken ct = default) => db.Branches.FirstOrDefaultAsync(x => x.Id == id, ct);
    public Task<Branch?> GetByCodeAsync(string code, CancellationToken ct = default) => db.Branches.FirstOrDefaultAsync(x => x.Code == code, ct);
    public Task<List<Branch>> ListAsync(CancellationToken ct = default) => db.Branches.OrderBy(x => x.Code).ToListAsync(ct);
    public void Add(Branch branch) => db.Branches.Add(branch);
}

public class ReferenceRepository(AppDbContext db) : IReferenceRepository
{
    public Task<List<CoefficientRule>> GetCoefficientRulesAsync(CancellationToken ct = default) => db.CoefficientRules.ToListAsync(ct);
    public Task<CoefficientRule?> GetCoefficientRuleAsync(Guid id, CancellationToken ct = default) => db.CoefficientRules.FirstOrDefaultAsync(x => x.Id == id, ct);
    public void AddCoefficientRules(IEnumerable<CoefficientRule> rules) => db.CoefficientRules.AddRange(rules);

    public Task<List<CarBrand>> GetBrandsAsync(CancellationToken ct = default) => db.CarBrands.ToListAsync(ct);
    public Task<CarBrand?> GetBrandAsync(Guid id, CancellationToken ct = default) => db.CarBrands.FirstOrDefaultAsync(x => x.Id == id, ct);
    public Task<CarBrand?> FindBrandAsync(string name, CancellationToken ct = default)
    {
        var lower = name.ToLower();
        return db.CarBrands.FirstOrDefaultAsync(x => x.Name.ToLower() == lower, ct);
    }
    public void AddBrand(CarBrand brand) => db.CarBrands.Add(brand);
    public void RemoveBrand(CarBrand brand) => db.CarBrands.Remove(brand);

    public Task<List<AdjustmentRule>> GetAdjustmentRulesAsync(CancellationToken ct = default) => db.AdjustmentRules.ToListAsync(ct);
    public void AddAdjustmentRules(IEnumerable<AdjustmentRule> rules) => db.AdjustmentRules.AddRange(rules);

    public Task<ValuationSettings?> GetSettingsAsync(CancellationToken ct = default) => db.ValuationSettings.FirstOrDefaultAsync(ct);
    public void AddSettings(ValuationSettings settings) => db.ValuationSettings.Add(settings);
}

public class AttachmentRepository(AppDbContext db) : IAttachmentRepository
{
    public Task<Attachment?> GetAsync(Guid id, CancellationToken ct = default) => db.Attachments.FirstOrDefaultAsync(x => x.Id == id, ct);
    public void Add(Attachment attachment) => db.Attachments.Add(attachment);
    public void Remove(Attachment attachment) => db.Attachments.Remove(attachment);
}

public class ReminderRepository(AppDbContext db) : IReminderRepository
{
    public Task<List<Reminder>> ListAsync(bool onlyOpen, CancellationToken ct = default) =>
        db.Reminders.Include(x => x.CollateralCase).Where(x => !onlyOpen || !x.IsResolved).ToListAsync(ct);

    public Task<List<Reminder>> ListOpenByCaseAsync(Guid caseId, CancellationToken ct = default) =>
        db.Reminders.Where(x => x.CollateralCaseId == caseId && !x.IsResolved).ToListAsync(ct);

    public Task<bool> ExistsAsync(Guid caseId, DateOnly dueDate, CancellationToken ct = default) =>
        db.Reminders.AnyAsync(x => x.CollateralCaseId == caseId && x.DueDate == dueDate, ct);

    public void Add(Reminder reminder) => db.Reminders.Add(reminder);
}

public class AuditRepository(AppDbContext db) : IAuditRepository
{
    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);

    public Task<PagedResult<AuditEntry>> SearchAsync(AuditFilter f, CancellationToken ct = default)
    {
        var q = db.AuditEntries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(f.EntityType)) q = q.Where(x => x.EntityType == f.EntityType);
        if (f.EntityId is { } entityId) q = q.Where(x => x.EntityId == entityId);
        if (f.UserId is { } userId) q = q.Where(x => x.UserId == userId);
        // Npgsql требует Kind=Utc для timestamptz.
        if (f.From is { } from) { var utc = DateTime.SpecifyKind(from, DateTimeKind.Utc); q = q.Where(x => x.Timestamp >= utc); }
        if (f.To is { } to) { var utc = DateTime.SpecifyKind(to, DateTimeKind.Utc); q = q.Where(x => x.Timestamp <= utc); }
        return q.OrderByDescending(x => x.Timestamp).ToPagedAsync(f.Page, ct);
    }
}
