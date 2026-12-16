namespace CollateralValuation.Domain.Enums;

public enum AttachmentKind
{
    // Залогодатель
    PassportFront = 1,
    PassportBack = 2,
    SelfieWithPassport = 3,
    // Техпаспорт авто
    TechPassportFront = 4,
    TechPassportBack = 5,
    // Фото авто
    VehicleFront = 6,
    VehicleBack = 7,
    VehicleLeft = 8,
    VehicleRight = 9,
    VehicleVin = 10,
    VehicleOdometer = 11,
    VehicleInterior = 12,
    VehicleVideo = 13,
    // Недвижимость
    RealEstateTechPassportScan = 14,
    TitleDocument = 15,
    RealEstatePhoto = 16,
    // Оценка
    AnalogPhoto = 17,
    AnalogScreenshot = 18,
    NbtRateScreenshot = 19,
    Other = 99
}