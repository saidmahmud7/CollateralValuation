using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Domain.Services;

namespace CollateralValuation.Application.Common;

public static class Mappings
{
    public static BranchDto ToDto(this Branch b) => new(
        b.Id, b.Code, b.Name, b.City, b.District, b.Street, b.DirectorFullName, b.DirectorPhone, b.DirectorEmail,
        b.IsActive);

    public static EmployeeDto ToEmployeeDto(this User u) => new(u.Id, u.FullName, u.Position, u.Phone, u.Email, u.Role);

    public static UserDto ToDto(this User u) => new(
        u.Id, u.Login, u.FullName, u.Position, u.Phone, u.Email, u.Role, u.BranchId, u.Branch?.Name, u.IsActive);

    public static AttachmentDto ToDto(this Attachment a) => new(
        a.Id, a.Kind, a.TitleDocumentType, a.AnalogId, a.FileName, a.ContentType, a.Size, a.UploadedAt);

    public static VehicleDto ToDto(this VehicleInfo v) => new(
        v.Category, v.Brand, v.Model, v.Year, v.FuelType, v.Mileage, v.MileageUnit, v.EngineVolumeCc, v.Vin,
        v.PlateNumber,
        v.Color, v.TechPassportNumber, v.TechPassportVin, v.BodyType, v.CountryGroup, v.Condition, v.DamageLevel,
        v.Latitude, v.Longitude);

    public static RealEstateDto ToDto(this RealEstateInfo r) => new(
        r.Type, r.City, r.District, r.Address, r.Latitude, r.Longitude, r.Market, r.TotalFloors, r.Floor, r.Rooms,
        r.TotalArea, r.LandArea, r.UsefulArea, r.TechnicalCondition, r.WallMaterial);

    public static string? CollateralTitle(this CollateralCase c) => c.Kind == CollateralKind.Movable
        ? c.Vehicle is null ? null : $"{c.Vehicle.Title} {c.Vehicle.Year}, {c.Vehicle.PlateNumber}"
        : c.RealEstate is null
            ? null
            : $"{EnumTitles.Title(c.RealEstate.Type)}: {c.RealEstate.City}, {c.RealEstate.Address}";

    public static CaseListItemDto ToListItem(this CollateralCase c) => new(
        c.Id, c.Number, c.Status, c.Kind, c.Branch.Name, c.CreditExpert.FullName, c.Pledgor.FullName,
        c.CollateralTitle(),
        c.CreatedAt, c.IsProblemLoan, c.NextRevaluationDate, c.CurrentCollateralValueTjs);

    public static ValuationShortDto ToShortDto(this VehicleValuation v) => new(
        v.Id, v.Number, v.ValuationDate, v.Status, v.IsRevaluation, v.FairValueTjs, v.CollateralValueTjs,
        v.Appraiser.FullName);

    public static CaseDetailsDto ToDetails(this CollateralCase c, IEnumerable<VehicleValuation> valuations) => new(
        c.Id, c.Number, c.Status, c.RejectReason, c.Kind, c.Branch.ToDto(), c.CreditExpert.ToEmployeeDto(),
        new PledgorDto(c.Pledgor.FullName, c.Pledgor.Phone), c.Vehicle?.ToDto(), c.RealEstate?.ToDto(),
        c.Attachments.OrderBy(a => a.Kind).Select(a => a.ToDto()).ToList(),
        c.Status == CaseStatus.Draft
            ? c.GetMissingInspectionData().Select(HumanizeMissing).ToList()
            : new List<string>(),
        c.IsProblemLoan, c.LastValuationDate, c.NextRevaluationDate, c.CurrentCollateralValueTjs,
        valuations.OrderByDescending(v => v.CreatedAt).Select(v => v.ToShortDto()).ToList(),
        c.CreatedAt);

    /// <summary>«Файл: PassportFront» → «Файл: Паспорт — лицевая сторона».</summary>
    public static string HumanizeMissing(string item) =>
        item.StartsWith("Файл: ") && Enum.TryParse<AttachmentKind>(item[6..], out var kind)
            ? "Файл: " + EnumTitles.Title(kind)
            : item;

    public static AdjustmentsDto ToDto(this Adjustments a) =>
        new(a.SaleConditions, a.Year, a.Condition, a.Engine, a.Technical, a.Body, a.Mileage);

    public static Adjustments ToDomain(this AdjustmentsDto a) => new()
    {
        SaleConditions = a.SaleConditions, Year = a.Year, Condition = a.Condition, Engine = a.Engine,
        Technical = a.Technical, Body = a.Body, Mileage = a.Mileage
    };

    public static StopFactorsDto ToDto(this StopFactors s) => new(
        s.VinMismatch, s.ElementDamageOver40Percent, s.ThroughDamageOrTears, s.Corrosion, s.EngineDoesNotStart,
        s.PlateOrVinMissing, s.NumbersUnidentifiable, s.HighWearOrNotWorking);

    public static StopFactors ToDomain(this StopFactorsDto s) => new()
    {
        VinMismatch = s.VinMismatch, ElementDamageOver40Percent = s.ElementDamageOver40Percent,
        ThroughDamageOrTears = s.ThroughDamageOrTears, Corrosion = s.Corrosion,
        EngineDoesNotStart = s.EngineDoesNotStart,
        PlateOrVinMissing = s.PlateOrVinMissing, NumbersUnidentifiable = s.NumbersUnidentifiable,
        HighWearOrNotWorking = s.HighWearOrNotWorking
    };

    public static AnalogDto ToDto(this ValuationAnalog a, IEnumerable<Attachment> attachments)
    {
        var own = attachments.Where(x => x.AnalogId == a.Id).ToList();
        return new AnalogDto(
            a.Id, a.Order, a.Url, a.Brand, a.Model, a.Year, a.EngineVolumeCc, a.FuelType, a.Mileage, a.Condition,
            a.PriceTjs, a.PriceUsd, a.Adjustments.ToDto(), a.AfterSaleConditions, a.AfterYear, a.AfterCondition,
            a.AfterEngine, a.AfterTechnical, a.AfterBody, a.AdjustedPriceTjs,
            own.LastOrDefault(x => x.Kind == AttachmentKind.AnalogPhoto)?.Id,
            own.LastOrDefault(x => x.Kind == AttachmentKind.AnalogScreenshot)?.Id);
    }

    public static ValuationDto ToDto(this VehicleValuation v)
    {
        var c = v.CollateralCase;
        var vehicle = c.Vehicle!;
        var warnings = new List<string>();
        if (v.Analogs.Count is > 0 and < VehicleValuation.RecommendedAnalogs)
            warnings.Add($"Рекомендуется не менее {VehicleValuation.RecommendedAnalogs} аналогов.");
        if (v.UsdRate is not null && v.RateSource == RateSource.Manual)
            warnings.Add("Курс введён вручную — проверьте по официальному сайту НБТ и приложите скриншот.");
        if (v.Analogs.Count > 0 &&
            v.Attachments.Count(a => a.Kind == AttachmentKind.AnalogScreenshot) < v.Analogs.Count)
            warnings.Add("Не для всех аналогов приложены скриншоты объявлений.");

        return new ValuationDto(
            v.Id, v.Number, c.Id, c.Number, v.IsRevaluation, v.Status, v.BlockReasons, v.ValuationDate, v.City,
            v.UsdRate, v.RateSource, v.RoundingStep, $"{vehicle.Title} {vehicle.Year}", vehicle.Vin,
            vehicle.PlateNumber,
            v.Analogs.OrderBy(a => a.Order).Select(a => a.ToDto(v.Attachments)).ToList(),
            v.StopFactors.ToDto(), v.StopFactors.Evaluate(vehicle),
            v.BaseCoefficient, v.Coefficient, v.CoefficientIsManual, v.CoefficientJustification, v.JustificationFactors,
            v.AverageAdjustedPriceTjs, v.FairValueTjs, v.FairValueUsd, v.CollateralValueTjs, v.CollateralValueUsd,
            v.FairValueTjs is null ? null : NumberToWords.MoneyRussian(v.FairValueTjs.Value, Currency.Tjs),
            v.CollateralValueTjs is null ? null : NumberToWords.MoneyRussian(v.CollateralValueTjs.Value, Currency.Tjs),
            v.Appraiser.ToEmployeeDto(), v.ApprovedBy?.ToEmployeeDto(), v.SubmittedAt, v.ApprovedAt, v.ReturnComment,
            v.PledgorConsentSigned, v.PledgorConsentAt, v.PledgeRegisteredAt,
            v.Attachments.Select(a => a.ToDto()).ToList(),
            warnings,
            v.CreatedAt);
    }

    public static ValuationListItemDto ToListItem(this VehicleValuation v) => new(
        v.Id, v.Number, v.CollateralCaseId, v.CollateralCase.Number, v.CollateralCase.Branch.Name,
        v.CollateralCase.Pledgor.FullName, v.CollateralCase.CollateralTitle() ?? "", v.ValuationDate, v.Status,
        v.FairValueTjs, v.CollateralValueTjs, v.Appraiser.FullName);
}