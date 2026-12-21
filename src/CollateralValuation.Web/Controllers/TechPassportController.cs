using CollateralValuation.Application.Dtos;
using CollateralValuation.Application.Services.TechPassport;
using CollateralValuation.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CollateralValuation.Web.Controllers;

/// <summary>multipart/form-data для распознавания техпаспорта.</summary>
public class TechPassportRecognizeForm
{
    /// <summary>Лицевая сторона техпаспорта (фото или PDF). Обязательно.</summary>
    public IFormFile Front { get; set; } = null!;

    /// <summary>Оборотная сторона (необязательно).</summary>
    public IFormFile? Back { get; set; }

    /// <summary>Сохранить файлы в дело как TechPassportFront / TechPassportBack (по умолчанию — да).</summary>
    public bool SaveFiles { get; set; } = true;
}

/// <summary>multipart/form-data для распознавания без дела.</summary>
public class TechPassportStandaloneForm
{
    public IFormFile Front { get; set; } = null!;
    public IFormFile? Back { get; set; }
}

/// <summary>
/// Автоматическое распознавание техпаспорта (кнопка «Автоматическое распознавание» в форме авто).
/// Возвращает предзаполнение полей; данные авто сохраняются как обычно — PUT /api/cases/{id}/vehicle.
/// </summary>
[ApiController]
[Authorize]
public class TechPassportController(TechPassportService service) : ControllerBase
{
    /// <summary>Включено ли распознавание (показывать ли кнопку на фронте).</summary>
    [HttpGet("api/tech-passport/status")]
    public TechPassportOcrStatusDto Status() => service.GetStatus();

    /// <summary>
    /// Загрузить фото техпаспорта в дело и сразу распознать (multipart/form-data: front, back, saveFiles).
    /// </summary>
    [HttpPost("api/cases/{id:guid}/tech-passport/recognize")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(40 * 1024 * 1024)]
    public async Task<TechPassportRecognitionDto> RecognizeForCase(Guid id, [FromForm] TechPassportRecognizeForm form, CancellationToken ct)
    {
        var front = await ReadAsync(form.Front, "front", ct);
        var back = form.Back is { Length: > 0 } ? await ReadAsync(form.Back, "back", ct) : null;
        return await service.RecognizeForCaseAsync(id, new RecognizeTechPassportRequest(front, back, form.SaveFiles), ct);
    }

    /// <summary>Распознать техпаспорт, который уже загружен в дело через POST /api/cases/{id}/files.</summary>
    [HttpPost("api/cases/{id:guid}/tech-passport/recognize-uploaded")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Appraiser},{Roles.Head},{Roles.Admin}")]
    public Task<TechPassportRecognitionDto> RecognizeUploaded(Guid id, CancellationToken ct) =>
        service.RecognizeUploadedAsync(id, ct);

    /// <summary>Распознать без привязки к делу — файлы нигде не сохраняются.</summary>
    [HttpPost("api/tech-passport/recognize")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Appraiser},{Roles.Admin}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(40 * 1024 * 1024)]
    public async Task<TechPassportRecognitionDto> RecognizeStandalone([FromForm] TechPassportStandaloneForm form, CancellationToken ct)
    {
        var front = await ReadAsync(form.Front, "front", ct);
        var back = form.Back is { Length: > 0 } ? await ReadAsync(form.Back, "back", ct) : null;
        return await service.RecognizeStandaloneAsync(front, back, ct);
    }

    private static async Task<TechPassportFile> ReadAsync(IFormFile? file, string field, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new Application.Common.ValidationException(field, "Прикрепите файл.");
        if (file.Length > TechPassportService.MaxFileSize)
            throw new Application.Common.ValidationException(field, "Файл больше 15 МБ.");

        using var ms = new MemoryStream((int)file.Length);
        await using (var stream = file.OpenReadStream())
            await stream.CopyToAsync(ms, ct);

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) || file.ContentType == "application/octet-stream"
            ? GuessContentType(file.FileName)
            : file.ContentType;
        return new TechPassportFile(ms.ToArray(), Path.GetFileName(file.FileName), contentType);
    }

    private static string GuessContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".tif" or ".tiff" => "image/tiff",
        ".pdf" => "application/pdf",
        _ => "application/octet-stream"
    };
}
