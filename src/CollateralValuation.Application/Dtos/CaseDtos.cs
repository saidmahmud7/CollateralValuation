using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Dtos;

public record PledgorDto(string FullName, string Phone);

public record CreateCaseRequest(Guid BranchId, CollateralKind Kind, PledgorDto Pledgor, Guid? CreditExpertId);

public record UpdateCaseRequest(Guid BranchId, PledgorDto Pledgor);

public record VehicleDto(
    VehicleCategory Category,
    string Brand,
    string Model,
    int Year,
    FuelType FuelType,
    int Mileage,
    MileageUnit MileageUnit,
    int? EngineVolumeCc,
    string? Vin,
    string? PlateNumber,
    string? Color,
    string? TechPassportNumber,
    string? TechPassportVin,
    string? BodyType,
    CountryGroup? CountryGroup,      // если не указано — берётся из справочника марок
    VehicleCondition Condition,
    DamageLevel DamageLevel,
    double? Latitude,
    double? Longitude);

public record RealEstateDto(
    RealEstateType Type,
    string City,
    string? District,
    string Address,
    double? Latitude,
    double? Longitude,
    BuildingMarket? Market,
    int? TotalFloors,
    int? Floor,
    int? Rooms,
    decimal? TotalArea,
    decimal? LandArea,
    decimal? UsefulArea,
    TechnicalCondition? TechnicalCondition,
    string? WallMaterial);

public record AttachmentDto(
    Guid Id,
    AttachmentKind Kind,
    TitleDocumentType? TitleDocumentType,
    Guid? AnalogId,
    string FileName,
    string ContentType,
    long Size,
    DateTime UploadedAt);

public record EmployeeDto(Guid Id, string FullName, string? Position, string? Phone, string? Email, UserRole Role);

public record BranchDto(
    Guid Id,
    string Code,
    string Name,
    string City,
    string? District,
    string? Street,
    string DirectorFullName,
    string? DirectorPhone,
    string? DirectorEmail,
    bool IsActive);

public record ValuationShortDto(
    Guid Id,
    string Number,
    DateOnly ValuationDate,
    ValuationStatus Status,
    bool IsRevaluation,
    decimal? FairValueTjs,
    decimal? CollateralValueTjs,
    string AppraiserFullName);

public record CaseListItemDto(
    Guid Id,
    string Number,
    CaseStatus Status,
    CollateralKind Kind,
    string BranchName,
    string CreditExpertFullName,
    string PledgorFullName,
    string? CollateralTitle,
    DateTime CreatedAt,
    bool IsProblemLoan,
    DateOnly? NextRevaluationDate,
    decimal? CurrentCollateralValueTjs);

public record CaseDetailsDto(
    Guid Id,
    string Number,
    CaseStatus Status,
    string? RejectReason,
    CollateralKind Kind,
    BranchDto Branch,
    EmployeeDto CreditExpert,
    PledgorDto Pledgor,
    VehicleDto? Vehicle,
    RealEstateDto? RealEstate,
    IReadOnlyList<AttachmentDto> Attachments,
    IReadOnlyList<string> MissingInspectionData,
    bool IsProblemLoan,
    DateOnly? LastValuationDate,
    DateOnly? NextRevaluationDate,
    decimal? CurrentCollateralValueTjs,
    IReadOnlyList<ValuationShortDto> Valuations,
    DateTime CreatedAt);

public record UploadFileRequest(
    Stream Content,
    string FileName,
    string ContentType,
    long Size,
    AttachmentKind Kind,
    TitleDocumentType? TitleDocumentType,
    Guid? AnalogId);

public record FileDownload(Stream Content, string FileName, string ContentType);

public record RejectCaseRequest(string Reason);

public record ProblemLoanRequest(bool IsProblemLoan);
