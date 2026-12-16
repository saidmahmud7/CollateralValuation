using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Domain.Entities;

/// <summary>Подразделение (филиал / ЦБО).</summary>
public class Branch : AuditableEntity
{
    public string Code { get; set; } = null!;          // Код подразделения
    public string Name { get; set; } = null!;          // Название подразделения
    public string City { get; set; } = null!;          // Город
    public string? District { get; set; }              // Район
    public string? Street { get; set; }                // Улица / адрес
    public string DirectorFullName { get; set; } = null!;
    public string? DirectorPhone { get; set; }
    public string? DirectorEmail { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Сотрудник банка (пользователь системы).</summary>
public class User : AuditableEntity
{
    public string Login { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string? Position { get; set; }   // Должность (для кред. эксперта обязательна по схеме)
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public UserRole Role { get; set; }
    public Guid? BranchId { get; set; }
    public Branch? Branch { get; set; }
    public bool IsActive { get; set; } = true;
}
