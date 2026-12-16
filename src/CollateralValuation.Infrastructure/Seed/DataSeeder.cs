using CollateralValuation.Application.Abstractions;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CollateralValuation.Infrastructure.Seed;

public class DataSeeder(
    IReferenceRepository references,
    IUserRepository users,
    IBranchRepository branches,
    IPasswordHasher hasher,
    IUnitOfWork uow,
    ILogger<DataSeeder> logger)
{
    public async Task SeedAsync(bool demoData, CancellationToken ct = default)
    {
        if ((await references.GetCoefficientRulesAsync(ct)).Count == 0)
        {
            references.AddCoefficientRules(CoefficientTable());
            logger.LogInformation("Справочник коэффициентов (Замимаи №5) заполнен.");
        }

        if ((await references.GetAdjustmentRulesAsync(ct)).Count == 0)
            references.AddAdjustmentRules(AdjustmentRules());

        if ((await references.GetBrandsAsync(ct)).Count == 0)
            foreach (var b in Brands()) references.AddBrand(b);

        if (await references.GetSettingsAsync(ct) is null)
            references.AddSettings(new ValuationSettings());

        await uow.SaveChangesAsync(ct);

        if (!await users.AnyAsync(ct))
        {
            var main = new Branch
            {
                Code = "001", Name = "Головной офис", City = "Душанбе", District = "Исмоили Сомони",
                Street = "ул. Примерная, 1", DirectorFullName = "Директор Головного офиса", DirectorPhone = "+992 00 000 0001"
            };
            branches.Add(main);

            users.Add(new User
            {
                Login = "admin", PasswordHash = hasher.Hash("Admin123!"), FullName = "Администратор системы",
                Role = UserRole.Admin, BranchId = main.Id
            });

            if (demoData)
            {
                branches.Add(new Branch { Code = "002", Name = "ЦБО Гиссар", City = "Гиссар", DirectorFullName = "Директор ЦБО Гиссар", DirectorPhone = "+992 00 000 0002" });
                branches.Add(new Branch { Code = "003", Name = "Филиал Бохтар", City = "Бохтар", DirectorFullName = "Директор филиала Бохтар", DirectorPhone = "+992 00 000 0003" });

                users.Add(new User { Login = "expert", PasswordHash = hasher.Hash("Expert123!"), FullName = "Кредитный эксперт (демо)", Position = "Кредитный эксперт", Phone = "+992 00 000 0010", Role = UserRole.CreditExpert, BranchId = main.Id });
                users.Add(new User { Login = "appraiser", PasswordHash = hasher.Hash("Appraiser123!"), FullName = "Оценщик МБГ (демо)", Position = "Оценщик", Phone = "+992 00 000 0020", Role = UserRole.Appraiser, BranchId = main.Id });
                users.Add(new User { Login = "head", PasswordHash = hasher.Hash("Head123!"), FullName = "Руководитель кред. подразделения (демо)", Position = "Руководитель", Role = UserRole.Head, BranchId = main.Id });
                users.Add(new User { Login = "risk", PasswordHash = hasher.Hash("Risk1234!"), FullName = "Риск-менеджер (демо)", Position = "Риск-менеджер", Role = UserRole.RiskManager, BranchId = main.Id });
            }

            await uow.SaveChangesAsync(ct);
            logger.LogInformation("Созданы начальные пользователи (demo = {Demo}).", demoData);
        }
    }

    // Замимаи №5. null = «X». Порядок колонок: до 1 г | 1–2 | 2–5 | 5–7 | 7–10 | 10–15
    private static IEnumerable<CoefficientRule> CoefficientTable()
    {
        decimal? X = null;
        var table = new (VehicleCategory Cat, CountryGroup Group, decimal?[] Values)[]
        {
            (VehicleCategory.PassengerCar, CountryGroup.Cis,      new[] { 0.7m, 0.6m, 0.5m, X, X, X }),
            (VehicleCategory.PassengerCar, CountryGroup.AsiaUsa,  new[] { 0.7m, 0.6m, 0.5m, X, X, X }),
            (VehicleCategory.PassengerCar, CountryGroup.Japan,    new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.PassengerCar, CountryGroup.Europe,   new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.PassengerCar, CountryGroup.China,    new[] { 0.7m, 0.6m, X, X, X, X }),

            (VehicleCategory.Truck, CountryGroup.KamazMaz,        new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Truck, CountryGroup.OtherCis,        new[] { 0.7m, 0.6m, 0.5m, X, X, X }),
            (VehicleCategory.Truck, CountryGroup.AsiaUsa,         new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Truck, CountryGroup.Japan,           new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Truck, CountryGroup.Europe,          new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Truck, CountryGroup.China,           new[] { 0.6m, 0.5m, X, X, X, X }),

            (VehicleCategory.Bus, CountryGroup.Cis,               new[] { 0.7m, 0.6m, 0.5m, X, X, X }),
            (VehicleCategory.Bus, CountryGroup.AsiaUsa,           new[] { 0.7m, 0.6m, 0.5m, X, X, X }),
            (VehicleCategory.Bus, CountryGroup.Japan,             new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Bus, CountryGroup.Europe,            new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Bus, CountryGroup.China,             new[] { 0.6m, 0.5m, X, X, X, X }),

            (VehicleCategory.Minibus, CountryGroup.Cis,           new[] { 0.7m, 0.6m, 0.5m, 0.4m, X, X }),
            (VehicleCategory.Minibus, CountryGroup.AsiaUsa,       new[] { 0.7m, 0.6m, 0.5m, 0.4m, X, X }),
            (VehicleCategory.Minibus, CountryGroup.Japan,         new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Minibus, CountryGroup.Europe,        new[] { 0.7m, 0.7m, 0.6m, 0.5m, X, X }),
            (VehicleCategory.Minibus, CountryGroup.China,         new[] { 0.6m, 0.5m, X, X, X, X }),

            (VehicleCategory.SpecialEquipment, CountryGroup.KamazMaz, new[] { 0.6m, 0.5m, 0.4m, 0.3m, X, X }),
            (VehicleCategory.SpecialEquipment, CountryGroup.OtherCis, new[] { 0.6m, 0.4m, 0.4m, 0.2m, X, X }),
            (VehicleCategory.SpecialEquipment, CountryGroup.AsiaUsa,  new[] { 0.6m, 0.5m, 0.4m, 0.3m, X, X }),
            (VehicleCategory.SpecialEquipment, CountryGroup.Japan,    new[] { 0.6m, 0.5m, 0.5m, 0.4m, X, X }),
            (VehicleCategory.SpecialEquipment, CountryGroup.Europe,   new[] { 0.6m, 0.5m, 0.5m, 0.4m, X, X }),
            (VehicleCategory.SpecialEquipment, CountryGroup.China,    new[] { 0.6m, 0.5m, 0.3m, X, X, X }),

            (VehicleCategory.AgriculturalConstruction, CountryGroup.Cis,     new[] { 0.5m, 0.5m, 0.4m, X, X, X }),
            (VehicleCategory.AgriculturalConstruction, CountryGroup.AsiaUsa, new[] { 0.5m, 0.5m, 0.5m, 0.3m, X, X }),
            (VehicleCategory.AgriculturalConstruction, CountryGroup.Japan,   new[] { 0.5m, 0.5m, 0.5m, 0.3m, X, X }),
            (VehicleCategory.AgriculturalConstruction, CountryGroup.Europe,  new[] { 0.5m, 0.5m, 0.5m, 0.3m, X, X }),
            (VehicleCategory.AgriculturalConstruction, CountryGroup.China,   new[] { 0.5m, 0.3m, X, X, X, X }),
        };

        foreach (var (cat, group, values) in table)
            for (var i = 0; i < values.Length; i++)
                yield return new CoefficientRule { Category = cat, CountryGroup = group, AgeBucket = (AgeBucket)i, Coefficient = values[i] };
    }

    private static IEnumerable<AdjustmentRule> AdjustmentRules() => new[]
    {
        new AdjustmentRule { Type = AdjustmentType.SaleConditions, Name = "Условия продажи", MinPercent = -10, MaxPercent = 0, DefaultPercent = -5,
            Hint = "По методике всем аналогам −5% (торг). В схеме проекта указан диапазон −1…−3% — уточните и при необходимости измените." },
        new AdjustmentRule { Type = AdjustmentType.Year, Name = "Год выпуска", MinPercent = -10, MaxPercent = 10,
            Hint = "Тот же год — 0%; разница 1–2 года — −5%; более 2 лет — −10%." },
        new AdjustmentRule { Type = AdjustmentType.Condition, Name = "Текущее состояние", MinPercent = -10, MaxPercent = 10,
            Hint = "Без повреждений — 0%; мелкие −3%; заметные −5%; серьёзные −7%; слишком серьёзные — отказ." },
        new AdjustmentRule { Type = AdjustmentType.Engine, Name = "Объём двигателя", MinPercent = -10, MaxPercent = 10, DefaultPercent = 0 },
        new AdjustmentRule { Type = AdjustmentType.Technical, Name = "Тех. характеристики", MinPercent = -10, MaxPercent = 10, DefaultPercent = 0 },
        new AdjustmentRule { Type = AdjustmentType.Body, Name = "Тип кузова", MinPercent = -10, MaxPercent = 10, DefaultPercent = 0 },
        new AdjustmentRule { Type = AdjustmentType.Mileage, Name = "Пробег", MinPercent = -10, MaxPercent = 10,
            Hint = "Пробег залога меньше, чем у аналога — аналогу −3%; больше — +3%." },
    };

    private static IEnumerable<CarBrand> Brands()
    {
        (string Name, CountryGroup Group, string Country)[] list =
        {
            ("Toyota", CountryGroup.Japan, "Япония"), ("Lexus", CountryGroup.Japan, "Япония"), ("Honda", CountryGroup.Japan, "Япония"),
            ("Nissan", CountryGroup.Japan, "Япония"), ("Mitsubishi", CountryGroup.Japan, "Япония"), ("Mazda", CountryGroup.Japan, "Япония"),
            ("Subaru", CountryGroup.Japan, "Япония"), ("Suzuki", CountryGroup.Japan, "Япония"), ("Isuzu", CountryGroup.Japan, "Япония"),
            ("Hino", CountryGroup.Japan, "Япония"), ("Infiniti", CountryGroup.Japan, "Япония"),
            ("Hyundai", CountryGroup.AsiaUsa, "Корея"), ("Kia", CountryGroup.AsiaUsa, "Корея"), ("Daewoo", CountryGroup.AsiaUsa, "Корея"),
            ("SsangYong", CountryGroup.AsiaUsa, "Корея"), ("Genesis", CountryGroup.AsiaUsa, "Корея"),
            ("Chevrolet", CountryGroup.AsiaUsa, "США"), ("Ford", CountryGroup.AsiaUsa, "США"), ("Tesla", CountryGroup.AsiaUsa, "США"),
            ("Jeep", CountryGroup.AsiaUsa, "США"), ("Cadillac", CountryGroup.AsiaUsa, "США"), ("Dodge", CountryGroup.AsiaUsa, "США"),
            ("Mercedes-Benz", CountryGroup.Europe, "Германия"), ("BMW", CountryGroup.Europe, "Германия"), ("Audi", CountryGroup.Europe, "Германия"),
            ("Volkswagen", CountryGroup.Europe, "Германия"), ("Opel", CountryGroup.Europe, "Германия"), ("Porsche", CountryGroup.Europe, "Германия"),
            ("Skoda", CountryGroup.Europe, "Чехия"), ("Renault", CountryGroup.Europe, "Франция"), ("Peugeot", CountryGroup.Europe, "Франция"),
            ("Volvo", CountryGroup.Europe, "Швеция"), ("Scania", CountryGroup.Europe, "Швеция"), ("MAN", CountryGroup.Europe, "Германия"),
            ("Iveco", CountryGroup.Europe, "Италия"), ("DAF", CountryGroup.Europe, "Нидерланды"), ("Land Rover", CountryGroup.Europe, "Великобритания"),
            ("Lada", CountryGroup.Cis, "Россия"), ("ВАЗ", CountryGroup.Cis, "Россия"), ("ГАЗ", CountryGroup.Cis, "Россия"),
            ("УАЗ", CountryGroup.Cis, "Россия"), ("Ravon", CountryGroup.Cis, "Узбекистан"),
            ("КамАЗ", CountryGroup.KamazMaz, "Россия"), ("KAMAZ", CountryGroup.KamazMaz, "Россия"), ("МАЗ", CountryGroup.KamazMaz, "Беларусь"),
            ("MAZ", CountryGroup.KamazMaz, "Беларусь"), ("БелАЗ", CountryGroup.OtherCis, "Беларусь"), ("МТЗ", CountryGroup.OtherCis, "Беларусь"),
            ("ЗИЛ", CountryGroup.OtherCis, "Россия"),
            ("Chery", CountryGroup.China, "Китай"), ("Geely", CountryGroup.China, "Китай"), ("BYD", CountryGroup.China, "Китай"),
            ("Haval", CountryGroup.China, "Китай"), ("Changan", CountryGroup.China, "Китай"), ("JAC", CountryGroup.China, "Китай"),
            ("GAC", CountryGroup.China, "Китай"), ("Zeekr", CountryGroup.China, "Китай"), ("Li Auto", CountryGroup.China, "Китай"),
            ("Exeed", CountryGroup.China, "Китай"), ("Jetour", CountryGroup.China, "Китай"), ("Howo", CountryGroup.China, "Китай"),
            ("Shacman", CountryGroup.China, "Китай"), ("FAW", CountryGroup.China, "Китай"), ("Dongfeng", CountryGroup.China, "Китай"),
            ("Foton", CountryGroup.China, "Китай"), ("Shantui", CountryGroup.China, "Китай"),
        };
        return list.Select(x => new CarBrand { Name = x.Name, CountryGroup = x.Group, Country = x.Country });
    }
}
