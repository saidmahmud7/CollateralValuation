using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Domain.Services;

namespace CollateralValuation.Domain.Entities;

/// <summary>
/// Оценка автомобиля (расчётный лист). Агрегат: аналоги, корректировки, стоп-факторы,
/// коэффициент, результаты и согласование.
/// </summary>
public class VehicleValuation : AuditableEntity
{
    public const int MinAnalogs = 2;   // «3+, редко 2»
    public const int RecommendedAnalogs = 3;
    public const int MaxAnalogs = 6;

    public string Number { get; set; } = null!;
    public Guid CollateralCaseId { get; set; }
    public CollateralCase CollateralCase { get; set; } = null!;
    public bool IsRevaluation { get; set; }

    // Шапка расчётного листа
    public DateOnly ValuationDate { get; private set; }
    public string City { get; private set; } = null!;
    public decimal? UsdRate { get; private set; }            // курс НБТ, сомони за 1 USD
    public RateSource? RateSource { get; private set; }
    public int RoundingStep { get; private set; } = 100;     // округление справедливой стоимости (по умолчанию — до сотен)

    public List<ValuationAnalog> Analogs { get; private set; } = new();
    public StopFactors StopFactors { get; private set; } = new();

    // Коэффициент пардохтпазирӣ
    public decimal? BaseCoefficient { get; private set; }     // из таблицы (null = «X»)
    public decimal? Coefficient { get; private set; }         // применённый
    public bool CoefficientIsManual { get; private set; }
    public string? CoefficientJustification { get; private set; }
    public List<JustificationFactor> JustificationFactors { get; private set; } = new();

    // Результаты
    public decimal? AverageAdjustedPriceTjs { get; private set; }
    public decimal? FairValueTjs { get; private set; }        // Нархи одилона, сомонӣ
    public decimal? FairValueUsd { get; private set; }
    public decimal? CollateralValueTjs { get; private set; }  // Нархи гарав, сомонӣ
    public decimal? CollateralValueUsd { get; private set; }

    public ValuationStatus Status { get; private set; } = ValuationStatus.Draft;
    public string? BlockReasons { get; private set; }

    // Согласование (п. 24 — не менее 2 сотрудников)
    public Guid AppraiserId { get; set; }
    public User Appraiser { get; set; } = null!;
    public DateTime? SubmittedAt { get; private set; }
    public Guid? ApprovedById { get; private set; }
    public User? ApprovedBy { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public string? ReturnComment { get; private set; }

    // Подпись залогодателя
    public bool PledgorConsentSigned { get; private set; }
    public DateTime? PledgorConsentAt { get; private set; }

    // Оформление залога
    public DateTime? PledgeRegisteredAt { get; private set; }
    public List<Attachment> Attachments { get; set; } = new();

    private VehicleValuation() { }

    public VehicleValuation(Guid collateralCaseId, string number, Guid appraiserId, DateOnly date, string city, bool isRevaluation)
    {
        CollateralCaseId = collateralCaseId;
        Number = number;
        AppraiserId = appraiserId;
        ValuationDate = date;
        City = city;
        IsRevaluation = isRevaluation;
    }

    public bool IsEditable => Status is ValuationStatus.Draft or ValuationStatus.Calculated
        or ValuationStatus.Blocked or ValuationStatus.Returned;

    private void EnsureEditable()
    {
        if (!IsEditable)
            throw new DomainException($"Оценку в статусе {Status} изменять нельзя.");
    }

    /// <summary>Любое изменение входных данных сбрасывает результаты расчёта.</summary>
    private void Invalidate()
    {
        AverageAdjustedPriceTjs = FairValueTjs = FairValueUsd = CollateralValueTjs = CollateralValueUsd = null;
        BlockReasons = null;
        if (Status != ValuationStatus.Returned) Status = ValuationStatus.Draft;
    }

    public void SetHeader(DateOnly date, string city, int roundingStep)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(city)) throw new DomainException("Укажите город оценки.");
        if (roundingStep is not (1 or 10 or 100 or 1000))
            throw new DomainException("Шаг округления: 1, 10, 100 или 1000.");
        if (date != ValuationDate) { UsdRate = null; RateSource = null; }  // курс привязан к дате
        ValuationDate = date;
        City = city.Trim();
        RoundingStep = roundingStep;
        Invalidate();
    }

    public void SetUsdRate(decimal rate, RateSource source)
    {
        EnsureEditable();
        if (rate <= 0 || rate > 1000) throw new DomainException("Некорректный курс USD.");
        UsdRate = rate;
        RateSource = source;
        Invalidate();
    }

    public void ReplaceAnalogs(IEnumerable<ValuationAnalog> analogs)
    {
        EnsureEditable();
        var list = analogs.ToList();
        if (list.Count > MaxAnalogs) throw new DomainException($"Не более {MaxAnalogs} аналогов.");
        for (var i = 0; i < list.Count; i++) list[i].Order = i + 1;
        Analogs.Clear();
        Analogs.AddRange(list);
        Invalidate();
    }

    public ValuationAnalog GetAnalog(Guid analogId) =>
        Analogs.FirstOrDefault(a => a.Id == analogId) ?? throw new DomainException("Аналог не найден.");

    public void SetAdjustments(Guid analogId, Adjustments adjustments)
    {
        EnsureEditable();
        GetAnalog(analogId).Adjustments = adjustments;
        Invalidate();
    }

    public void SetStopFactors(StopFactors stopFactors)
    {
        EnsureEditable();
        StopFactors = stopFactors;
        Invalidate();
    }

    public void SetCoefficient(CoefficientDecision decision)
    {
        EnsureEditable();
        BaseCoefficient = decision.BaseCoefficient;
        Coefficient = decision.Coefficient;
        CoefficientIsManual = decision.IsManual;
        CoefficientJustification = decision.Justification;
        JustificationFactors = decision.Factors.ToList();
        Invalidate();
    }

    /// <summary>
    /// Выполняет расчёт. Если сработал стоп-фактор — оценка блокируется (раздел 7).
    /// </summary>
    public void Calculate(VehicleInfo vehicle)
    {
        EnsureEditable();

        var stops = StopFactors.Evaluate(vehicle);
        if (stops.Count > 0)
        {
            Invalidate();
            Status = ValuationStatus.Blocked;
            BlockReasons = string.Join("; ", stops);
            return;
        }

        if (UsdRate is null) throw new DomainException("Не указан курс НБТ на дату оценки.");
        if (Analogs.Count < MinAnalogs) throw new DomainException($"Нужно минимум {MinAnalogs} аналога (рекомендуется {RecommendedAnalogs}).");
        if (Coefficient is null) throw new DomainException("Не выбран коэффициент пардохтпазирӣ.");

        var result = ValuationCalculator.Calculate(
            Analogs.OrderBy(a => a.Order).Select(a => new AnalogInput(a.PriceTjs, a.Adjustments)).ToList(),
            UsdRate.Value, Coefficient.Value, RoundingStep);

        for (var i = 0; i < Analogs.Count; i++)
        {
            var analog = Analogs.OrderBy(a => a.Order).ElementAt(i);
            analog.ApplyResult(result.Analogs[i]);
        }

        AverageAdjustedPriceTjs = result.AverageAdjustedPriceTjs;
        FairValueTjs = result.FairValueTjs;
        FairValueUsd = result.FairValueUsd;
        CollateralValueTjs = result.CollateralValueTjs;
        CollateralValueUsd = result.CollateralValueUsd;
        BlockReasons = null;
        Status = ValuationStatus.Calculated;
    }

    public void Submit(Guid appraiserId)
    {
        if (Status != ValuationStatus.Calculated)
            throw new DomainException("На согласование можно отправить только рассчитанную оценку.");
        if (appraiserId != AppraiserId)
            throw new DomainException("Отправить на согласование может только оценщик, ведущий эту оценку.");
        SubmittedAt = DateTime.UtcNow;
        ReturnComment = null;
        Status = ValuationStatus.PendingApproval;
    }

    public void Approve(Guid headId)
    {
        if (Status != ValuationStatus.PendingApproval)
            throw new DomainException("Оценка не находится на согласовании.");
        if (headId == AppraiserId)
            throw new DomainException("Согласующий должен отличаться от оценщика (не менее 2 сотрудников, п. 24 политики).");
        ApprovedById = headId;
        ApprovedAt = DateTime.UtcNow;
        Status = ValuationStatus.Approved;
    }

    public void Return(Guid headId, string comment)
    {
        if (Status != ValuationStatus.PendingApproval)
            throw new DomainException("Оценка не находится на согласовании.");
        if (string.IsNullOrWhiteSpace(comment)) throw new DomainException("Укажите причину возврата.");
        ReturnComment = comment.Trim();
        Status = ValuationStatus.Returned;
    }

    public void ConfirmPledgorConsent()
    {
        if (Status is not (ValuationStatus.Approved or ValuationStatus.PendingApproval or ValuationStatus.Calculated))
            throw new DomainException("Подпись залогодателя фиксируется после расчёта оценки.");
        PledgorConsentSigned = true;
        PledgorConsentAt = DateTime.UtcNow;
    }

    public void EnsureCanRegisterPledge()
    {
        if (Status != ValuationStatus.Approved)
            throw new DomainException("Оформить залог можно только по согласованной оценке.");
        if (!PledgorConsentSigned)
            throw new DomainException("Нет подписи (согласия) залогодателя в акте.");
    }

    public void MarkPledgeRegistered()
    {
        EnsureCanRegisterPledge();
        PledgeRegisteredAt = DateTime.UtcNow;
        Status = ValuationStatus.PledgeRegistered;
    }
    
}

/// <summary>Аналог с somon.tj.</summary>
public class ValuationAnalog : Entity
{
    public Guid ValuationId { get; set; }
    public int Order { get; set; }
    public string Url { get; set; } = null!;
    public string Brand { get; set; } = null!;
    public string Model { get; set; } = null!;
    public int Year { get; set; }
    public int? EngineVolumeCc { get; set; }
    public FuelType FuelType { get; set; }
    public int Mileage { get; set; }
    public VehicleCondition Condition { get; set; }
    public decimal PriceTjs { get; set; }               // цена на сайте, сомони

    public Adjustments Adjustments { get; set; } = new();

    // Результаты расчёта (строки 15, 17, 19 … 29 расчётного листа)
    public decimal? PriceUsd { get; private set; }
    public decimal? AfterSaleConditions { get; private set; }
    public decimal? AfterYear { get; private set; }
    public decimal? AfterCondition { get; private set; }
    public decimal? AfterEngine { get; private set; }
    public decimal? AfterTechnical { get; private set; }
    public decimal? AfterBody { get; private set; }
    public decimal? AdjustedPriceTjs { get; private set; }   // после пробега = итог

    public string Title => $"{Brand} {Model}".Trim();

    internal void ApplyResult(AnalogResult r)
    {
        PriceUsd = r.PriceUsd;
        AfterSaleConditions = r.Steps[0];
        AfterYear = r.Steps[1];
        AfterCondition = r.Steps[2];
        AfterEngine = r.Steps[3];
        AfterTechnical = r.Steps[4];
        AfterBody = r.Steps[5];
        AdjustedPriceTjs = r.Steps[6];
    }
}

/// <summary>Корректировки в процентах (−5 = −5%).</summary>
public class Adjustments
{
    public decimal SaleConditions { get; set; }
    public decimal Year { get; set; }
    public decimal Condition { get; set; }
    public decimal Engine { get; set; }
    public decimal Technical { get; set; }
    public decimal Body { get; set; }
    public decimal Mileage { get; set; }

    /// <summary>В порядке применения (строки 16, 18, 20, 22, 24, 26, 28).</summary>
    public IReadOnlyList<(AdjustmentType Type, decimal Percent)> InOrder() => new[]
    {
        (AdjustmentType.SaleConditions, SaleConditions),
        (AdjustmentType.Year, Year),
        (AdjustmentType.Condition, Condition),
        (AdjustmentType.Engine, Engine),
        (AdjustmentType.Technical, Technical),
        (AdjustmentType.Body, Body),
        (AdjustmentType.Mileage, Mileage)
    };

    public decimal Get(AdjustmentType type) => InOrder().First(x => x.Type == type).Percent;
}

/// <summary>Стоп-факторы (раздел 7, п. 15 политики).</summary>
public class StopFactors
{
    public bool VinMismatch { get; set; }                     // VIN не совпадает с техпаспортом
    public bool ElementDamageOver40Percent { get; set; }      // повреждения элемента > 40%
    public bool ThroughDamageOrTears { get; set; }            // сквозные повреждения / разрывы
    public bool Corrosion { get; set; }                       // коррозия
    public bool EngineDoesNotStart { get; set; }              // двигатель не запускается
    public bool PlateOrVinMissing { get; set; }               // госномер / VIN отсутствует
    public bool NumbersUnidentifiable { get; set; }           // невозможно определить номер кузова/шасси/двигателя
    public bool HighWearOrNotWorking { get; set; }            // высокий износ / нерабочее состояние

    /// <summary>Отмеченные оценщиком + автоматически определённые по данным осмотра.</summary>
    public List<string> Evaluate(VehicleInfo vehicle)
    {
        var r = new List<string>();
        if (VinMismatch || !vehicle.VinMatchesTechPassport) r.Add("VIN не совпадает с техпаспортом");
        if (ElementDamageOver40Percent) r.Add("Повреждения элемента более 40%");
        if (ThroughDamageOrTears) r.Add("Сквозные повреждения / разрывы");
        if (Corrosion) r.Add("Коррозия");
        if (EngineDoesNotStart) r.Add("Двигатель не запускается");
        if (PlateOrVinMissing || string.IsNullOrWhiteSpace(vehicle.Vin) || string.IsNullOrWhiteSpace(vehicle.PlateNumber))
            r.Add("Отсутствует госномер или VIN");
        if (NumbersUnidentifiable) r.Add("Невозможно определить номер кузова/шасси/двигателя");
        if (HighWearOrNotWorking) r.Add("Высокий износ / нерабочее состояние");
        if (vehicle.DamageLevel == DamageLevel.Critical) r.Add("Слишком серьёзные повреждения — не принимается в залог");
        return r;
    }
}
