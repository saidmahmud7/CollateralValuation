using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Services;

public class AuthService(IUserRepository users, IPasswordHasher hasher)
{
    public async Task<UserDto> ValidateCredentialsAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
            throw new UnauthorizedException();
        var user = await users.GetByLoginAsync(request.Login.Trim().ToLowerInvariant(), ct);
        if (user is null || !user.IsActive || !hasher.Verify(user.PasswordHash, request.Password))
            throw new UnauthorizedException();
        return user.ToDto();
    }

    public async Task<UserDto> GetAsync(Guid id, CancellationToken ct) =>
        (await users.GetAsync(id, ct) ?? throw new NotFoundException("Пользователь", id)).ToDto();
}

public class UserService(IUserRepository users, IBranchRepository branches, IPasswordHasher hasher, IAuditLogger audit, IUnitOfWork uow)
{
    public async Task<List<UserDto>> ListAsync(UserRole? role, CancellationToken ct) =>
        (await users.ListAsync(role, ct)).Select(u => u.ToDto()).ToList();

    public async Task<UserDto> CreateAsync(CreateUserRequest r, CancellationToken ct)
    {
        var v = new Validator()
            .Required(r.Login, "login").MaxLength(r.Login, 50, "login")
            .Required(r.FullName, "fullName").MaxLength(r.FullName, 200, "fullName")
            .Must(r.Password is { Length: >= 8 }, "password", "Пароль — не менее 8 символов.")
            .Phone(r.Phone, "phone")
            .Must(r.Role != UserRole.CreditExpert || !string.IsNullOrWhiteSpace(r.Position), "position", "Для кредитного эксперта укажите должность.");
        v.ThrowIfInvalid();

        var login = r.Login.Trim().ToLowerInvariant();
        if (await users.GetByLoginAsync(login, ct) is not null) throw new ValidationException("login", "Логин уже занят.");
        if (r.BranchId is { } bid && await branches.GetAsync(bid, ct) is null) throw new NotFoundException("Подразделение", bid);

        var user = new User
        {
            Login = login,
            PasswordHash = hasher.Hash(r.Password),
            FullName = r.FullName.Trim(),
            Position = r.Position?.Trim(),
            Phone = r.Phone?.Trim(),
            Email = r.Email?.Trim(),
            Role = r.Role,
            BranchId = r.BranchId
        };
        users.Add(user);
        audit.Log("UserCreated", nameof(User), user.Id, new { user.Login, user.Role });
        await uow.SaveChangesAsync(ct);
        return user.ToDto();
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest r, CancellationToken ct)
    {
        new Validator().Required(r.FullName, "fullName").Phone(r.Phone, "phone").ThrowIfInvalid();
        var user = await users.GetAsync(id, ct) ?? throw new NotFoundException("Пользователь", id);
        if (r.BranchId is { } bid && await branches.GetAsync(bid, ct) is null) throw new NotFoundException("Подразделение", bid);
        user.FullName = r.FullName.Trim();
        user.Position = r.Position?.Trim();
        user.Phone = r.Phone?.Trim();
        user.Email = r.Email?.Trim();
        user.Role = r.Role;
        user.BranchId = r.BranchId;
        user.IsActive = r.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        audit.Log("UserUpdated", nameof(User), user.Id, new { r.Role, r.IsActive });
        await uow.SaveChangesAsync(ct);
        return user.ToDto();
    }

    public async Task ChangePasswordAsync(Guid id, ChangePasswordRequest r, CancellationToken ct)
    {
        if (r.NewPassword is not { Length: >= 8 }) throw new ValidationException("newPassword", "Пароль — не менее 8 символов.");
        var user = await users.GetAsync(id, ct) ?? throw new NotFoundException("Пользователь", id);
        user.PasswordHash = hasher.Hash(r.NewPassword);
        audit.Log("PasswordChanged", nameof(User), user.Id);
        await uow.SaveChangesAsync(ct);
    }
}

public class BranchService(IBranchRepository branches, IAuditLogger audit, IUnitOfWork uow)
{
    public async Task<List<BranchDto>> ListAsync(CancellationToken ct) =>
        (await branches.ListAsync(ct)).Select(b => b.ToDto()).ToList();

    public async Task<BranchDto> CreateAsync(SaveBranchRequest r, CancellationToken ct)
    {
        Validate(r);
        if (await branches.GetByCodeAsync(r.Code.Trim(), ct) is not null) throw new ValidationException("code", "Код подразделения уже существует.");
        var branch = new Branch();
        Apply(branch, r);
        branches.Add(branch);
        audit.Log("BranchCreated", nameof(Branch), branch.Id, new { branch.Code });
        await uow.SaveChangesAsync(ct);
        return branch.ToDto();
    }

    public async Task<BranchDto> UpdateAsync(Guid id, SaveBranchRequest r, CancellationToken ct)
    {
        Validate(r);
        var branch = await branches.GetAsync(id, ct) ?? throw new NotFoundException("Подразделение", id);
        var sameCode = await branches.GetByCodeAsync(r.Code.Trim(), ct);
        if (sameCode is not null && sameCode.Id != id) throw new ValidationException("code", "Код подразделения уже существует.");
        Apply(branch, r);
        branch.UpdatedAt = DateTime.UtcNow;
        audit.Log("BranchUpdated", nameof(Branch), branch.Id);
        await uow.SaveChangesAsync(ct);
        return branch.ToDto();
    }

    private static void Validate(SaveBranchRequest r) => new Validator()
        .Required(r.Code, "code").MaxLength(r.Code, 20, "code")
        .Required(r.Name, "name").Required(r.City, "city")
        .Required(r.DirectorFullName, "directorFullName")
        .Phone(r.DirectorPhone, "directorPhone")
        .ThrowIfInvalid();

    private static void Apply(Branch b, SaveBranchRequest r)
    {
        b.Code = r.Code.Trim();
        b.Name = r.Name.Trim();
        b.City = r.City.Trim();
        b.District = r.District?.Trim();
        b.Street = r.Street?.Trim();
        b.DirectorFullName = r.DirectorFullName.Trim();
        b.DirectorPhone = r.DirectorPhone?.Trim();
        b.DirectorEmail = r.DirectorEmail?.Trim();
        b.IsActive = r.IsActive;
    }
}

/// <summary>Справочники системы (раздел 6).</summary>
public class ReferenceService(IReferenceRepository references, IAuditLogger audit, IUnitOfWork uow)
{
    public Dictionary<string, List<EnumItemDto>> GetEnums() => EnumTitles.All();

    public async Task<List<CoefficientRuleDto>> GetCoefficientsAsync(CancellationToken ct) =>
        (await references.GetCoefficientRulesAsync(ct))
        .OrderBy(r => r.Category).ThenBy(r => r.CountryGroup).ThenBy(r => r.AgeBucket)
        .Select(r => new CoefficientRuleDto(r.Id, r.Category, r.CountryGroup, r.AgeBucket, r.Coefficient)).ToList();

    public async Task<CoefficientRuleDto> UpdateCoefficientAsync(Guid id, UpdateCoefficientRequest r, CancellationToken ct)
    {
        if (r.Coefficient is { } c && (c <= 0 || c > 1)) throw new ValidationException("coefficient", "Коэффициент от 0 до 1 (null = «X»).");
        var rule = await references.GetCoefficientRuleAsync(id, ct) ?? throw new NotFoundException("Коэффициент", id);
        var old = rule.Coefficient;
        rule.Coefficient = r.Coefficient;
        audit.Log("CoefficientChanged", nameof(CoefficientRule), rule.Id, new { rule.Category, rule.CountryGroup, rule.AgeBucket, old, @new = r.Coefficient });
        await uow.SaveChangesAsync(ct);
        return new CoefficientRuleDto(rule.Id, rule.Category, rule.CountryGroup, rule.AgeBucket, rule.Coefficient);
    }

    public async Task<List<CarBrandDto>> GetBrandsAsync(CancellationToken ct) =>
        (await references.GetBrandsAsync(ct)).OrderBy(b => b.Name).Select(ToDto).ToList();

    public async Task<CarBrandDto> CreateBrandAsync(SaveCarBrandRequest r, CancellationToken ct)
    {
        new Validator().Required(r.Name, "name").ThrowIfInvalid();
        if (await references.FindBrandAsync(r.Name.Trim(), ct) is not null) throw new ValidationException("name", "Марка уже есть в справочнике.");
        var brand = new CarBrand { Name = r.Name.Trim(), CountryGroup = r.CountryGroup, Country = r.Country?.Trim() };
        references.AddBrand(brand);
        audit.Log("BrandCreated", nameof(CarBrand), brand.Id, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(brand);
    }

    public async Task<CarBrandDto> UpdateBrandAsync(Guid id, SaveCarBrandRequest r, CancellationToken ct)
    {
        new Validator().Required(r.Name, "name").ThrowIfInvalid();
        var brand = await references.GetBrandAsync(id, ct) ?? throw new NotFoundException("Марка", id);
        brand.Name = r.Name.Trim();
        brand.CountryGroup = r.CountryGroup;
        brand.Country = r.Country?.Trim();
        audit.Log("BrandUpdated", nameof(CarBrand), brand.Id, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(brand);
    }

    public async Task DeleteBrandAsync(Guid id, CancellationToken ct)
    {
        var brand = await references.GetBrandAsync(id, ct) ?? throw new NotFoundException("Марка", id);
        references.RemoveBrand(brand);
        audit.Log("BrandDeleted", nameof(CarBrand), brand.Id, new { brand.Name });
        await uow.SaveChangesAsync(ct);
    }

    public async Task<List<AdjustmentRuleDto>> GetAdjustmentRulesAsync(CancellationToken ct) =>
        (await references.GetAdjustmentRulesAsync(ct)).OrderBy(r => r.Type)
        .Select(r => new AdjustmentRuleDto(r.Id, r.Type, r.Name, r.MinPercent, r.MaxPercent, r.DefaultPercent, r.Hint)).ToList();

    public async Task<AdjustmentRuleDto> UpdateAdjustmentRuleAsync(AdjustmentType type, UpdateAdjustmentRuleRequest r, CancellationToken ct)
    {
        new Validator()
            .Must(r.MinPercent <= r.MaxPercent, "minPercent", "Минимум больше максимума.")
            .Range(r.MinPercent, -50, 50, "minPercent").Range(r.MaxPercent, -50, 50, "maxPercent")
            .Must(r.DefaultPercent is null || (r.DefaultPercent >= r.MinPercent && r.DefaultPercent <= r.MaxPercent), "defaultPercent", "Значение по умолчанию вне диапазона.")
            .ThrowIfInvalid();
        var rule = (await references.GetAdjustmentRulesAsync(ct)).FirstOrDefault(x => x.Type == type)
                   ?? throw new NotFoundException("Корректировка", type);
        rule.MinPercent = r.MinPercent;
        rule.MaxPercent = r.MaxPercent;
        rule.DefaultPercent = r.DefaultPercent;
        rule.Hint = r.Hint;
        audit.Log("AdjustmentRuleChanged", nameof(AdjustmentRule), rule.Id, r);
        await uow.SaveChangesAsync(ct);
        return new AdjustmentRuleDto(rule.Id, rule.Type, rule.Name, rule.MinPercent, rule.MaxPercent, rule.DefaultPercent, rule.Hint);
    }

    public async Task<ValuationSettingsDto> GetSettingsAsync(CancellationToken ct) =>
        ToDto(await references.GetSettingsAsync(ct) ?? new ValuationSettings());

    public async Task<ValuationSettingsDto> UpdateSettingsAsync(ValuationSettingsDto r, CancellationToken ct)
    {
        new Validator()
            .Range(r.MileageThreshold, 0, 1_000_000, "mileageThreshold")
            .Must(r.DefaultRoundingStep is 1 or 10 or 100 or 1000, "defaultRoundingStep", "1, 10, 100 или 1000.")
            .Must(r.PassengerManualMin > 0 && r.PassengerManualMin <= r.PassengerManualMax && r.PassengerManualMax <= 1, "passengerManualMin", "Некорректный диапазон.")
            .Range(r.OutOfTableMaxCoefficient, 0.01m, 1, "outOfTableMaxCoefficient")
            .ThrowIfInvalid();

        var s = await references.GetSettingsAsync(ct);
        if (s is null) { s = new ValuationSettings(); references.AddSettings(s); }
        s.MileageThreshold = r.MileageThreshold;
        s.MileageAdjustmentPercent = r.MileageAdjustmentPercent;
        s.YearDiff1To2Percent = r.YearDiff1To2Percent;
        s.YearDiffOver2Percent = r.YearDiffOver2Percent;
        s.MinorDamagePercent = r.MinorDamagePercent;
        s.NoticeableDamagePercent = r.NoticeableDamagePercent;
        s.SeriousDamagePercent = r.SeriousDamagePercent;
        s.DefaultRoundingStep = r.DefaultRoundingStep;
        s.PassengerManualMin = r.PassengerManualMin;
        s.PassengerManualMax = r.PassengerManualMax;
        s.OutOfTableMaxCoefficient = r.OutOfTableMaxCoefficient;
        audit.Log("SettingsChanged", nameof(ValuationSettings), s.Id, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(s);
    }

    private static CarBrandDto ToDto(CarBrand b) => new(b.Id, b.Name, b.CountryGroup, b.Country);

    private static ValuationSettingsDto ToDto(ValuationSettings s) => new(
        s.MileageThreshold, s.MileageAdjustmentPercent, s.YearDiff1To2Percent, s.YearDiffOver2Percent, s.MinorDamagePercent,
        s.NoticeableDamagePercent, s.SeriousDamagePercent, s.DefaultRoundingStep, s.PassengerManualMin, s.PassengerManualMax,
        s.OutOfTableMaxCoefficient);
}

/// <summary>Мониторинг залогов (п. 27 политики): напоминания о переоценке.</summary>
public class MonitoringService(ICollateralCaseRepository cases, IReminderRepository reminders, IAuditLogger audit, IUnitOfWork uow)
{
    /// <summary>За сколько дней до срока создавать напоминание.</summary>
    public const int LeadDays = 30;

    public async Task<int> GenerateRemindersAsync(DateOnly today, CancellationToken ct)
    {
        var due = await cases.GetDueForRevaluationAsync(today.AddDays(LeadDays), ct);
        var created = 0;
        foreach (var c in due)
        {
            if (c.NextRevaluationDate is not { } date) continue;
            if (await reminders.ExistsAsync(c.Id, date, ct)) continue;
            reminders.Add(new Reminder
            {
                CollateralCaseId = c.Id,
                Kind = c.IsProblemLoan ? ReminderKind.ProblemLoanRevaluation : ReminderKind.AnnualRevaluation,
                DueDate = date
            });
            created++;
        }

        if (created > 0)
        {
            audit.Log("RemindersGenerated", nameof(Reminder), null, new { created, today });
            await uow.SaveChangesAsync(ct);
        }
        return created;
    }

    public async Task<List<ReminderDto>> ListAsync(bool onlyOpen, CancellationToken ct)
    {
        var today = AppClock.Today;
        return (await reminders.ListAsync(onlyOpen, ct))
            .OrderBy(r => r.DueDate)
            .Select(r => new ReminderDto(r.Id, r.CollateralCaseId, r.CollateralCase.Number, r.CollateralCase.Pledgor.FullName,
                r.CollateralCase.CollateralTitle(), r.Kind, r.DueDate, !r.IsResolved && r.DueDate < today, r.IsResolved, r.CreatedAt))
            .ToList();
    }
}
