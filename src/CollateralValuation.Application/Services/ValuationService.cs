using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Domain.Services;

namespace CollateralValuation.Application.Services;

/// <summary>Оценка автомобиля — шаги 1–7 алгоритма, согласование, передача в Colvir.</summary>
public class ValuationService(
    IValuationRepository valuations,
    ICollateralCaseRepository cases,
    IReferenceRepository references,
    IAttachmentRepository attachments,
    IReminderRepository reminders,
    IUserRepository users,
    IFileStorage storage,
    IExchangeRateProvider rateProvider,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IUnitOfWork uow)
{
    private static readonly ValuationStatus[] ActiveStatuses =
    {
        ValuationStatus.Draft, ValuationStatus.Calculated, ValuationStatus.Blocked,
        ValuationStatus.PendingApproval, ValuationStatus.Approved, ValuationStatus.Returned
    };

    // ---------------- чтение ----------------

    public async Task<PagedResult<ValuationListItemDto>> SearchAsync(ValuationFilter filter, CancellationToken ct)
    {
        if (currentUser.Role == UserRole.CreditExpert) throw new ForbiddenException();
        var page = await valuations.SearchAsync(filter, ct);
        return new PagedResult<ValuationListItemDto>(page.Items.Select(v => v.ToListItem()).ToList(), page.Total, page.Page, page.PageSize);
    }

    public async Task<ValuationDto> GetAsync(Guid id, CancellationToken ct) => (await LoadForReadAsync(id, ct)).ToDto();

    // ---------------- создание ----------------

    public async Task<ValuationDto> CreateAsync(CreateValuationRequest request, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser);

        var @case = await cases.GetAsync(request.CaseId, ct) ?? throw new NotFoundException("Залоговое дело", request.CaseId);
        if (@case.Kind != CollateralKind.Movable || @case.Vehicle is null)
            throw new DomainException("Модуль оценивает только движимые залоги (транспорт). Недвижимость — отдельный модуль.");
        if (@case.Status is not (CaseStatus.InspectionCompleted or CaseStatus.Pledged))
            throw new DomainException("Оценку можно начать только после завершения осмотра.");

        var existing = await valuations.ListByCaseAsync(@case.Id, ct);
        if (existing.Any(v => ActiveStatuses.Contains(v.Status)))
            throw new DomainException("По делу уже есть незавершённая оценка.");

        var settings = await GetSettingsAsync(ct);
        var date = request.ValuationDate ?? AppClock.Today;
        var city = string.IsNullOrWhiteSpace(request.City) ? @case.Branch.City : request.City.Trim();
        var year = DateTime.UtcNow.Year;
        var number = $"ОЦ-{year}-{await valuations.CountCreatedInYearAsync(year, ct) + 1:D5}";

        var appraiser = await users.GetAsync(currentUser.UserId, ct) ?? throw new NotFoundException("Сотрудник", currentUser.UserId);
        var valuation = new VehicleValuation(@case.Id, number, appraiser.Id, date, city, @case.Status == CaseStatus.Pledged)
        {
            CollateralCase = @case,
            Appraiser = appraiser,
            CreatedBy = currentUser.UserId
        };
        valuation.SetHeader(date, city, settings.DefaultRoundingStep);

        // Базовый коэффициент из таблицы подставляем сразу (если он есть).
        var suggestion = CoefficientResolver.Suggest(@case.Vehicle, date, await references.GetCoefficientRulesAsync(ct), settings);
        if (suggestion.BaseCoefficient is not null)
            valuation.SetCoefficient(CoefficientResolver.Decide(suggestion, null, null, null));

        valuations.Add(valuation);
        audit.Log("ValuationCreated", nameof(VehicleValuation), valuation.Id, new { valuation.Number, CaseNumber = @case.Number });
        await uow.SaveChangesAsync(ct);
        return valuation.ToDto();
    }

    // ---------------- шаг 1: шапка и курс НБТ ----------------

    public async Task<ValuationDto> UpdateHeaderAsync(Guid id, UpdateValuationHeaderRequest request, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        if (request.ValuationDate > AppClock.Today) throw new ValidationException("valuationDate", "Дата оценки не может быть в будущем.");
        v.SetHeader(request.ValuationDate, request.City, request.RoundingStep ?? v.RoundingStep);
        await SaveAsync(v, "ValuationHeaderUpdated", request, ct);
        return v.ToDto();
    }

    public async Task<ValuationDto> SetUsdRateAsync(Guid id, SetUsdRateRequest request, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        v.SetUsdRate(request.Rate, RateSource.Manual);
        await SaveAsync(v, "UsdRateSetManually", request, ct);
        return v.ToDto();
    }

    public async Task<ValuationDto> FetchNbtRateAsync(Guid id, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        var rate = await rateProvider.GetUsdRateAsync(v.ValuationDate, ct)
                   ?? throw new DomainException("Не удалось получить курс с nbt.tj — введите курс вручную.");
        v.SetUsdRate(rate, RateSource.Nbt);
        await SaveAsync(v, "UsdRateFetched", new { rate, v.ValuationDate }, ct);
        return v.ToDto();
    }

    // ---------------- шаг 2: аналоги ----------------

    public async Task<ValuationDto> SetAnalogsAsync(Guid id, SetAnalogsRequest request, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        var rules = await references.GetAdjustmentRulesAsync(ct);
        var settings = await GetSettingsAsync(ct);
        var vehicle = v.CollateralCase.Vehicle!;

        var validator = new Validator();
        validator.Must(request.Analogs.Count <= VehicleValuation.MaxAnalogs, "analogs", $"Не более {VehicleValuation.MaxAnalogs} аналогов.");
        for (var i = 0; i < request.Analogs.Count; i++)
        {
            var a = request.Analogs[i];
            var p = $"analogs[{i}]";
            validator.Url(a.Url, $"{p}.url")
                .Required(a.Brand, $"{p}.brand").Required(a.Model, $"{p}.model")
                .Range(a.Year, 1950, DateTime.UtcNow.Year + 1, $"{p}.year")
                .Range(a.Mileage, 0, 5_000_000, $"{p}.mileage")
                .Must(a.PriceTjs > 0, $"{p}.priceTjs", "Цена должна быть больше нуля.");
            if (a.Adjustments is not null) ValidateAdjustments(validator, a.Adjustments, rules, $"{p}.adjustments");
        }
        validator.ThrowIfInvalid();

        var result = new List<ValuationAnalog>();
        foreach (var dto in request.Analogs)
        {
            var analog = dto.Id is { } existingId ? v.Analogs.FirstOrDefault(x => x.Id == existingId) : null;
            var isNew = analog is null;
            analog ??= new ValuationAnalog { ValuationId = v.Id };

            analog.Url = dto.Url.Trim();
            analog.Brand = dto.Brand.Trim();
            analog.Model = dto.Model.Trim();
            analog.Year = dto.Year;
            analog.EngineVolumeCc = dto.EngineVolumeCc;
            analog.FuelType = dto.FuelType;
            analog.Mileage = dto.Mileage;
            analog.Condition = dto.Condition;
            analog.PriceTjs = dto.PriceTjs;

            if (dto.Adjustments is not null)
                analog.Adjustments = dto.Adjustments.ToDomain();
            else if (isNew)   // новому аналогу без корректировок — типовые значения
                analog.Adjustments = AdjustmentSuggester.Suggest(vehicle, analog, settings, rules).Adjustments;

            result.Add(analog);
        }

        // Удалённые аналоги — вместе с их фото/скриншотами.
        var keptIds = result.Select(a => a.Id).ToHashSet();
        foreach (var removed in v.Analogs.Where(a => !keptIds.Contains(a.Id)).ToList())
            await RemoveAttachmentsAsync(v, v.Attachments.Where(x => x.AnalogId == removed.Id).ToList(), ct);

        v.ReplaceAnalogs(result);
        await SaveAsync(v, "AnalogsSaved", new { Count = result.Count }, ct);
        return v.ToDto();
    }

    // ---------------- шаг 3: корректировки ----------------

    public async Task<IReadOnlyList<AnalogSuggestionDto>> SuggestAdjustmentsAsync(Guid id, bool apply, CancellationToken ct)
    {
        var v = apply ? await LoadForEditAsync(id, ct) : await LoadForReadAsync(id, ct);
        var rules = await references.GetAdjustmentRulesAsync(ct);
        var settings = await GetSettingsAsync(ct);
        var vehicle = v.CollateralCase.Vehicle!;

        var list = new List<AnalogSuggestionDto>();
        foreach (var analog in v.Analogs.OrderBy(a => a.Order))
        {
            var s = AdjustmentSuggester.Suggest(vehicle, analog, settings, rules);
            list.Add(new AnalogSuggestionDto(analog.Id, analog.Order, s.Adjustments.ToDto(), s.Notes));
            if (apply) v.SetAdjustments(analog.Id, s.Adjustments);
        }

        if (apply) await SaveAsync(v, "AdjustmentsSuggestedApplied", null, ct);
        return list;
    }

    public async Task<ValuationDto> SetAdjustmentsAsync(Guid id, Guid analogId, AdjustmentsDto dto, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        var validator = new Validator();
        ValidateAdjustments(validator, dto, await references.GetAdjustmentRulesAsync(ct), "adjustments");
        validator.ThrowIfInvalid();
        v.SetAdjustments(analogId, dto.ToDomain());
        await SaveAsync(v, "AdjustmentsSet", new { analogId, dto }, ct);
        return v.ToDto();
    }

    // ---------------- стоп-факторы ----------------

    public async Task<ValuationDto> SetStopFactorsAsync(Guid id, StopFactorsDto dto, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        v.SetStopFactors(dto.ToDomain());
        await SaveAsync(v, "StopFactorsSet", dto, ct);
        return v.ToDto();
    }

    // ---------------- шаг 5: коэффициент ----------------

    public async Task<CoefficientSuggestionDto> GetCoefficientSuggestionAsync(Guid id, CancellationToken ct)
    {
        var v = await LoadForReadAsync(id, ct);
        var vehicle = v.CollateralCase.Vehicle!;
        var s = await SuggestCoefficientAsync(v, ct);
        return new CoefficientSuggestionDto(s.VehicleAge, s.AgeBucket, vehicle.Category, s.CountryGroupUsed, s.BaseCoefficient,
            s.ManualRequired, s.ManualMin, s.ManualMax, s.Explanation);
    }

    public async Task<ValuationDto> SetCoefficientAsync(Guid id, SetCoefficientRequest request, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        var suggestion = await SuggestCoefficientAsync(v, ct);
        var decision = CoefficientResolver.Decide(suggestion, request.Coefficient, request.Justification, request.Factors?.ToList());
        v.SetCoefficient(decision);
        await SaveAsync(v, "CoefficientSet", decision, ct);
        return v.ToDto();
    }

    // ---------------- шаги 4, 6, 7: расчёт ----------------

    public async Task<ValuationDto> CalculateAsync(Guid id, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);

        if (v.Coefficient is null)
        {
            var suggestion = await SuggestCoefficientAsync(v, ct);
            if (suggestion.BaseCoefficient is not null)
                v.SetCoefficient(CoefficientResolver.Decide(suggestion, null, null, null));
        }

        v.Calculate(v.CollateralCase.Vehicle!);
        await SaveAsync(v, v.Status == ValuationStatus.Blocked ? "ValuationBlocked" : "ValuationCalculated",
            new { v.Status, v.FairValueTjs, v.CollateralValueTjs, v.BlockReasons }, ct);
        return v.ToDto();
    }

    // ---------------- согласование ----------------

    public async Task<ValuationDto> SubmitAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser);
        var v = await LoadAsync(id, ct);
        if (v.Attachments.All(a => a.Kind != AttachmentKind.NbtRateScreenshot) && v.RateSource == RateSource.Manual)
            throw new DomainException("Курс введён вручную — приложите скриншот курса НБТ.");
        v.Submit(currentUser.UserId);
        await SaveAsync(v, "ValuationSubmitted", null, ct);
        return v.ToDto();
    }

    public async Task<ValuationDto> ApproveAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Head);
        var v = await LoadAsync(id, ct);
        v.Approve(currentUser.UserId);
        await SaveAsync(v, "ValuationApproved", null, ct);
        return (await LoadAsync(id, ct)).ToDto();
    }

    public async Task<ValuationDto> ReturnAsync(Guid id, ReturnValuationRequest request, CancellationToken ct)
    {
        EnsureRole(UserRole.Head);
        var v = await LoadAsync(id, ct);
        v.Return(currentUser.UserId, request.Comment);
        await SaveAsync(v, "ValuationReturned", request, ct);
        return v.ToDto();
    }

    public async Task<ValuationDto> ConfirmPledgorConsentAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser, UserRole.CreditExpert);
        var v = await LoadForReadAsync(id, ct);
        v.ConfirmPledgorConsent();
        await SaveAsync(v, "PledgorConsentConfirmed", null, ct);
        return v.ToDto();
    }

    public async Task<ValuationDto> RegisterPledgeAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser, UserRole.Head);
        var v = await LoadAsync(id, ct);
        v.EnsureCanRegisterPledge();

        var c = v.CollateralCase;
        v.MarkPledgeRegistered();
        c.RegisterPledgedValue(v.ValuationDate, v.CollateralValueTjs!.Value);

        foreach (var reminder in await reminders.ListOpenByCaseAsync(c.Id, ct))
        {
            reminder.IsResolved = true;
            reminder.ResolvedAt = DateTime.UtcNow;
        }

        await SaveAsync(v, "PledgeRegistered", new { v.CollateralValueTjs }, ct);
        return v.ToDto();
    }

    // ---------------- файлы оценки ----------------

    public async Task<AttachmentDto> UploadAsync(Guid id, UploadFileRequest file, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        if (file.Kind is not (AttachmentKind.AnalogPhoto or AttachmentKind.AnalogScreenshot or AttachmentKind.NbtRateScreenshot or AttachmentKind.Other))
            throw new ValidationException("kind", "Для оценки допускаются: фото аналога, скриншот объявления, скриншот курса НБТ, прочее.");
        if (file.Kind is AttachmentKind.AnalogPhoto or AttachmentKind.AnalogScreenshot)
        {
            if (file.AnalogId is null) throw new ValidationException("analogId", "Укажите аналог.");
            v.GetAnalog(file.AnalogId.Value);
        }
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("file", "Допускаются только изображения.");
        CollateralCaseService.ValidateFile(file);

        if (file.Kind != AttachmentKind.Other)
        {
            var analogId = file.Kind == AttachmentKind.NbtRateScreenshot ? null : file.AnalogId;
            await RemoveAttachmentsAsync(v, v.Attachments.Where(a => a.Kind == file.Kind && a.AnalogId == analogId).ToList(), ct);
        }

        var path = await storage.SaveAsync(file.Content, file.FileName, $"valuations/{v.Id}", ct);
        var attachment = new Attachment
        {
            ValuationId = v.Id,
            AnalogId = file.Kind == AttachmentKind.NbtRateScreenshot ? null : file.AnalogId,
            Kind = file.Kind,
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Size = file.Size,
            StoragePath = path,
            UploadedBy = currentUser.UserId
        };
        attachments.Add(attachment);
        v.Attachments.Add(attachment);
        await SaveAsync(v, "ValuationFileUploaded", new { file.Kind, file.FileName }, ct);
        return attachment.ToDto();
    }

    public async Task DeleteAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var v = await LoadForEditAsync(id, ct);
        var attachment = v.Attachments.FirstOrDefault(a => a.Id == attachmentId) ?? throw new NotFoundException("Файл", attachmentId);
        await RemoveAttachmentsAsync(v, new List<Attachment> { attachment }, ct);
        await SaveAsync(v, "ValuationFileDeleted", new { attachment.Kind, attachment.FileName }, ct);
    }

    // ---------------- helpers ----------------

    private static void ValidateAdjustments(Validator validator, AdjustmentsDto dto, IReadOnlyCollection<AdjustmentRule> rules, string prefix)
    {
        foreach (var (type, value) in dto.ToDomain().InOrder())
        {
            var rule = rules.FirstOrDefault(r => r.Type == type);
            var min = rule?.MinPercent ?? -10;
            var max = rule?.MaxPercent ?? 10;
            if (value < min || value > max)
                validator.Add($"{prefix}.{type}", $"{EnumTitles.Title(type)}: допустимо от {min}% до {max}%.");
        }
    }

    private async Task<CoefficientSuggestion> SuggestCoefficientAsync(VehicleValuation v, CancellationToken ct) =>
        CoefficientResolver.Suggest(v.CollateralCase.Vehicle!, v.ValuationDate,
            await references.GetCoefficientRulesAsync(ct), await GetSettingsAsync(ct));

    private async Task<ValuationSettings> GetSettingsAsync(CancellationToken ct) =>
        await references.GetSettingsAsync(ct) ?? new ValuationSettings();

    private async Task RemoveAttachmentsAsync(VehicleValuation v, List<Attachment> list, CancellationToken ct)
    {
        foreach (var a in list)
        {
            v.Attachments.Remove(a);
            attachments.Remove(a);
            await storage.DeleteAsync(a.StoragePath, ct);
        }
    }

    private async Task<VehicleValuation> LoadAsync(Guid id, CancellationToken ct) =>
        await valuations.GetAsync(id, ct) ?? throw new NotFoundException("Оценка", id);

    private async Task<VehicleValuation> LoadForReadAsync(Guid id, CancellationToken ct)
    {
        var v = await LoadAsync(id, ct);
        if (currentUser.Role == UserRole.CreditExpert && v.CollateralCase.CreditExpertId != currentUser.UserId)
            throw new ForbiddenException();
        return v;
    }

    /// <summary>Редактирует только оценщик (МБГ), который ведёт оценку.</summary>
    private async Task<VehicleValuation> LoadForEditAsync(Guid id, CancellationToken ct)
    {
        EnsureRole(UserRole.Appraiser);
        var v = await LoadAsync(id, ct);
        if (v.AppraiserId != currentUser.UserId)
            throw new ForbiddenException("Оценку ведёт другой оценщик.");
        return v;
    }

    private void EnsureRole(params UserRole[] roles)
    {
        if (!roles.Contains(currentUser.Role)) throw new ForbiddenException();
    }

    private async Task SaveAsync(VehicleValuation v, string action, object? details, CancellationToken ct)
    {
        v.UpdatedAt = DateTime.UtcNow;
        v.UpdatedBy = currentUser.UserId;
        audit.Log(action, nameof(VehicleValuation), v.Id, details);
        await uow.SaveChangesAsync(ct);
    }
}
