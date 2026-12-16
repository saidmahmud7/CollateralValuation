using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Domain.Entities;

/// <summary>Строка таблицы коэффициентов пардохтпазирӣ (Замимаи №5). Coefficient = null означает «X».</summary>
public class CoefficientRule : Entity
{
    public VehicleCategory Category { get; set; }
    public CountryGroup CountryGroup { get; set; }
    public AgeBucket AgeBucket { get; set; }
    public decimal? Coefficient { get; set; }
}

/// <summary>Справочник марок → группа стран-производителей.</summary>
public class CarBrand : Entity
{
    public string Name { get; set; } = null!;
    public CountryGroup CountryGroup { get; set; }
    public string? Country { get; set; }
}

/// <summary>Типовые корректировки (МСО + практика): допустимый диапазон и значение по умолчанию.</summary>
public class AdjustmentRule : Entity
{
    public AdjustmentType Type { get; set; }
    public string Name { get; set; } = null!;
    public decimal MinPercent { get; set; }
    public decimal MaxPercent { get; set; }
    public decimal? DefaultPercent { get; set; }
    public string? Hint { get; set; }
}

/// <summary>Напоминание о переоценке (мониторинг).</summary>
public class Reminder : Entity
{
    public Guid CollateralCaseId { get; set; }
    public CollateralCase CollateralCase { get; set; } = null!;
    public ReminderKind Kind { get; set; }
    public DateOnly DueDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsResolved { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>Журнал аудита.</summary>
public class AuditEntry : Entity
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = null!;
    public string EntityType { get; set; } = null!;
    public Guid? EntityId { get; set; }
    public string? Details { get; set; }
}

/// <summary>Системные настройки оценки (редактирует администратор).</summary>
public class ValuationSettings : Entity
{
    /// <summary>Разница пробега (км/моточасов), начиная с которой предлагается корректировка на пробег.</summary>
    public int MileageThreshold { get; set; } = 20_000;
    public decimal MileageAdjustmentPercent { get; set; } = 3;
    public decimal YearDiff1To2Percent { get; set; } = -5;
    public decimal YearDiffOver2Percent { get; set; } = -10;
    public decimal MinorDamagePercent { get; set; } = -3;
    public decimal NoticeableDamagePercent { get; set; } = -5;
    public decimal SeriousDamagePercent { get; set; } = -7;
    public int DefaultRoundingStep { get; set; } = 100;
    public decimal PassengerManualMin { get; set; } = 0.6m;
    public decimal PassengerManualMax { get; set; } = 0.8m;
    public decimal OutOfTableMaxCoefficient { get; set; } = 0.3m;
}
