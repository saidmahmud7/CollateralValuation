using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Domain.Entities;

/// <summary>Фиксирует залоговую стоимость по согласованной оценке и считает дату следующей переоценки.</summary>
public class CollateralCase : AuditableEntity
{
    public string Number { get; set; } = null!;

    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public Guid CreditExpertId { get; set; }
    public User CreditExpert { get; set; } = null!;

    public Pledgor Pledgor { get; set; } = new();

    public CollateralKind Kind { get; set; }
    public VehicleInfo? Vehicle { get; set; }
    public RealEstateInfo? RealEstate { get; set; }

    public CaseStatus Status { get; private set; } = CaseStatus.Draft;
    public string? RejectReason { get; private set; }

    // Мониторинг (п. 27 политики)
    public bool IsProblemLoan { get; set; }
    public DateOnly? LastValuationDate { get; private set; }
    public DateOnly? NextRevaluationDate { get; private set; }
    public decimal? CurrentCollateralValueTjs { get; private set; }

    public List<Attachment> Attachments { get; set; } = new();
    public List<VehicleValuation> Valuations { get; set; } = new();

    public static readonly AttachmentKind[] RequiredPledgorFiles =
    {
        AttachmentKind.PassportFront, AttachmentKind.PassportBack, AttachmentKind.SelfieWithPassport
    };

    public static readonly AttachmentKind[] RequiredVehicleFiles =
    {
        AttachmentKind.TechPassportFront, AttachmentKind.TechPassportBack,
        AttachmentKind.VehicleFront, AttachmentKind.VehicleBack, AttachmentKind.VehicleLeft,
        AttachmentKind.VehicleRight, AttachmentKind.VehicleVin, AttachmentKind.VehicleOdometer,
        AttachmentKind.VehicleInterior, AttachmentKind.VehicleVideo
    };

    public static readonly AttachmentKind[] RequiredRealEstateFiles =
    {
        AttachmentKind.RealEstateTechPassportScan, AttachmentKind.TitleDocument
    };

    public bool IsEditable => Status == CaseStatus.Draft;

    public void EnsureEditable()
    {
        if (!IsEditable)
            throw new DomainException("Данные осмотра можно менять только в статусе «Черновик».");
    }

    /// <summary>Возвращает список того, чего не хватает для завершения осмотра.</summary>
    public List<string> GetMissingInspectionData()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Pledgor.FullName)) missing.Add("ФИО залогодателя");
        if (string.IsNullOrWhiteSpace(Pledgor.Phone)) missing.Add("Телефон залогодателя");

        var kinds = Attachments.Select(a => a.Kind).ToHashSet();
        IEnumerable<AttachmentKind> required = RequiredPledgorFiles;

        if (Kind == CollateralKind.Movable)
        {
            if (Vehicle is null) missing.Add("Данные транспортного средства");
            required = required.Concat(RequiredVehicleFiles);
        }
        else
        {
            if (RealEstate is null) missing.Add("Данные недвижимости");
            required = required.Concat(RequiredRealEstateFiles);
        }

        missing.AddRange(required.Where(k => !kinds.Contains(k)).Select(k => $"Файл: {k}"));
        return missing;
    }

    public void CompleteInspection()
    {
        EnsureEditable();
        var missing = GetMissingInspectionData();
        if (missing.Count > 0)
            throw new DomainException("Осмотр не заполнен: " + string.Join(", ", missing));
        Status = CaseStatus.InspectionCompleted;
    }

    /// <summary>Вернуть дело кредитному эксперту на исправление данных осмотра.</summary>
    public void ReopenInspection()
    {
        if (Status != CaseStatus.InspectionCompleted)
            throw new DomainException("Вернуть на доработку можно только дело с завершённым осмотром.");
        Status = CaseStatus.Draft;
    }

    public void Reject(string reason)
    {
        Status = CaseStatus.Rejected;
        RejectReason = reason;
    }

    /// <summary>Фиксирует результат оценки, переданный в Colvir, и считает дату следующей переоценки.</summary>
    public void RegisterPledgedValue(DateOnly valuationDate, decimal collateralValueTjs)
    {
        Status = CaseStatus.Pledged;
        LastValuationDate = valuationDate;
        CurrentCollateralValueTjs = collateralValueTjs;
        RecalculateNextRevaluation();
    }

    public void SetProblemLoan(bool isProblem)
    {
        IsProblemLoan = isProblem;
        RecalculateNextRevaluation();
    }

    private void RecalculateNextRevaluation()
    {
        if (LastValuationDate is null) return;
        NextRevaluationDate = LastValuationDate.Value.AddMonths(IsProblemLoan ? 3 : 12);
    }
}

/// <summary>Данные залогодателя.</summary>
public class Pledgor
{
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

/// <summary>Движимый залог — транспорт.</summary>
public class VehicleInfo
{
    public VehicleCategory Category { get; set; }
    public string Brand { get; set; } = null!;
    public string Model { get; set; } = null!;
    public int Year { get; set; }
    public FuelType FuelType { get; set; }
    public int Mileage { get; set; }
    public MileageUnit MileageUnit { get; set; } = MileageUnit.Kilometers;
    public int? EngineVolumeCc { get; set; }   // для электромобилей может отсутствовать
    public string? Vin { get; set; }
    public string? PlateNumber { get; set; }
    public string? Color { get; set; }
    public string? TechPassportNumber { get; set; }
    /// <summary>VIN, указанный в техпаспорте — для автоматической проверки совпадения.</summary>
    public string? TechPassportVin { get; set; }
    public string? BodyType { get; set; }
    public CountryGroup CountryGroup { get; set; }
    public VehicleCondition Condition { get; set; } = VehicleCondition.Average;
    public DamageLevel DamageLevel { get; set; } = DamageLevel.None;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public string Title => $"{Brand} {Model}".Trim();

    public bool VinMatchesTechPassport =>
        string.IsNullOrWhiteSpace(TechPassportVin) ||
        string.Equals(Normalize(Vin), Normalize(TechPassportVin), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string? s) => (s ?? string.Empty).Replace(" ", "").Replace("-", "").Trim();
}

/// <summary>Недвижимый залог — квартира, хавли, объект.</summary>
public class RealEstateInfo
{
    public RealEstateType Type { get; set; }
    public string City { get; set; } = null!;
    public string? District { get; set; }
    public string Address { get; set; } = null!;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public BuildingMarket? Market { get; set; }      // только квартира
    public int? TotalFloors { get; set; }
    public int? Floor { get; set; }                  // только квартира
    public int? Rooms { get; set; }
    public decimal? TotalArea { get; set; }
    public decimal? LandArea { get; set; }           // хавли / объект
    public decimal? UsefulArea { get; set; }         // хавли / объект
    public TechnicalCondition? TechnicalCondition { get; set; }
    public string? WallMaterial { get; set; }
}

/// <summary>Файл (фото, видео, скан, скриншот).</summary>
public class Attachment : Entity
{
    public Guid? CollateralCaseId { get; set; }
    public Guid? ValuationId { get; set; }
    public Guid? AnalogId { get; set; }

    public AttachmentKind Kind { get; set; }
    public TitleDocumentType? TitleDocumentType { get; set; }
    public string FileName { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long Size { get; set; }
    public string StoragePath { get; set; } = null!;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public Guid? UploadedBy { get; set; }

    public bool IsImage => ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
}
