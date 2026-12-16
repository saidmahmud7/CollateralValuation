using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Application.Services;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CollateralValuation.Web.Controllers;

/// <summary>Справочники системы (раздел 6). Чтение — всем, изменение — администратору.</summary>
[ApiController]
[Route("api/references")]
[Authorize]
public class ReferencesController(ReferenceService references) : ControllerBase
{
    /// <summary>Все перечисления с русскими названиями — для выпадающих списков на фронте.</summary>
    [HttpGet("enums")]
    [AllowAnonymous]
    public Dictionary<string, List<EnumItemDto>> Enums() => references.GetEnums();

    /// <summary>Таблица коэффициентов пардохтпазирӣ (Замимаи №5). coefficient = null означает «X».</summary>
    [HttpGet("coefficients")]
    public Task<List<CoefficientRuleDto>> Coefficients(CancellationToken ct) => references.GetCoefficientsAsync(ct);

    [HttpPut("coefficients/{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<CoefficientRuleDto> UpdateCoefficient(Guid id, UpdateCoefficientRequest request, CancellationToken ct) =>
        references.UpdateCoefficientAsync(id, request, ct);

    /// <summary>Марки → страна производителя.</summary>
    [HttpGet("brands")]
    public Task<List<CarBrandDto>> Brands(CancellationToken ct) => references.GetBrandsAsync(ct);

    [HttpPost("brands")]
    [Authorize(Roles = Roles.Admin)]
    public Task<CarBrandDto> CreateBrand(SaveCarBrandRequest request, CancellationToken ct) => references.CreateBrandAsync(request, ct);

    [HttpPut("brands/{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<CarBrandDto> UpdateBrand(Guid id, SaveCarBrandRequest request, CancellationToken ct) => references.UpdateBrandAsync(id, request, ct);

    [HttpDelete("brands/{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteBrand(Guid id, CancellationToken ct)
    {
        await references.DeleteBrandAsync(id, ct);
        return NoContent();
    }

    /// <summary>Типовые корректировки: диапазоны и значения по умолчанию.</summary>
    [HttpGet("adjustment-rules")]
    public Task<List<AdjustmentRuleDto>> AdjustmentRules(CancellationToken ct) => references.GetAdjustmentRulesAsync(ct);

    [HttpPut("adjustment-rules/{type}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<AdjustmentRuleDto> UpdateAdjustmentRule(AdjustmentType type, UpdateAdjustmentRuleRequest request, CancellationToken ct) =>
        references.UpdateAdjustmentRuleAsync(type, request, ct);

    /// <summary>Параметры методики (пороги, типовые проценты, округление, диапазоны коэффициента).</summary>
    [HttpGet("settings")]
    public Task<ValuationSettingsDto> Settings(CancellationToken ct) => references.GetSettingsAsync(ct);

    [HttpPut("settings")]
    [Authorize(Roles = Roles.Admin)]
    public Task<ValuationSettingsDto> UpdateSettings(ValuationSettingsDto request, CancellationToken ct) => references.UpdateSettingsAsync(request, ct);
}

/// <summary>Мониторинг (п. 27 политики): напоминания о переоценке.</summary>
[ApiController]
[Route("api/monitoring")]
[Authorize(Roles = $"{Roles.Appraiser},{Roles.Head},{Roles.RiskManager},{Roles.Admin}")]
public class MonitoringController(MonitoringService monitoring) : ControllerBase
{
    [HttpGet("reminders")]
    public Task<List<ReminderDto>> Reminders([FromQuery] bool onlyOpen = true, CancellationToken ct = default) =>
        monitoring.ListAsync(onlyOpen, ct);

    /// <summary>Запустить проверку сроков вручную (обычно выполняется фоновой задачей раз в сутки).</summary>
    [HttpPost("run")]
    [Authorize(Roles = $"{Roles.Head},{Roles.Admin}")]
    public async Task<object> Run(CancellationToken ct) => new { created = await monitoring.GenerateRemindersAsync(AppClock.Today, ct) };
}

/// <summary>Журнал аудита — риск-менеджер и администратор.</summary>
[ApiController]
[Route("api/audit")]
[Authorize(Roles = $"{Roles.RiskManager},{Roles.Admin}")]
public class AuditController(AuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditEntryDto>> Search(
        [FromQuery] string? entityType, [FromQuery] Guid? entityId, [FromQuery] Guid? userId,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        audit.SearchAsync(new AuditFilter(entityType, entityId, userId, from, to, new PageQuery(page, pageSize)), ct);
}
