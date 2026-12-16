using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Application.Services;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CollateralValuation.Web.Controllers;

public class UploadForm
{
    public IFormFile File { get; set; } = null!;
    public AttachmentKind Kind { get; set; }
    public TitleDocumentType? TitleDocumentType { get; set; }
    public Guid? AnalogId { get; set; }

    public UploadFileRequest ToRequest(Stream stream) => new(
        stream, File.FileName, string.IsNullOrWhiteSpace(File.ContentType) ? "application/octet-stream" : File.ContentType,
        File.Length, Kind, TitleDocumentType, AnalogId);
}

/// <summary>Залоговые дела — данные осмотра (подразделение, эксперт, залогодатель, залог, фото/видео).</summary>
[ApiController]
[Route("api/cases")]
[Authorize]
public class CasesController(CollateralCaseService cases) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CaseListItemDto>> Search(
        [FromQuery] string? search, [FromQuery] CaseStatus? status, [FromQuery] CollateralKind? kind,
        [FromQuery] Guid? branchId, [FromQuery] Guid? creditExpertId, [FromQuery] bool? isProblemLoan,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        cases.SearchAsync(new CaseFilter(search, status, kind, branchId, creditExpertId, isProblemLoan, new PageQuery(page, pageSize)), ct);

    [HttpGet("{id:guid}")]
    public Task<CaseDetailsDto> Get(Guid id, CancellationToken ct) => cases.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public async Task<ActionResult<CaseDetailsDto>> Create(CreateCaseRequest request, CancellationToken ct)
    {
        var result = await cases.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public Task<CaseDetailsDto> Update(Guid id, UpdateCaseRequest request, CancellationToken ct) => cases.UpdateAsync(id, request, ct);

    /// <summary>Движимый залог: данные транспорта.</summary>
    [HttpPut("{id:guid}/vehicle")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public Task<CaseDetailsDto> SetVehicle(Guid id, VehicleDto request, CancellationToken ct) => cases.SetVehicleAsync(id, request, ct);

    /// <summary>Недвижимый залог: квартира / хавли / объект.</summary>
    [HttpPut("{id:guid}/real-estate")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public Task<CaseDetailsDto> SetRealEstate(Guid id, RealEstateDto request, CancellationToken ct) => cases.SetRealEstateAsync(id, request, ct);

    /// <summary>Загрузка фото / видео / скана (multipart/form-data: file, kind, titleDocumentType).</summary>
    [HttpPost("{id:guid}/files")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    [RequestSizeLimit(210 * 1024 * 1024)]
    public async Task<AttachmentDto> Upload(Guid id, [FromForm] UploadForm form, CancellationToken ct)
    {
        await using var stream = form.File.OpenReadStream();
        return await cases.UploadAsync(id, form.ToRequest(stream), ct);
    }

    [HttpDelete("{id:guid}/files/{fileId:guid}")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public async Task<IActionResult> DeleteFile(Guid id, Guid fileId, CancellationToken ct)
    {
        await cases.DeleteAttachmentAsync(id, fileId, ct);
        return NoContent();
    }

    /// <summary>Завершить осмотр (проверяет, что все данные и фото на месте).</summary>
    [HttpPost("{id:guid}/complete-inspection")]
    [Authorize(Roles = $"{Roles.CreditExpert},{Roles.Admin}")]
    public Task<CaseDetailsDto> CompleteInspection(Guid id, CancellationToken ct) => cases.CompleteInspectionAsync(id, ct);

    /// <summary>Вернуть осмотр кредитному эксперту на исправление.</summary>
    [HttpPost("{id:guid}/reopen")]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.Head},{Roles.Admin}")]
    public Task<CaseDetailsDto> Reopen(Guid id, CancellationToken ct) => cases.ReopenInspectionAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.Head}")]
    public Task<CaseDetailsDto> Reject(Guid id, RejectCaseRequest request, CancellationToken ct) => cases.RejectAsync(id, request, ct);

    /// <summary>Пометить кредит как проблемный (переоценка каждые 3 месяца).</summary>
    [HttpPut("{id:guid}/problem-loan")]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.Head},{Roles.RiskManager}")]
    public Task<CaseDetailsDto> SetProblemLoan(Guid id, ProblemLoanRequest request, CancellationToken ct) => cases.SetProblemLoanAsync(id, request, ct);
}

[ApiController]
[Route("api/files")]
[Authorize]
public class FilesController(CollateralCaseService cases) : ControllerBase
{
    /// <summary>Скачать / показать вложение.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await cases.DownloadAsync(id, ct);
        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
    }
}
