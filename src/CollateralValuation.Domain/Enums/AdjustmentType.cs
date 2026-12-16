namespace CollateralValuation.Domain.Enums;

public enum AdjustmentType
{
    SaleConditions = 1,  // Условия продажи
    Year = 2,            // Год выпуска
    Condition = 3,       // Текущее состояние
    Engine = 4,          // Объём двигателя
    Technical = 5,       // Тех. характеристики
    Body = 6,            // Тип кузова
    Mileage = 7          // Пробег
}