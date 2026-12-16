using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Dtos;

public record  CreateValuationRequest(Guid CaseId, DateOnly? ValuationDate, string? City);

public record UpdateValuationHeaderRequest(DateOnly ValuationDate, string City, int? RoundingStep);

public record SetUsdRateRequest(decimal Rate);

public record AdjustmentsDto(
    decimal SaleConditions,
    decimal Year,
    decimal Condition,
    decimal Engine,
    decimal Technical,
    decimal Body,
    decimal Mileage);

public record AnalogInputDto(
    Guid? Id,
    string Url,
    string Brand,
    string Model,
    int Year,
    int? EngineVolumeCc,
    FuelType FuelType,
    int Mileage,
    VehicleCondition Condition,
    decimal PriceTjs,
    AdjustmentsDto? Adjustments);

public record SetAnalogsRequest(IReadOnlyList<AnalogInputDto> Analogs);

public record AnalogDto(
    Guid Id,
    int Order,
    string Url,
    string Brand,
    string Model,
    int Year,
    int? EngineVolumeCc,
    FuelType FuelType,
    int Mileage,
    VehicleCondition Condition,
    decimal PriceTjs,
    decimal? PriceUsd,
    AdjustmentsDto Adjustments,
    decimal? AfterSaleConditions,
    decimal? AfterYear,
    decimal? AfterCondition,
    decimal? AfterEngine,
    decimal? AfterTechnical,
    decimal? AfterBody,
    decimal? AdjustedPriceTjs,
    Guid? PhotoId,
    Guid? ScreenshotId);

public record StopFactorsDto(
    bool VinMismatch,
    bool ElementDamageOver40Percent,
    bool ThroughDamageOrTears,
    bool Corrosion,
    bool EngineDoesNotStart,
    bool PlateOrVinMissing,
    bool NumbersUnidentifiable,
    bool HighWearOrNotWorking);

public record SetCoefficientRequest(decimal? Coefficient, string? Justification, IReadOnlyList<JustificationFactor>? Factors);

public record CoefficientSuggestionDto(
    int VehicleAge,
    AgeBucket? AgeBucket,
    VehicleCategory Category,
    CountryGroup CountryGroup,
    decimal? BaseCoefficient,
    bool ManualRequired,
    decimal ManualMin,
    decimal ManualMax,
    string Explanation);

public record AnalogSuggestionDto(Guid AnalogId, int Order, AdjustmentsDto Adjustments, IReadOnlyList<string> Notes);

public record ReturnValuationRequest(string Comment);

public record ValuationDto(
    Guid Id,
    string Number,
    Guid CaseId,
    string CaseNumber,
    bool IsRevaluation,
    ValuationStatus Status,
    string? BlockReasons,
    DateOnly ValuationDate,
    string City,
    decimal? UsdRate,
    RateSource? RateSource,
    int RoundingStep,
    string CollateralTitle,
    string? Vin,
    string? PlateNumber,
    IReadOnlyList<AnalogDto> Analogs,
    StopFactorsDto StopFactors,
    IReadOnlyList<string> AutoStopFactors,
    decimal? BaseCoefficient,
    decimal? Coefficient,
    bool CoefficientIsManual,
    string? CoefficientJustification,
    IReadOnlyList<JustificationFactor> JustificationFactors,
    decimal? AverageAdjustedPriceTjs,
    decimal? FairValueTjs,
    decimal? FairValueUsd,
    decimal? CollateralValueTjs,
    decimal? CollateralValueUsd,
    string? FairValueTjsInWords,
    string? CollateralValueTjsInWords,
    EmployeeDto Appraiser,
    EmployeeDto? ApprovedBy,
    DateTime? SubmittedAt,
    DateTime? ApprovedAt,
    string? ReturnComment,
    bool PledgorConsentSigned,
    DateTime? PledgorConsentAt,
    DateTime? PledgeRegisteredAt,
    IReadOnlyList<AttachmentDto> Attachments,
    IReadOnlyList<string> Warnings,
    DateTime CreatedAt);

public record ValuationListItemDto(
    Guid Id,
    string Number,
    Guid CaseId,
    string CaseNumber,
    string BranchName,
    string PledgorFullName,
    string CollateralTitle,
    DateOnly ValuationDate,
    ValuationStatus Status,
    decimal? FairValueTjs,
    decimal? CollateralValueTjs,
    string AppraiserFullName);
