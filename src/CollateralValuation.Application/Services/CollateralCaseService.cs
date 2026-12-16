using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Services;

/// <summary>Залоговые дела: данные осмотра (Схема проекта по оценкам).</summary>
public class CollateralCaseService(
    ICollateralCaseRepository cases,
    IValuationRepository valuations,
    IBranchRepository branches,
    IUserRepository users,
    IReferenceRepository references,
    IAttachmentRepository attachments,
    IFileStorage storage,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IUnitOfWork uow)
{
    public const long MaxImageSize = 15 * 1024 * 1024;
    public const long MaxVideoSize = 200 * 1024 * 1024;

    public async Task<PagedResult<CaseListItemDto>> SearchAsync(CaseFilter filter, CancellationToken ct)
    {
        // Кредитный эксперт видит только свои дела.
        if (currentUser.Role == UserRole.CreditExpert)
            filter = filter with { CreditExpertId = currentUser.UserId };

        var page = await cases.SearchAsync(filter, ct);
        return new PagedResult<CaseListItemDto>(page.Items.Select(c => c.ToListItem()).ToList(), page.Total, page.Page, page.PageSize);
    }

    public async Task<CaseDetailsDto> GetAsync(Guid id, CancellationToken ct)
    {
        var entity = await LoadForReadAsync(id, ct);
        var list = await valuations.ListByCaseAsync(id, ct);
        return entity.ToDetails(list);
    }

    public async Task<CaseDetailsDto> CreateAsync(CreateCaseRequest request, CancellationToken ct)
    {
        ValidatePledgor(request.Pledgor);

        var branch = await branches.GetAsync(request.BranchId, ct) ?? throw new NotFoundException("Подразделение", request.BranchId);
        if (!branch.IsActive) throw new DomainException("Подразделение неактивно.");

        var expertId = currentUser.Role == UserRole.CreditExpert
            ? currentUser.UserId
            : request.CreditExpertId ?? throw new ValidationException("creditExpertId", "Укажите кредитного эксперта.");
        var expert = await users.GetAsync(expertId, ct) ?? throw new NotFoundException("Сотрудник", expertId);
        if (expert.Role != UserRole.CreditExpert) throw new DomainException("Указанный сотрудник не является кредитным экспертом.");

        var year = DateTime.UtcNow.Year;
        var number = $"ЗД-{year}-{await cases.CountCreatedInYearAsync(year, ct) + 1:D5}";

        var entity = new CollateralCase
        {
            Number = number,
            BranchId = branch.Id,
            Branch = branch,
            CreditExpertId = expert.Id,
            CreditExpert = expert,
            Kind = request.Kind,
            Pledgor = new Pledgor { FullName = request.Pledgor.FullName.Trim(), Phone = request.Pledgor.Phone.Trim() },
            CreatedBy = currentUser.UserId
        };

        cases.Add(entity);
        audit.Log("CaseCreated", nameof(CollateralCase), entity.Id, new { entity.Number, entity.Kind });
        await uow.SaveChangesAsync(ct);
        return entity.ToDetails(Array.Empty<VehicleValuation>());
    }

    public async Task<CaseDetailsDto> UpdateAsync(Guid id, UpdateCaseRequest request, CancellationToken ct)
    {
        ValidatePledgor(request.Pledgor);
        var entity = await LoadForEditAsync(id, ct);

        if (entity.BranchId != request.BranchId)
        {
            var branch = await branches.GetAsync(request.BranchId, ct) ?? throw new NotFoundException("Подразделение", request.BranchId);
            entity.BranchId = branch.Id;
            entity.Branch = branch;
        }

        entity.Pledgor = new Pledgor { FullName = request.Pledgor.FullName.Trim(), Phone = request.Pledgor.Phone.Trim() };
        Touch(entity);
        audit.Log("CaseUpdated", nameof(CollateralCase), entity.Id);
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CaseDetailsDto> SetVehicleAsync(Guid id, VehicleDto dto, CancellationToken ct)
    {
        var entity = await LoadForEditAsync(id, ct);
        if (entity.Kind != CollateralKind.Movable) throw new DomainException("Дело оформлено на недвижимый залог.");

        var v = new Validator()
            .Required(dto.Brand, "brand").MaxLength(dto.Brand, 100, "brand")
            .Required(dto.Model, "model").MaxLength(dto.Model, 100, "model")
            .Range(dto.Year, 1950, DateTime.UtcNow.Year + 1, "year")
            .Range(dto.Mileage, 0, 5_000_000, "mileage")
            .Range(dto.EngineVolumeCc, 0, 30_000, "engineVolumeCc")
            .MaxLength(dto.Vin, 32, "vin")
            .MaxLength(dto.PlateNumber, 20, "plateNumber")
            .Range(dto.Latitude is null ? null : (decimal)dto.Latitude, -90, 90, "latitude")
            .Range(dto.Longitude is null ? null : (decimal)dto.Longitude, -180, 180, "longitude")
            .Must(dto.FuelType == FuelType.Electric || dto.EngineVolumeCc is > 0, "engineVolumeCc", "Укажите объём двигателя.");
        v.ThrowIfInvalid();

        var countryGroup = dto.CountryGroup;
        if (countryGroup is null)
        {
            var brand = await references.FindBrandAsync(dto.Brand.Trim(), ct);
            countryGroup = brand?.CountryGroup
                ?? throw new ValidationException("countryGroup", "Марки нет в справочнике — выберите страну производителя вручную.");
        }

        entity.Vehicle = new VehicleInfo
        {
            Category = dto.Category,
            Brand = dto.Brand.Trim(),
            Model = dto.Model.Trim(),
            Year = dto.Year,
            FuelType = dto.FuelType,
            Mileage = dto.Mileage,
            MileageUnit = dto.MileageUnit,
            EngineVolumeCc = dto.EngineVolumeCc,
            Vin = dto.Vin?.Trim().ToUpperInvariant(),
            PlateNumber = dto.PlateNumber?.Trim().ToUpperInvariant(),
            Color = dto.Color?.Trim(),
            TechPassportNumber = dto.TechPassportNumber?.Trim(),
            TechPassportVin = dto.TechPassportVin?.Trim().ToUpperInvariant(),
            BodyType = dto.BodyType?.Trim(),
            CountryGroup = countryGroup.Value,
            Condition = dto.Condition,
            DamageLevel = dto.DamageLevel,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude
        };
        Touch(entity);
        audit.Log("VehicleSaved", nameof(CollateralCase), entity.Id, new { dto.Brand, dto.Model, dto.Vin });
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CaseDetailsDto> SetRealEstateAsync(Guid id, RealEstateDto dto, CancellationToken ct)
    {
        var entity = await LoadForEditAsync(id, ct);
        if (entity.Kind != CollateralKind.Immovable) throw new DomainException("Дело оформлено на движимый залог.");

        var v = new Validator()
            .Required(dto.City, "city")
            .Required(dto.Address, "address")
            .Range(dto.TotalFloors, 1, 200, "totalFloors")
            .Range(dto.Rooms, 0, 500, "rooms")
            .Range(dto.TotalArea, 0, 1_000_000, "totalArea")
            .Range(dto.LandArea, 0, 10_000_000, "landArea")
            .Range(dto.UsefulArea, 0, 1_000_000, "usefulArea");
        if (dto.Type == RealEstateType.Apartment)
        {
            v.Must(dto.Market is not null, "market", "Укажите тип застройки (вторичный рынок / новостройка).");
            v.Must(dto.Floor is not null, "floor", "Укажите этаж квартиры.");
            v.Must(dto.Floor is null || dto.TotalFloors is null || dto.Floor <= dto.TotalFloors, "floor", "Этаж больше этажности здания.");
        }
        v.ThrowIfInvalid();

        var isApartment = dto.Type == RealEstateType.Apartment;
        entity.RealEstate = new RealEstateInfo
        {
            Type = dto.Type,
            City = dto.City.Trim(),
            District = dto.District?.Trim(),
            Address = dto.Address.Trim(),
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            Market = isApartment ? dto.Market : null,
            TotalFloors = dto.TotalFloors,
            Floor = isApartment ? dto.Floor : null,
            Rooms = dto.Rooms,
            TotalArea = dto.TotalArea,
            LandArea = isApartment ? null : dto.LandArea,
            UsefulArea = isApartment ? null : dto.UsefulArea,
            TechnicalCondition = dto.TechnicalCondition,
            WallMaterial = dto.WallMaterial?.Trim()
        };
        Touch(entity);
        audit.Log("RealEstateSaved", nameof(CollateralCase), entity.Id, new { dto.Type, dto.City });
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<AttachmentDto> UploadAsync(Guid id, UploadFileRequest file, CancellationToken ct)
    {
        var entity = await LoadForEditAsync(id, ct);
        if (file.Kind is AttachmentKind.AnalogPhoto or AttachmentKind.AnalogScreenshot or AttachmentKind.NbtRateScreenshot)
            throw new DomainException("Файлы аналогов и курса загружаются в оценку.");
        if (file.Kind == AttachmentKind.TitleDocument && file.TitleDocumentType is null)
            throw new ValidationException("titleDocumentType", "Укажите вид правоустанавливающего документа.");
        ValidateFile(file);

        // Для однозначных видов (паспорт, фото спереди и т.п.) новый файл заменяет старый.
        if (file.Kind is not (AttachmentKind.TitleDocument or AttachmentKind.RealEstatePhoto or AttachmentKind.Other))
        {
            foreach (var old in entity.Attachments.Where(a => a.Kind == file.Kind).ToList())
            {
                entity.Attachments.Remove(old);
                attachments.Remove(old);
                await storage.DeleteAsync(old.StoragePath, ct);
            }
        }

        var path = await storage.SaveAsync(file.Content, file.FileName, $"cases/{entity.Id}", ct);
        var attachment = new Attachment
        {
            CollateralCaseId = entity.Id,
            Kind = file.Kind,
            TitleDocumentType = file.Kind == AttachmentKind.TitleDocument ? file.TitleDocumentType : null,
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Size = file.Size,
            StoragePath = path,
            UploadedBy = currentUser.UserId
        };
        attachments.Add(attachment);
        entity.Attachments.Add(attachment);
        audit.Log("CaseFileUploaded", nameof(CollateralCase), entity.Id, new { file.Kind, file.FileName });
        await uow.SaveChangesAsync(ct);
        return attachment.ToDto();
    }

    public async Task DeleteAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var entity = await LoadForEditAsync(id, ct);
        var attachment = entity.Attachments.FirstOrDefault(a => a.Id == attachmentId) ?? throw new NotFoundException("Файл", attachmentId);
        entity.Attachments.Remove(attachment);
        attachments.Remove(attachment);
        await storage.DeleteAsync(attachment.StoragePath, ct);
        audit.Log("CaseFileDeleted", nameof(CollateralCase), entity.Id, new { attachment.Kind, attachment.FileName });
        await uow.SaveChangesAsync(ct);
    }

    public async Task<CaseDetailsDto> CompleteInspectionAsync(Guid id, CancellationToken ct)
    {
        var entity = await LoadForEditAsync(id, ct);
        var missing = entity.GetMissingInspectionData();
        if (missing.Count > 0)
            throw new DomainException("Осмотр не заполнен: " + string.Join(", ", missing.Select(Mappings.HumanizeMissing)));
        entity.CompleteInspection();
        Touch(entity);
        audit.Log("InspectionCompleted", nameof(CollateralCase), entity.Id);
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CaseDetailsDto> ReopenInspectionAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser, UserRole.Head, UserRole.Admin);
        var entity = await cases.GetAsync(id, ct) ?? throw new NotFoundException("Залоговое дело", id);
        var list = await valuations.ListByCaseAsync(id, ct);
        if (list.Any(v => v.Status is not (ValuationStatus.Draft or ValuationStatus.Blocked or ValuationStatus.Returned)))
            throw new DomainException("По делу есть рассчитанная оценка — сначала верните её на доработку.");
        entity.ReopenInspection();
        Touch(entity);
        audit.Log("InspectionReopened", nameof(CollateralCase), entity.Id);
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CaseDetailsDto> RejectAsync(Guid id, RejectCaseRequest request, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser, UserRole.Head);
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ValidationException("reason", "Укажите причину отказа.");
        var entity = await cases.GetAsync(id, ct) ?? throw new NotFoundException("Залоговое дело", id);
        if (entity.Status == CaseStatus.Pledged) throw new DomainException("Залог уже оформлен.");
        entity.Reject(request.Reason.Trim());
        Touch(entity);
        audit.Log("CaseRejected", nameof(CollateralCase), entity.Id, new { request.Reason });
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CaseDetailsDto> SetProblemLoanAsync(Guid id, ProblemLoanRequest request, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser, UserRole.Head, UserRole.RiskManager);
        var entity = await cases.GetAsync(id, ct) ?? throw new NotFoundException("Залоговое дело", id);
        entity.SetProblemLoan(request.IsProblemLoan);
        Touch(entity);
        audit.Log("ProblemLoanChanged", nameof(CollateralCase), entity.Id, new { request.IsProblemLoan });
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<FileDownload> DownloadAsync(Guid attachmentId, CancellationToken ct)
    {
        var attachment = await attachments.GetAsync(attachmentId, ct) ?? throw new NotFoundException("Файл", attachmentId);
        if (currentUser.Role == UserRole.CreditExpert && attachment.CollateralCaseId is { } caseId)
            await LoadForReadAsync(caseId, ct);   // проверка доступа к делу
        var stream = await storage.OpenReadAsync(attachment.StoragePath, ct);
        return new FileDownload(stream, attachment.FileName, attachment.ContentType);
    }

    // ---------------- helpers ----------------

    internal static void ValidateFile(UploadFileRequest file)
    {
        var isVideo = file.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
        var isImage = file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        var isPdf = file.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase);

        if (file.Size <= 0) throw new ValidationException("file", "Пустой файл.");
        if (file.Kind == AttachmentKind.VehicleVideo)
        {
            if (!isVideo) throw new ValidationException("file", "Для видео допускаются только видеофайлы.");
            if (file.Size > MaxVideoSize) throw new ValidationException("file", "Видео больше 200 МБ.");
            return;
        }
        if (!isImage && !isPdf) throw new ValidationException("file", "Допускаются изображения или PDF.");
        if (file.Size > MaxImageSize) throw new ValidationException("file", "Файл больше 15 МБ.");
    }

    private static void ValidatePledgor(PledgorDto? p)
    {
        new Validator()
            .Required(p?.FullName, "pledgor.fullName", "Укажите ФИО залогодателя.")
            .MaxLength(p?.FullName, 200, "pledgor.fullName")
            .Required(p?.Phone, "pledgor.phone", "Укажите телефон залогодателя.")
            .Phone(p?.Phone, "pledgor.phone")
            .ThrowIfInvalid();
    }

    private async Task<CollateralCase> LoadForReadAsync(Guid id, CancellationToken ct)
    {
        var entity = await cases.GetAsync(id, ct) ?? throw new NotFoundException("Залоговое дело", id);
        if (currentUser.Role == UserRole.CreditExpert && entity.CreditExpertId != currentUser.UserId)
            throw new ForbiddenException("Это дело закреплено за другим кредитным экспертом.");
        return entity;
    }

    private async Task<CollateralCase> LoadForEditAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.CreditExpert, UserRole.Admin);
        var entity = await LoadForReadAsync(id, ct);
        entity.EnsureEditable();
        return entity;
    }

    private void EnsureRole(params UserRole[] roles)
    {
        if (!roles.Contains(currentUser.Role)) throw new ForbiddenException();
    }

    private void Touch(CollateralCase entity)
    {
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = currentUser.UserId;
    }
}
