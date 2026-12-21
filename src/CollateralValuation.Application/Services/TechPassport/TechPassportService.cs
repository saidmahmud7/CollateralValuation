using System.Globalization;
using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Services.TechPassport;

/// <summary>
/// Автоматическое распознавание техпаспорта авто (кнопка «Автоматическое распознавание» на фронте).
/// Сервис ничего не пишет в данные авто: он возвращает предзаполнение, эксперт проверяет поля
/// и сохраняет их обычным PUT /api/cases/{id}/vehicle.
/// </summary>
public class TechPassportService(
    ICollateralCaseRepository cases,
    IReferenceRepository references,
    IFileStorage storage,
    ITechPassportOcr ocr,
    CollateralCaseService caseService,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IUnitOfWork uow)
{
    public const long MaxFileSize = CollateralCaseService.MaxImageSize;   // 15 МБ

    public static readonly string[] SupportedContentTypes =
        ["image/jpeg", "image/png", "image/webp", "image/bmp", "image/tiff", "image/gif", "application/pdf"];

    public TechPassportOcrStatusDto GetStatus() =>
        new(ocr.IsConfigured, ocr.Provider, SupportedContentTypes, MaxFileSize);

    /// <summary>
    /// Распознать файлы, присланные с фронта, в контексте дела.
    /// При <c>SaveFiles = true</c> файлы сохраняются в дело как «Техпаспорт — лицевая / оборотная сторона»
    /// (заменяют прежние), так что второй раз загружать их не нужно.
    /// </summary>
    public async Task<TechPassportRecognitionDto> RecognizeForCaseAsync(Guid caseId, RecognizeTechPassportRequest request, CancellationToken ct)
    {
        EnsureRole(UserRole.CreditExpert, UserRole.Admin);
        var entity = await LoadCaseAsync(caseId, ct);
        if (entity.Kind != CollateralKind.Movable)
            throw new DomainException("Распознавание техпаспорта доступно только для движимого залога (авто).");
        if (request.SaveFiles) entity.EnsureEditable();

        ValidateFile(request.Front, "front");
        if (request.Back is not null) ValidateFile(request.Back, "back");
        EnsureConfigured();

        // Сначала OCR: если Google недоступен, файлы в деле не меняем.
        var (front, back) = await RunOcrAsync(request.Front, request.Back, ct);

        var saved = new List<AttachmentDto>();
        if (request.SaveFiles)
        {
            saved.Add(await SaveAsync(caseId, request.Front, AttachmentKind.TechPassportFront, ct));
            if (request.Back is not null)
                saved.Add(await SaveAsync(caseId, request.Back, AttachmentKind.TechPassportBack, ct));
        }

        var result = await BuildResultAsync(front, back, entity, saved, ct);
        await LogAsync(entity.Id, "TechPassportRecognized", result, ct);
        return result;
    }

    /// <summary>Распознать техпаспорт, уже загруженный в дело (вложения TechPassportFront / TechPassportBack).</summary>
    public async Task<TechPassportRecognitionDto> RecognizeUploadedAsync(Guid caseId, CancellationToken ct)
    {
        EnsureRole(UserRole.CreditExpert, UserRole.Appraiser, UserRole.Head, UserRole.Admin);
        var entity = await LoadCaseAsync(caseId, ct);
        if (entity.Kind != CollateralKind.Movable)
            throw new DomainException("Распознавание техпаспорта доступно только для движимого залога (авто).");

        var frontAttachment = entity.Attachments
            .Where(a => a.Kind == AttachmentKind.TechPassportFront).MaxBy(a => a.UploadedAt)
            ?? throw new DomainException("В деле нет фото лицевой стороны техпаспорта — загрузите файл с kind = TechPassportFront.");
        var backAttachment = entity.Attachments
            .Where(a => a.Kind == AttachmentKind.TechPassportBack).MaxBy(a => a.UploadedAt);

        EnsureConfigured();
        var frontFile = await ReadAttachmentAsync(frontAttachment, ct);
        var backFile = backAttachment is null ? null : await ReadAttachmentAsync(backAttachment, ct);

        var (front, back) = await RunOcrAsync(frontFile, backFile, ct);
        var result = await BuildResultAsync(front, back, entity, Array.Empty<AttachmentDto>(), ct);
        await LogAsync(entity.Id, "TechPassportRecognizedFromCase", result, ct);
        return result;
    }

    /// <summary>Распознать без привязки к делу (ничего не сохраняется) — например, до создания дела.</summary>
    public async Task<TechPassportRecognitionDto> RecognizeStandaloneAsync(TechPassportFile front, TechPassportFile? back, CancellationToken ct)
    {
        ValidateFile(front, "front");
        if (back is not null) ValidateFile(back, "back");
        EnsureConfigured();

        var (f, b) = await RunOcrAsync(front, back, ct);
        return await BuildResultAsync(f, b, null, Array.Empty<AttachmentDto>(), ct);
    }

    // ------------------------------------------------------------------ core

    private async Task<(OcrResult Front, OcrResult Back)> RunOcrAsync(TechPassportFile front, TechPassportFile? back, CancellationToken ct)
    {
        var frontTask = ocr.RecognizeAsync(new OcrSource(front.Content, front.ContentType, front.FileName), ct);
        var backTask = back is null
            ? Task.FromResult(OcrResult.Empty)
            : ocr.RecognizeAsync(new OcrSource(back.Content, back.ContentType, back.FileName), ct);
        await Task.WhenAll(frontTask, backTask);
        return (frontTask.Result, backTask.Result);
    }

    private async Task<TechPassportRecognitionDto> BuildResultAsync(
        OcrResult front, OcrResult back, CollateralCase? entity, IReadOnlyList<AttachmentDto> saved, CancellationToken ct)
    {
        var brands = await references.GetBrandsAsync(ct);
        var rows = front.Rows.Concat(back.Rows).ToList();
        var rawText = string.Join("\n", new[] { front.Text, back.Text }.Where(t => !string.IsNullOrWhiteSpace(t)));

        var parsed = TechPassportParser.Parse(rows, rawText, brands.Select(b => b.Name).ToList(), DateTime.UtcNow.Year);
        var warnings = new List<string>();

        if (front.IsEmpty && back.IsEmpty)
            warnings.Add("Текст на изображении не распознан. Переснимите техпаспорт: ровно, без бликов, при хорошем освещении.");

        // --- значения
        var brandName = parsed.Get(TechPassportField.Brand);
        var brand = brandName is null ? null
            : brands.FirstOrDefault(b => string.Equals(b.Name, brandName, StringComparison.OrdinalIgnoreCase));
        if (brandName is not null && brand is null)
            warnings.Add($"Марки «{brandName}» нет в справочнике — выберите страну производителя (countryGroup) вручную.");

        var year = int.TryParse(parsed.Get(TechPassportField.Year), NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ? y : (int?)null;
        var engine = int.TryParse(parsed.Get(TechPassportField.EngineVolumeCc), NumberStyles.Integer, CultureInfo.InvariantCulture, out var e) ? e : (int?)null;
        var fuel = Enum.TryParse<FuelType>(parsed.Get(TechPassportField.FuelType), out var fu) ? fu : (FuelType?)null;
        var category = Enum.TryParse<VehicleCategory>(parsed.Get(TechPassportField.Category), out var ca) ? ca : (VehicleCategory?)null;
        var techVin = parsed.Get(TechPassportField.Vin);
        var plate = parsed.Get(TechPassportField.PlateNumber);

        // --- сверки с данными дела
        var existing = entity?.Vehicle;
        if (techVin is not null && techVin.Length != 17 && !techVin.Contains('-'))
            warnings.Add($"VIN «{techVin}» не похож на стандартный (17 символов) — проверьте вручную.");
        if (techVin is not null && techVin.Contains('-'))
            warnings.Add($"Вместо VIN найден номер рамы «{techVin}» (японский образец) — проверьте вручную.");
        if (techVin is not null && !string.IsNullOrWhiteSpace(existing?.Vin) && !SameId(existing.Vin, techVin))
            warnings.Add($"VIN в техпаспорте ({techVin}) не совпадает с VIN в осмотре ({existing.Vin}) — это стоп-фактор, сверьте VIN на кузове.");
        if (techVin is not null && string.IsNullOrWhiteSpace(existing?.Vin))
            warnings.Add("Поле VIN заполнено из техпаспорта — обязательно сверьте его с табличкой VIN на автомобиле.");
        if (plate is not null && !string.IsNullOrWhiteSpace(existing?.PlateNumber) && !SameId(existing.PlateNumber, plate))
            warnings.Add($"Госномер в техпаспорте ({plate}) отличается от указанного в осмотре ({existing.PlateNumber}).");
        var noVehicleData = fuel is null && engine is null && year is null && brandName is null && techVin is null && plate is null;
        if (noVehicleData && !front.IsEmpty)
        {
            // Лицевая сторона нового свидетельства РТ: владелец, адрес, основание регистрации — без данных авто
            var folded = TechPassportParser.Fold(rawText);
            var looksLikeOwnerSide = parsed.Get(TechPassportField.OwnerFullName) is not null ||
                                     folded.Contains("owner") || folded.Contains("address") || folded.Contains("сурога");
            warnings.Add(looksLikeOwnerSide
                ? "Распознана сторона с данными владельца. Марка, модель, VIN, год, объём и госномер указаны на другой стороне " +
                  "техпаспорта — загрузите её (поле back) и повторите распознавание."
                : "Основные поля не найдены — возможно, загружена не та сторона документа или фото нечёткое.");
        }

        var owner = parsed.Get(TechPassportField.OwnerFullName);
        if (owner is not null && entity is not null && !string.IsNullOrWhiteSpace(entity.Pledgor.FullName) && !SamePerson(owner, entity.Pledgor.FullName))
            warnings.Add($"Владелец по техпаспорту («{owner}») может не совпадать с залогодателем («{entity.Pledgor.FullName}») — проверьте.");

        foreach (var (field, value) in parsed.Fields.Where(f => f.Value.Confidence == RecognitionConfidence.Low))
            if (field is not (TechPassportField.OwnerFullName or TechPassportField.EngineNumber or TechPassportField.ChassisNumber or TechPassportField.BodyNumber))
                warnings.Add($"Поле «{FieldTitle(field)}» распознано с низкой уверенностью ({value.Value}) — проверьте.");

        var vehicle = new VehiclePrefillDto(
            Category: category,
            Brand: brand?.Name ?? brandName,
            Model: parsed.Get(TechPassportField.Model),
            Year: year,
            FuelType: fuel,
            EngineVolumeCc: fuel == FuelType.Electric ? null : engine,
            Vin: string.IsNullOrWhiteSpace(existing?.Vin) ? techVin : existing.Vin,
            PlateNumber: plate,
            Color: parsed.Get(TechPassportField.Color),
            TechPassportNumber: parsed.Get(TechPassportField.TechPassportNumber),
            TechPassportVin: techVin,
            BodyType: parsed.Get(TechPassportField.BodyType),
            CountryGroup: brand?.CountryGroup);

        var notRecognized = new List<string>();
        void Need(object? v, string name) { if (v is null) notRecognized.Add(name); }
        Need(vehicle.Category, "category");
        Need(vehicle.Brand, "brand");
        Need(vehicle.Model, "model");
        Need(vehicle.Year, "year");
        Need(vehicle.FuelType, "fuelType");
        if (vehicle.FuelType != FuelType.Electric) Need(vehicle.EngineVolumeCc, "engineVolumeCc");
        Need(vehicle.TechPassportVin, "vin");
        Need(vehicle.PlateNumber, "plateNumber");
        Need(vehicle.Color, "color");
        Need(vehicle.TechPassportNumber, "techPassportNumber");
        Need(vehicle.BodyType, "bodyType");
        Need(vehicle.CountryGroup, "countryGroup");

        var fields = parsed.Fields
            .OrderBy(f => f.Key)
            .Select(f => new RecognizedFieldDto(f.Key, f.Value.Value, f.Value.Confidence, f.Value.Source))
            .ToList();

        var formFields = new[]
        {
            TechPassportField.PlateNumber, TechPassportField.Vin, TechPassportField.Brand, TechPassportField.Model,
            TechPassportField.Year, TechPassportField.Color, TechPassportField.EngineVolumeCc, TechPassportField.FuelType,
            TechPassportField.Category, TechPassportField.BodyType, TechPassportField.TechPassportNumber
        };

        return new TechPassportRecognitionDto(
            Success: parsed.Fields.Keys.Any(k => formFields.Contains(k) && k != TechPassportField.TechPassportNumber),
            Vehicle: vehicle,
            Fields: fields,
            OwnerFullName: owner,
            EngineNumber: parsed.Get(TechPassportField.EngineNumber),
            ChassisNumber: parsed.Get(TechPassportField.ChassisNumber),
            BodyNumber: parsed.Get(TechPassportField.BodyNumber),
            NotRecognized: notRecognized,
            Warnings: warnings.Distinct().ToList(),
            SavedFiles: saved,
            RawText: rawText);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<AttachmentDto> SaveAsync(Guid caseId, TechPassportFile file, AttachmentKind kind, CancellationToken ct)
    {
        await using var stream = new MemoryStream(file.Content, writable: false);
        return await caseService.UploadAsync(caseId,
            new UploadFileRequest(stream, file.FileName, file.ContentType, file.Content.LongLength, kind, null, null), ct);
    }

    private async Task<TechPassportFile> ReadAttachmentAsync(Attachment attachment, CancellationToken ct)
    {
        await using var stream = await storage.OpenReadAsync(attachment.StoragePath, ct);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);
        return new TechPassportFile(ms.ToArray(), attachment.FileName, attachment.ContentType);
    }

    private async Task<CollateralCase> LoadCaseAsync(Guid id, CancellationToken ct)
    {
        var entity = await cases.GetAsync(id, ct) ?? throw new NotFoundException("Залоговое дело", id);
        if (currentUser.Role == UserRole.CreditExpert && entity.CreditExpertId != currentUser.UserId)
            throw new ForbiddenException("Это дело закреплено за другим кредитным экспертом.");
        return entity;
    }

    private async Task LogAsync(Guid caseId, string action, TechPassportRecognitionDto result, CancellationToken ct)
    {
        audit.Log(action, nameof(CollateralCase), caseId, new
        {
            recognized = result.Fields.Select(f => f.Field.ToString()).ToArray(),
            result.NotRecognized,
            warnings = result.Warnings.Count
        });
        await uow.SaveChangesAsync(ct);
    }

    private static void ValidateFile(TechPassportFile file, string field)
    {
        if (file.Content.Length == 0) throw new ValidationException(field, "Пустой файл.");
        if (file.Content.LongLength > MaxFileSize) throw new ValidationException(field, "Файл больше 15 МБ.");
        var type = file.ContentType.ToLowerInvariant();
        if (!type.StartsWith("image/") && type != "application/pdf")
            throw new ValidationException(field, "Допускаются фото (JPEG, PNG, WEBP, BMP, TIFF) или PDF.");
        if (type.Contains("heic") || type.Contains("heif"))
            throw new ValidationException(field, "Формат HEIC не поддерживается распознаванием — сохраните фото в JPEG.");
    }

    private void EnsureConfigured()
    {
        if (!ocr.IsConfigured)
            throw new ServiceUnavailableException($"Автоматическое распознавание не настроено ({ocr.Provider}). Проверьте раздел Ocr / Tesseract / GoogleVision в appsettings.");
    }

    private void EnsureRole(params UserRole[] roles)
    {
        if (!roles.Contains(currentUser.Role)) throw new ForbiddenException();
    }

    private static bool SameId(string a, string b) =>
        string.Equals(Compact(a), Compact(b), StringComparison.OrdinalIgnoreCase);

    private static string Compact(string s) =>
        TechPassportParser.ToLatinLookalike(new string(s.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()));

    /// <summary>Мягкая сверка ФИО: совпадает хотя бы фамилия (первое слово), без учёта регистра и таджикских букв.</summary>
    private static bool SamePerson(string a, string b)
    {
        static string First(string s) => TechPassportParser.Fold(s.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
        var fa = First(a);
        var fb = First(b);
        if (fa.Length < 3 || fb.Length < 3) return true;
        // окончания фамилий: Рахимов / Рахимова / Рахимзода
        var len = Math.Min(Math.Min(fa.Length, fb.Length), 5);
        return fa[..len] == fb[..len];
    }

    private static string FieldTitle(TechPassportField f) => f switch
    {
        TechPassportField.PlateNumber => "Госномер",
        TechPassportField.Vin => "VIN",
        TechPassportField.Brand => "Марка",
        TechPassportField.Model => "Модель",
        TechPassportField.Year => "Год выпуска",
        TechPassportField.Color => "Цвет",
        TechPassportField.EngineVolumeCc => "Объём двигателя",
        TechPassportField.FuelType => "Вид топлива",
        TechPassportField.Category => "Категория ТС",
        TechPassportField.BodyType => "Тип кузова",
        TechPassportField.TechPassportNumber => "Серия и номер техпаспорта",
        _ => f.ToString()
    };
}