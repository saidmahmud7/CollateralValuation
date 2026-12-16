using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Application.Services;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CollateralValuation.Web.Controllers;

/// <summary>
/// Оценка автомобиля. Порядок работы оценщика:
/// создать → курс НБТ → аналоги → корректировки → стоп-факторы → коэффициент → расчёт → на согласование.
/// </summary>
[ApiController]
[Route("api/valuations")]
[Authorize]
public class ValuationsController(ValuationService valuations, DocumentService documents) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.Head},{Roles.RiskManager},{Roles.Admin}")]
    public Task<PagedResult<ValuationListItemDto>> Search(
        [FromQuery] ValuationStatus? status, [FromQuery] Guid? appraiserId, [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        valuations.SearchAsync(new ValuationFilter(status, appraiserId, branchId, from, to, new PageQuery(page, pageSize)), ct);

    [HttpGet("{id:guid}")]
    public Task<ValuationDto> Get(Guid id, CancellationToken ct) => valuations.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Appraiser)]
    public async Task<ActionResult<ValuationDto>> Create(CreateValuationRequest request, CancellationToken ct)
    {
        var result = await valuations.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    /// <summary>Дата оценки, город, шаг округления.</summary>
    [HttpPut("{id:guid}/header")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> UpdateHeader(Guid id, UpdateValuationHeaderRequest request, CancellationToken ct) =>
        valuations.UpdateHeaderAsync(id, request, ct);

    /// <summary>Шаг 1: курс НБТ вручную.</summary>
    [HttpPut("{id:guid}/usd-rate")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> SetUsdRate(Guid id, SetUsdRateRequest request, CancellationToken ct) => valuations.SetUsdRateAsync(id, request, ct);

    /// <summary>Шаг 1: курс НБТ автоматически с nbt.tj на дату оценки.</summary>
    [HttpPost("{id:guid}/usd-rate/fetch")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> FetchUsdRate(Guid id, CancellationToken ct) => valuations.FetchNbtRateAsync(id, ct);

    /// <summary>Шаг 2: список аналогов целиком (2–6 шт.). У существующих передавайте id.</summary>
    [HttpPut("{id:guid}/analogs")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> SetAnalogs(Guid id, SetAnalogsRequest request, CancellationToken ct) => valuations.SetAnalogsAsync(id, request, ct);

    /// <summary>Шаг 3: типовые корректировки (подсказка, без сохранения).</summary>
    [HttpGet("{id:guid}/adjustments/suggestions")]
    public Task<IReadOnlyList<AnalogSuggestionDto>> SuggestAdjustments(Guid id, CancellationToken ct) =>
        valuations.SuggestAdjustmentsAsync(id, apply: false, ct);

    /// <summary>Шаг 3: применить типовые корректировки ко всем аналогам.</summary>
    [HttpPost("{id:guid}/adjustments/apply-suggestions")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<IReadOnlyList<AnalogSuggestionDto>> ApplySuggestions(Guid id, CancellationToken ct) =>
        valuations.SuggestAdjustmentsAsync(id, apply: true, ct);

    /// <summary>Шаг 3: корректировки конкретного аналога (в процентах, −5 = −5%).</summary>
    [HttpPut("{id:guid}/analogs/{analogId:guid}/adjustments")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> SetAdjustments(Guid id, Guid analogId, AdjustmentsDto request, CancellationToken ct) =>
        valuations.SetAdjustmentsAsync(id, analogId, request, ct);

    /// <summary>Стоп-факторы (п. 15 политики).</summary>
    [HttpPut("{id:guid}/stop-factors")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> SetStopFactors(Guid id, StopFactorsDto request, CancellationToken ct) => valuations.SetStopFactorsAsync(id, request, ct);

    /// <summary>Шаг 5: базовый коэффициент по таблице и допустимый диапазон ручной корректировки.</summary>
    [HttpGet("{id:guid}/coefficient/suggestion")]
    public Task<CoefficientSuggestionDto> CoefficientSuggestion(Guid id, CancellationToken ct) =>
        valuations.GetCoefficientSuggestionAsync(id, ct);

    /// <summary>Шаг 5: коэффициент. coefficient = null — взять из таблицы; иначе ручной с обоснованием.</summary>
    [HttpPut("{id:guid}/coefficient")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> SetCoefficient(Guid id, SetCoefficientRequest request, CancellationToken ct) =>
        valuations.SetCoefficientAsync(id, request, ct);

    /// <summary>Шаги 4, 6, 7: расчёт справедливой и залоговой стоимости (или блокировка стоп-фактором).</summary>
    [HttpPost("{id:guid}/calculate")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> Calculate(Guid id, CancellationToken ct) => valuations.CalculateAsync(id, ct);

    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = Roles.Appraiser)]
    public Task<ValuationDto> Submit(Guid id, CancellationToken ct) => valuations.SubmitAsync(id, ct);

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = Roles.Head)]
    public Task<ValuationDto> Approve(Guid id, CancellationToken ct) => valuations.ApproveAsync(id, ct);

    [HttpPost("{id:guid}/return")]
    [Authorize(Roles = Roles.Head)]
    public Task<ValuationDto> Return(Guid id, ReturnValuationRequest request, CancellationToken ct) => valuations.ReturnAsync(id, request, ct);

    /// <summary>Зафиксировать подпись (согласие) залогодателя в акте.</summary>
    [HttpPost("{id:guid}/pledgor-consent")]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.CreditExpert}")]
    public Task<ValuationDto> PledgorConsent(Guid id, CancellationToken ct) => valuations.ConfirmPledgorConsentAsync(id, ct);

    /// <summary>Передать залоговую стоимость в АБС Colvir.</summary>
    /// <summary>Зафиксировать залоговую стоимость и оформить залог (только согласованная оценка с подписью залогодателя).</summary>
    [HttpPost("{id:guid}/register-pledge")]
    [Authorize(Roles = $"{Roles.Appraiser},{Roles.Head}")]
    public Task<ValuationDto> RegisterPledge(Guid id, CancellationToken ct) => valuations.RegisterPledgeAsync(id, ct);

    /// <summary>Фото аналога / скриншот объявления (kind + analogId) или скриншот курса НБТ.</summary>
    [HttpPost("{id:guid}/files")]
    [Authorize(Roles = Roles.Appraiser)]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<AttachmentDto> Upload(Guid id, [FromForm] UploadForm form, CancellationToken ct)
    {
        await using var stream = form.File.OpenReadStream();
        return await valuations.UploadAsync(id, form.ToRequest(stream), ct);
    }

    [HttpDelete("{id:guid}/files/{fileId:guid}")]
    [Authorize(Roles = Roles.Appraiser)]
    public async Task<IActionResult> DeleteFile(Guid id, Guid fileId, CancellationToken ct)
    {
        await valuations.DeleteAttachmentAsync(id, fileId, ct);
        return NoContent();
    }

    /// <summary>«Санади муайянкунии арзиши гарав» (Замимаи №1), .docx</summary>
    [HttpGet("{id:guid}/documents/act")]
    public Task<IActionResult> Act(Guid id, CancellationToken ct) => Document(id, ValuationDocumentType.Act, ct);

    /// <summary>Расчётный лист с формулами (как Excel-образец), .xlsx</summary>
    [HttpGet("{id:guid}/documents/calculation-sheet")]
    public Task<IActionResult> CalculationSheet(Guid id, CancellationToken ct) => Document(id, ValuationDocumentType.CalculationSheet, ct);

    /// <summary>Отчёт для кредитного комитета, .docx</summary>
    [HttpGet("{id:guid}/documents/committee-report")]
    public Task<IActionResult> CommitteeReport(Guid id, CancellationToken ct) => Document(id, ValuationDocumentType.CommitteeReport, ct);

    private async Task<IActionResult> Document(Guid id, ValuationDocumentType type, CancellationToken ct)
    {
        var file = await documents.BuildAsync(id, type, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
