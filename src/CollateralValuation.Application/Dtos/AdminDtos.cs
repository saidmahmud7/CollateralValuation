using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Dtos;

// ---------- Auth / users ----------
public record LoginRequest(string Login, string Password);

public record UserDto(
    Guid Id,
    string Login,
    string FullName,
    string? Position,
    string? Phone,
    string? Email,
    UserRole Role,
    Guid? BranchId,
    string? BranchName,
    bool IsActive);

public record CreateUserRequest(
    string Login,
    string Password,
    string FullName,
    string? Position,
    string? Phone,
    string? Email,
    UserRole Role,
    Guid? BranchId);

public record UpdateUserRequest(
    string FullName,
    string? Position,
    string? Phone,
    string? Email,
    UserRole Role,
    Guid? BranchId,
    bool IsActive);

public record ChangePasswordRequest(string NewPassword);

// ---------- Branches ----------
public record SaveBranchRequest(
    string Code,
    string Name,
    string City,
    string? District,
    string? Street,
    string DirectorFullName,
    string? DirectorPhone,
    string? DirectorEmail,
    bool IsActive = true);

// ---------- References ----------
public record CoefficientRuleDto(Guid Id, VehicleCategory Category, CountryGroup CountryGroup, AgeBucket AgeBucket, decimal? Coefficient);

public record UpdateCoefficientRequest(decimal? Coefficient);

public record CarBrandDto(Guid Id, string Name, CountryGroup CountryGroup, string? Country);

public record SaveCarBrandRequest(string Name, CountryGroup CountryGroup, string? Country);

public record AdjustmentRuleDto(Guid Id, AdjustmentType Type, string Name, decimal MinPercent, decimal MaxPercent, decimal? DefaultPercent, string? Hint);

public record UpdateAdjustmentRuleRequest(decimal MinPercent, decimal MaxPercent, decimal? DefaultPercent, string? Hint);

public record ValuationSettingsDto(
    int MileageThreshold,
    decimal MileageAdjustmentPercent,
    decimal YearDiff1To2Percent,
    decimal YearDiffOver2Percent,
    decimal MinorDamagePercent,
    decimal NoticeableDamagePercent,
    decimal SeriousDamagePercent,
    int DefaultRoundingStep,
    decimal PassengerManualMin,
    decimal PassengerManualMax,
    decimal OutOfTableMaxCoefficient);

public record EnumItemDto(int Value, string Name, string Title);

// ---------- Monitoring / audit ----------
public record ReminderDto(
    Guid Id,
    Guid CaseId,
    string CaseNumber,
    string PledgorFullName,
    string? CollateralTitle,
    ReminderKind Kind,
    DateOnly DueDate,
    bool IsOverdue,
    bool IsResolved,
    DateTime CreatedAt);

public record AuditEntryDto(Guid Id, DateTime Timestamp, Guid? UserId, string? UserName, string Action, string EntityType, Guid? EntityId, string? Details);
