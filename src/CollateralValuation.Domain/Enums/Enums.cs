namespace CollateralValuation.Domain.Enums;

public enum CaseStatus
{
    Draft = 1,                // Осмотр заполняется
    InspectionCompleted = 2,  // Осмотр завершён, можно оценивать
    Pledged = 3,              // Залоговая стоимость зафиксирована, залог оформлен
    Rejected = 4              // Отказ (стоп-фактор)
}

public enum ValuationStatus
{
    Draft = 1,            // Заполняется оценщиком
    Calculated = 2,       // Расчёт выполнен
    Blocked = 3,          // Заблокировано стоп-фактором
    PendingApproval = 4,  // На согласовании у руководителя
    Approved = 5,         // Согласовано
    Returned = 6,         // Возвращено на доработку
    PledgeRegistered = 7  // Залоговая стоимость зафиксирована
}

public enum RateSource
{
    Manual = 1,
    Nbt = 2
}