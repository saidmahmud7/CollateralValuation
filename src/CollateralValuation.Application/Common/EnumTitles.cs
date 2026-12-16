using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Common;

/// <summary>Русские названия значений перечислений — для фронтенда и документов.</summary>
public static class EnumTitles
{
    private static readonly Dictionary<Enum, string> Titles = new()
    {
        [UserRole.CreditExpert] = "Кредитный эксперт",
        [UserRole.Appraiser] = "МБГ (оценщик)",
        [UserRole.Head] = "Руководитель кредитного подразделения",
        [UserRole.RiskManager] = "Риск-менеджер",
        [UserRole.Admin] = "Администратор",

        [CollateralKind.Movable] = "Движимый залог",
        [CollateralKind.Immovable] = "Недвижимый залог",

        [VehicleCategory.PassengerCar] = "I. Легковые автомобили",
        [VehicleCategory.Truck] = "II. Грузовые",
        [VehicleCategory.Bus] = "III. Автобусы",
        [VehicleCategory.Minibus] = "IV. Микроавтобусы",
        [VehicleCategory.SpecialEquipment] = "V. Спецтехника",
        [VehicleCategory.AgriculturalConstruction] = "VI. Сельхоз / строительная техника",

        [CountryGroup.Cis] = "СНГ",
        [CountryGroup.KamazMaz] = "КамАЗ, МАЗ",
        [CountryGroup.OtherCis] = "Другие СНГ",
        [CountryGroup.AsiaUsa] = "Азия / Корея, США",
        [CountryGroup.Japan] = "Япония",
        [CountryGroup.Europe] = "Европа",
        [CountryGroup.China] = "Китай",

        [AgeBucket.UpTo1] = "до 1 г.",
        [AgeBucket.From1To2] = "1–2 г.",
        [AgeBucket.From2To5] = "2–5 л.",
        [AgeBucket.From5To7] = "5–7 л.",
        [AgeBucket.From7To10] = "7–10 л.",
        [AgeBucket.From10To15] = "10–15 л.",

        [FuelType.Petrol] = "Бензин",
        [FuelType.Diesel] = "Дизель",
        [FuelType.Gas] = "Газ",
        [FuelType.PetrolGas] = "Бензин/газ",
        [FuelType.Hybrid] = "Гибрид",
        [FuelType.Electric] = "Электро",

        [MileageUnit.Kilometers] = "км",
        [MileageUnit.MotoHours] = "моточасы",

        [VehicleCondition.New] = "нав (новое)",
        [VehicleCondition.Average] = "миёна (среднее)",
        [VehicleCondition.Old] = "кӯҳна (старое)",

        [DamageLevel.None] = "Без повреждений",
        [DamageLevel.Minor] = "Мелкие повреждения",
        [DamageLevel.Noticeable] = "Заметные повреждения",
        [DamageLevel.Serious] = "Серьёзные повреждения",
        [DamageLevel.Critical] = "Слишком серьёзные (не принимается)",

        [RealEstateType.Apartment] = "Квартира",
        [RealEstateType.Hovli] = "Хавли",
        [RealEstateType.Object] = "Объект",

        [BuildingMarket.Secondary] = "Вторичный рынок",
        [BuildingMarket.NewBuilding] = "Новостройка",

        [TechnicalCondition.NoRepair] = "Без ремонта",
        [TechnicalCondition.Shell] = "Коробка",
        [TechnicalCondition.RenovatedAverage] = "С ремонтом (среднее)",
        [TechnicalCondition.RenovatedGood] = "С ремонтом (хорошее)",
        [TechnicalCondition.RenovatedExcellent] = "С ремонтом (отличное)",

        [TitleDocumentType.SalePurchaseAgreement] = "Договор купли-продажи (ДКП)",
        [TitleDocumentType.DonationAgreement] = "Договор дарения",
        [TitleDocumentType.ExchangeAgreement] = "Договор мены",
        [TitleDocumentType.SharedConstructionAgreement] = "Договор участия в долевом строительстве (ДДУ)",
        [TitleDocumentType.LifeAnnuityAgreement] = "Договор пожизненного содержания с иждивением (рента)",
        [TitleDocumentType.PropertyDivisionAgreement] = "Соглашение о разделе имущества",
        [TitleDocumentType.InheritanceByLaw] = "Свидетельство о праве на наследство по закону",
        [TitleDocumentType.InheritanceByWill] = "Свидетельство о праве на наследство по завещанию",
        [TitleDocumentType.PrivatizationAgreement] = "Договор приватизации",
        [TitleDocumentType.AuthorityDecision] = "Решение (постановление) уполномоченного органа",
        [TitleDocumentType.CourtDecision] = "Решение суда, вступившее в законную силу",
        [TitleDocumentType.CourtApprovedSettlement] = "Мировое соглашение, утверждённое судом",

        [AttachmentKind.PassportFront] = "Паспорт — лицевая сторона",
        [AttachmentKind.PassportBack] = "Паспорт — обратная сторона",
        [AttachmentKind.SelfieWithPassport] = "Селфи с паспортом",
        [AttachmentKind.TechPassportFront] = "Техпаспорт — лицевая сторона",
        [AttachmentKind.TechPassportBack] = "Техпаспорт — обратная сторона",
        [AttachmentKind.VehicleFront] = "Фото спереди",
        [AttachmentKind.VehicleBack] = "Фото сзади",
        [AttachmentKind.VehicleLeft] = "Фото слева",
        [AttachmentKind.VehicleRight] = "Фото справа",
        [AttachmentKind.VehicleVin] = "Фото VIN",
        [AttachmentKind.VehicleOdometer] = "Фото пробега",
        [AttachmentKind.VehicleInterior] = "Салон",
        [AttachmentKind.VehicleVideo] = "Видео (круг + салон)",
        [AttachmentKind.RealEstateTechPassportScan] = "Скан техпаспорта",
        [AttachmentKind.TitleDocument] = "Правоустанавливающий документ",
        [AttachmentKind.RealEstatePhoto] = "Фото объекта",
        [AttachmentKind.AnalogPhoto] = "Фото аналога",
        [AttachmentKind.AnalogScreenshot] = "Скриншот объявления",
        [AttachmentKind.NbtRateScreenshot] = "Скриншот курса НБТ",
        [AttachmentKind.Other] = "Прочее",

        [CaseStatus.Draft] = "Осмотр (черновик)",
        [CaseStatus.InspectionCompleted] = "Осмотр завершён",
        [CaseStatus.Pledged] = "В залоге (передано в Colvir)",
        [CaseStatus.Rejected] = "Отказ",

        [ValuationStatus.Draft] = "Черновик",
        [ValuationStatus.Calculated] = "Рассчитана",
        [ValuationStatus.Blocked] = "Заблокирована (стоп-фактор)",
        [ValuationStatus.PendingApproval] = "На согласовании",
        [ValuationStatus.Approved] = "Согласована",
        [ValuationStatus.Returned] = "Возвращена на доработку",

        [RateSource.Manual] = "Ручной ввод",
        [RateSource.Nbt] = "nbt.tj",

        [JustificationFactor.Brand] = "Марка",
        [JustificationFactor.Year] = "Год выпуска",
        [JustificationFactor.Mileage] = "Пробег",
        [JustificationFactor.Condition] = "Состояние",
        [JustificationFactor.Equipment] = "Комплектация",
        [JustificationFactor.Liquidity] = "Ликвидность",

        [AdjustmentType.SaleConditions] = "Условия продажи",
        [AdjustmentType.Year] = "Год выпуска",
        [AdjustmentType.Condition] = "Текущее состояние",
        [AdjustmentType.Engine] = "Объём двигателя",
        [AdjustmentType.Technical] = "Тех. характеристики",
        [AdjustmentType.Body] = "Тип кузова",
        [AdjustmentType.Mileage] = "Пробег",

        [ReminderKind.AnnualRevaluation] = "Ежегодная переоценка (12 мес.)",
        [ReminderKind.ProblemLoanRevaluation] = "Переоценка проблемного кредита (3 мес.)",
    };

    public static string Title(Enum value) => Titles.TryGetValue(value, out var t) ? t : value.ToString();

    public static readonly Type[] PublicEnums =
    {
        typeof(UserRole), typeof(CollateralKind), typeof(VehicleCategory), typeof(CountryGroup), typeof(AgeBucket),
        typeof(FuelType), typeof(MileageUnit), typeof(VehicleCondition), typeof(DamageLevel), typeof(RealEstateType),
        typeof(BuildingMarket), typeof(TechnicalCondition), typeof(TitleDocumentType), typeof(AttachmentKind),
        typeof(CaseStatus), typeof(ValuationStatus), typeof(RateSource), typeof(JustificationFactor),
        typeof(AdjustmentType), typeof(ReminderKind)
    };

    public static Dictionary<string, List<EnumItemDto>> All() => PublicEnums.ToDictionary(
        t => t.Name,
        t => Enum.GetValues(t).Cast<Enum>()
            .Select(v => new EnumItemDto(Convert.ToInt32(v), v.ToString(), Title(v)))
            .ToList());
}
