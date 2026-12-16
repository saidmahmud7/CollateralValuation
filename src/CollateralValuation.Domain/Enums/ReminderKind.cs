namespace CollateralValuation.Domain.Enums;

public enum ReminderKind
{
    AnnualRevaluation = 1,       // транспорт в эксплуатации — каждые 12 мес.
    ProblemLoanRevaluation = 2   // проблемный кредит — каждые 3 мес.
}