namespace CollateralValuation.Domain.Enums;

public enum TechnicalCondition
{
    
    NoRepair = 1,            // Без ремонта
    Shell = 2,               // Коробка
    RenovatedAverage = 3,    // С ремонтом (среднее)
    RenovatedGood = 4,       // С ремонтом (хорошее)
    RenovatedExcellent = 5   // С ремонтом (отличное)
}