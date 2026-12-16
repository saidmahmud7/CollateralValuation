namespace CollateralValuation.Domain.Enums;
/// <summary>Роли (раздел 11 схемы проекта).</summary>
public enum UserRole
{
    CreditExpert = 1,   // Кредитный эксперт — ввод данных, фото
    Appraiser = 2,      // МБГ (оценщик) — аналоги, корректировки, коэффициент, подпись
    Head = 3,           // Руководитель кредитного подразделения — согласование
    RiskManager = 4,    // Риск-менеджер — просмотр, аудит
    Admin = 5           // Администратор — справочники
}