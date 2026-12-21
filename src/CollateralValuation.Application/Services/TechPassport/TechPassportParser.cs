using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Services.TechPassport;

/// <summary>Одно найденное значение.</summary>
public record ParsedField(string Value, RecognitionConfidence Confidence, string? Source);

/// <summary>Результат разбора текста техпаспорта.</summary>
public sealed class TechPassportParseResult
{
    public Dictionary<TechPassportField, ParsedField> Fields { get; } = new();

    public string? Get(TechPassportField field) => Fields.TryGetValue(field, out var f) ? f.Value : null;

    /// <summary>Ставит значение, если его ещё нет или новое — увереннее.</summary>
    internal void Offer(TechPassportField field, string? value, RecognitionConfidence confidence, string? source)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (Fields.TryGetValue(field, out var existing) && existing.Confidence >= confidence) return;
        Fields[field] = new ParsedField(value.Trim(), confidence, source?.Trim());
    }
}

/// <summary>
/// Разбор текста, распознанного с техпаспорта (свидетельства о регистрации ТС) Республики Таджикистан.
/// Подписи полей ищутся на таджикском, русском и английском; значения нормализуются
/// (кириллица → латиница в VIN и госномере, «ё/ҳ/қ…» и т.п.).
///
/// Порядок работы:
/// 1) по визуальным строкам ищем «подпись → значение» (уверенность High);
/// 2) то же по обычному тексту OCR (если в строках не нашлось);
/// 3) шаблоны без подписей: VIN из 17 символов, номер вида 1234AB01, «1998 см3», ключевые слова (Medium/Low).
///
/// Класс без внешних зависимостей — легко покрыть юнит-тестами.
/// </summary>
public static class TechPassportParser
{
    // ----------------------------------------------------------------- подписи полей
    // Все подписи — в «свёрнутом» виде (см. Fold): нижний регистр, таджикские буквы → русские, ё → е.

    private static readonly Dictionary<TechPassportField, string[]> Labels = new()
    {
        [TechPassportField.PlateNumber] =
        [
            "регистрационный знак", "рег. знак", "рег.знак", "регзнак", "гос. номер", "гос.номер", "госномер", "гос номер",
            "государственный номер", "государственный регистрационный знак", "номерной знак",
            "раками давлати", "раками кайд", "раками бакайдгири", "аломати бакайдгири", "аломати давлати", "registration number", "reg. no"
        ],
        [TechPassportField.Vin] =
        [
            "vin", "идентификационный номер", "идентификационный", "раками мушаххас", "раками мушаххаскунанда",
            "раками идентификатсиони", "мушаххаскунанда"
        ],
        [TechPassportField.Brand] = ["марка", "тамга", "make", "marka", "vehicle model", "vehicle make"],
        [TechPassportField.Model] = ["модель", "модели", "модел", "model"],
        [TechPassportField.Year] =
        [
            "год выпуска", "год изготовления", "год издания", "соли истехсол", "соли барориш", "соли сохт", "истехсол", "барориш",
            "year of manufacture", "year"
        ],
        [TechPassportField.Color] = ["цвет", "ранг", "colour", "color"],
        [TechPassportField.EngineVolumeCc] =
        [
            "рабочий объем", "объем двигателя", "объем двиг", "хачми кории мухаррик", "хачми мухаррик", "хачми кори",
            "engine capacity", "displacement"
        ],
        [TechPassportField.FuelType] = ["вид топлива", "тип топлива", "топливо", "навъи сузишвори", "сузишвори", "fuel",
            "навъи мухаррик", "тип двигателя", "engine type"],
        [TechPassportField.Category] =
        [
            "категория", "тоифа", "тип тс", "тип транспортного средства", "вид тс", "навъи воситаи наклиет", "навъи васоити наклиет",
            "навъи вн", "vehicle category", "category", "type of vehicle"
        ],
        [TechPassportField.BodyType] = ["тип кузова", "навъи бадан", "шакли бадан", "навъи кузов", "body type", "body category"],
        [TechPassportField.TechPassportNumber] =
        [
            "серия", "силсила", "свидетельство о регистрации", "свидетельство №", "шаходатнома №", "шаходатномаи", "certificate no"
        ],
        [TechPassportField.EngineNumber] = ["номер двигателя", "двигатель №", "№ двигателя", "раками мухаррик", "engine no", "engine number"],
        [TechPassportField.ChassisNumber] = ["номер шасси", "шасси", "рама", "раками шасси", "chassis"],
        [TechPassportField.BodyNumber] = ["номер кузова", "кузов №", "№ кузова", "раками бадан", "раками кузов", "body no", "body number"],
        [TechPassportField.OwnerFullName] =
        [
            "собственник", "владелец", "сохибмулк", "сохиби", "сохиб", "сохие", "сохи6", "молик", "owner", "ному насаб", "фамилия, имя"
        ]
    };

    /// <summary>Подписи, которые сами по себе ничего не значат, но обрывают значение соседнего поля.</summary>
    private static readonly string[] StopLabels =
    [
        "мощность", "иктидор", "масса", "вазн", "разрешенная", "адрес", "сурога", "дата", "сана", "подпись", "имзо",
        "особые отметки", "кайдхои махсус", "выдано", "дода шуд", "кем выдан", "гаи", "мрэо",
        "тавоноии", "engine power", "вазни", "weight", "address", "асоси бакайдгири", "основание", "reason for registration", "issued by", "signature"
    ];

    /// <summary>
    /// Строки «Основание регистрации» (Асоси бақайдгирӣ): там номер счёт-справки / договора (Ҳисобнома BB1274615),
    /// его нельзя принимать за серию техпаспорта или госномер.
    /// </summary>
    private static readonly string[] RegistrationBasisWords =
        ["асоси", "хисобнома", "шартнома", "основание", "справка-счет", "справка счет", "договор", "invoice", "reason"];

    private static bool IsRegistrationBasisLine(string folded) =>
        RegistrationBasisWords.Any(w => IndexOfWord(folded, w) >= 0);

    // ----------------------------------------------------------------- справочники значений

    /// <summary>Встроенный список марок (на случай, если справочник в БД пустой). Ключ — псевдоним, значение — каноническое имя.</summary>
    private static readonly Dictionary<string, string> BrandAliases = new(StringComparer.Ordinal)
    {
        ["TOYOTA"] = "Toyota", ["ТОЙОТА"] = "Toyota", ["LEXUS"] = "Lexus", ["ЛЕКСУС"] = "Lexus",
        ["MERCEDESBENZ"] = "Mercedes-Benz", ["MERCEDES"] = "Mercedes-Benz", ["МЕРСЕДЕСБЕНЦ"] = "Mercedes-Benz", ["МЕРСЕДЕС"] = "Mercedes-Benz", ["БЕНЦ"] = "Mercedes-Benz", ["BENZ"] = "Mercedes-Benz",
        ["BMW"] = "BMW", ["БМВ"] = "BMW", ["AUDI"] = "Audi", ["АУДИ"] = "Audi",
        ["VOLKSWAGEN"] = "Volkswagen", ["VW"] = "Volkswagen", ["ФОЛЬКСВАГЕН"] = "Volkswagen",
        ["OPEL"] = "Opel", ["ОПЕЛЬ"] = "Opel", ["HYUNDAI"] = "Hyundai", ["ХЕНДАЙ"] = "Hyundai", ["ХУНДАЙ"] = "Hyundai",
        ["KIA"] = "Kia", ["КИА"] = "Kia", ["DAEWOO"] = "Daewoo", ["ДЭУ"] = "Daewoo", ["ДЕУ"] = "Daewoo",
        ["CHEVROLET"] = "Chevrolet", ["ШЕВРОЛЕ"] = "Chevrolet", ["RAVON"] = "Ravon",
        ["HONDA"] = "Honda", ["ХОНДА"] = "Honda", ["NISSAN"] = "Nissan", ["НИССАН"] = "Nissan",
        ["MITSUBISHI"] = "Mitsubishi", ["МИЦУБИСИ"] = "Mitsubishi", ["MAZDA"] = "Mazda", ["МАЗДА"] = "Mazda",
        ["SUBARU"] = "Subaru", ["СУБАРУ"] = "Subaru", ["SUZUKI"] = "Suzuki", ["СУЗУКИ"] = "Suzuki", ["DAIHATSU"] = "Daihatsu",
        ["FORD"] = "Ford", ["ФОРД"] = "Ford", ["RENAULT"] = "Renault", ["РЕНО"] = "Renault", ["PEUGEOT"] = "Peugeot",
        ["SKODA"] = "Skoda", ["ШКОДА"] = "Skoda", ["PORSCHE"] = "Porsche", ["VOLVO"] = "Volvo", ["ВОЛЬВО"] = "Volvo",
        ["LANDROVER"] = "Land Rover", ["RANGEROVER"] = "Land Rover", ["JEEP"] = "Jeep", ["INFINITI"] = "Infiniti",
        ["LADA"] = "Lada", ["ЛАДА"] = "Lada", ["ВАЗ"] = "Lada", ["VAZ"] = "Lada", ["ГАЗ"] = "ГАЗ", ["GAZ"] = "ГАЗ",
        ["УАЗ"] = "УАЗ", ["UAZ"] = "УАЗ", ["КАМАЗ"] = "КамАЗ", ["KAMAZ"] = "КамАЗ", ["МАЗ"] = "МАЗ", ["MAZ"] = "МАЗ",
        ["ЗИЛ"] = "ЗИЛ", ["ZIL"] = "ЗИЛ", ["ПАЗ"] = "ПАЗ", ["ISUZU"] = "Isuzu", ["ИСУЗУ"] = "Isuzu", ["HINO"] = "Hino",
        ["HOWO"] = "Howo", ["SINOTRUK"] = "Howo", ["SHACMAN"] = "Shacman", ["SHAANXI"] = "Shacman", ["FAW"] = "FAW",
        ["DONGFENG"] = "Dongfeng", ["JAC"] = "JAC", ["FOTON"] = "Foton", ["YUTONG"] = "Yutong", ["HIGER"] = "Higer",
        ["CHERY"] = "Chery", ["GEELY"] = "Geely", ["BYD"] = "BYD", ["HAVAL"] = "Haval", ["CHANGAN"] = "Changan",
        ["ZEEKR"] = "Zeekr", ["LIXIANG"] = "Li Auto", ["LIAUTO"] = "Li Auto", ["TESLA"] = "Tesla", ["SCANIA"] = "Scania",
        ["MAN"] = "MAN", ["DAF"] = "DAF", ["IVECO"] = "Iveco", ["MTZ"] = "МТЗ", ["МТЗ"] = "МТЗ", ["BELARUS"] = "МТЗ",
        ["JCB"] = "JCB", ["CATERPILLAR"] = "Caterpillar", ["KOMATSU"] = "Komatsu", ["HYUNDAIHEAVY"] = "Hyundai"
    };

    /// <summary>Слова, которые совпадают с марками, но часто встречаются в тексте в другом смысле («газ» — топливо).</summary>
    private static readonly HashSet<string> AmbiguousBrandWords = ["ГАЗ", "GAZ", "MAN", "VAN", "ПАЗ", "МАН"];

    private static readonly (string[] Keys, string Value)[] Colors =
    [
        (["бел", "сафед", "white"], "Белый"),
        (["черн", "сиех", "black"], "Чёрный"),
        (["серебр", "нукра", "silver"], "Серебристый"),
        (["сер", "хокистар", "grey", "gray"], "Серый"),
        (["красн", "сурх", "red"], "Красный"),
        (["бордо", "вишн", "олуболу"], "Бордовый"),
        (["син", "кабуд", "blue"], "Синий"),
        (["голуб", "осмони"], "Голубой"),
        (["зелен", "сабз", "green"], "Зелёный"),
        (["желт", "зард", "yellow"], "Жёлтый"),
        (["оранж", "норинчи", "orange"], "Оранжевый"),
        (["корич", "кахваги", "brown"], "Коричневый"),
        (["беж", "beige"], "Бежевый"),
        (["золот", "тиллои", "gold"], "Золотистый"),
        (["фиолет", "бунафш", "violet", "purple"], "Фиолетовый")
    ];

    private static class FuelKeys
    {
        public static readonly string[] Hybrid = ["гибрид", "hybrid", "омехта"];
        public static readonly string[] Electric = ["электр", "electric", "барки", "ev"];
        public static readonly string[] Diesel = ["дизел", "diesel", "дт"];
        public static readonly string[] Petrol = ["бензин", "petrol", "gasoline"];
        public static readonly string[] Gas = ["газ", "газобаллон", "пропан", "метан", "gas", "lpg", "cng"];
    }

    private static readonly (string[] Keys, string Value)[] BodyTypes =
    [
        (["седан", "sedan"], "Седан"), (["хэтчбек", "хетчбек", "hatchback"], "Хэтчбек"), (["универсал", "wagon"], "Универсал"),
        (["внедорожник", "джип", "suv"], "Внедорожник"), (["кроссовер", "crossover"], "Кроссовер"), (["минивэн", "минивен", "minivan"], "Минивэн"),
        (["купе", "coupe"], "Купе"), (["пикап", "pickup"], "Пикап"), (["фургон", "van"], "Фургон"), (["лифтбек", "liftback"], "Лифтбек"),
        (["кабриолет", "cabrio"], "Кабриолет"), (["самосвал", "худфарор"], "Самосвал"), (["тягач", "tractor unit"], "Тягач"),
        (["бортовой", "бортовая"], "Бортовой")
    ];

    private static readonly (string[] Keys, VehicleCategory Value)[] CategoryKeywords =
    [
        (["микроавтобус", "minibus"], VehicleCategory.Minibus),
        (["автобус", "bus"], VehicleCategory.Bus),
        (["легков", "сабукрав", "passenger"], VehicleCategory.PassengerCar),
        (["грузов", "боркаш", "тягач", "самосвал", "truck"], VehicleCategory.Truck),
        (["трактор", "комбайн", "кишоварз", "сельхоз"], VehicleCategory.AgriculturalConstruction),
        (["экскават", "погрузч", "бульдоз", "автокран", "спецтехник", "специальн"], VehicleCategory.SpecialEquipment)
    ];

    // ----------------------------------------------------------------- регулярки

    private static readonly Regex TjPlate = new(@"(?<![\dA-Z])(\d{4})\s*([A-Z])\s*([A-Z])\s*(\d{2})(?![\dA-Z])", RegexOptions.Compiled);
    private static readonly Regex AnyPlate = new(@"^[A-Z0-9]{5,10}$", RegexOptions.Compiled);
    private static readonly Regex Year = new(@"(?<!\d)(19[5-9]\d|20\d\d)(?!\d)", RegexOptions.Compiled);
    private static readonly Regex EngineCc = new(@"(?<!\d)(\d[\d\s]{2,5})\s*(?:см3|см³|см\s?куб|куб\.?\s?см|cm3|cm³|cc|сс)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Number = new(@"(?<![\d.,])(\d{1,2}[.,]\d|\d{3,5}|\d\s\d{3})(?![\d])", RegexOptions.Compiled);
    private static readonly Regex Series = new(@"(?<![A-Z0-9])([A-Z]{2,3})\s?№?\s?(\d{6,8})(?![A-Z0-9])", RegexOptions.Compiled);
    private static readonly Regex FrameNumber = new(@"^[A-Z0-9]{2,8}-\d{4,8}$", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    private static readonly string[] EmptyValues = ["отсутствует", "нет", "мавчуд нест", "надорад", "не установлен", "—", "-", "--", "н/д", "n/a"];

    // ================================================================= API

    /// <param name="rows">Визуальные строки (подпись + значение на одной высоте).</param>
    /// <param name="rawText">Обычный текст OCR (порядок чтения).</param>
    /// <param name="knownBrands">Марки из справочника БД — чтобы вернуть название ровно как в справочнике.</param>
    /// <param name="currentYear">Текущий год (для проверки года выпуска).</param>
    public static TechPassportParseResult Parse(
        IReadOnlyList<string> rows, string rawText, IReadOnlyCollection<string> knownBrands, int currentYear)
    {
        var result = new TechPassportParseResult();
        var brandIndex = BuildBrandIndex(knownBrands);

        var rowLines = rows.Select(r => r.Trim()).Where(r => r.Length > 0).ToList();
        var textLines = rawText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

        // 1–2. Подпись → значение
        ParseLabeled(result, rowLines, brandIndex, currentYear, RecognitionConfidence.High);
        ParseLabeled(result, textLines, brandIndex, currentYear, RecognitionConfidence.Medium);

        // 3. Шаблоны без подписей
        var all = rowLines.Concat(textLines).ToList();
        ParseByPatterns(result, all, brandIndex, currentYear);

        return result;
    }

    // ================================================================= 1. подпись → значение

    private static void ParseLabeled(TechPassportParseResult result, List<string> lines,
        Dictionary<string, string> brandIndex, int currentYear, RecognitionConfidence confidence)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var folded = Fold(line);

            var basisLine = IsRegistrationBasisLine(folded);
            foreach (var (field, labels) in Labels)
            {
                if (basisLine && field is TechPassportField.TechPassportNumber or TechPassportField.PlateNumber) continue;
                var labelEnd = FindLabelEnd(folded, labels);
                if (labelEnd < 0) continue;

                // «Марка, модель: TOYOTA CAMRY» — одна подпись на два поля
                // (а «Марка: Lexus Модель: RX 350» — два отдельных поля в одной строке)
                var combined = IsCombinedBrandModel(folded);
                var isBrandModel = field == TechPassportField.Brand && combined;
                if (field == TechPassportField.Model && combined)
                    continue; // обработаем в ветке Brand

                if (isBrandModel)
                    labelEnd = Math.Max(labelEnd, FindLabelEnd(folded, Labels[TechPassportField.Model]));

                // Значение на той же строке, иначе — на следующих (до 2 строк, без чужих подписей)
                var candidates = new List<string> { CutValue(line, folded, labelEnd, field, isBrandModel) };
                for (var j = i + 1; j < Math.Min(lines.Count, i + 3); j++)
                {
                    if (ContainsAnyLabel(Fold(lines[j]))) break;
                    candidates.Add(lines[j]);
                }

                foreach (var raw in candidates.Where(c => !string.IsNullOrWhiteSpace(c)))
                {
                    if (IsEmptyValue(raw)) break;                 // «отсутствует» — значения нет, дальше не ищем
                    if (TryAccept(result, field, raw, isBrandModel, brandIndex, currentYear, confidence, line))
                        break;
                }
            }
        }
    }

    /// <summary>Проверяет и нормализует значение конкретного поля. true — значение принято.</summary>
    private static bool TryAccept(TechPassportParseResult result, TechPassportField field, string raw, bool isBrandModel,
        Dictionary<string, string> brandIndex, int currentYear, RecognitionConfidence confidence, string source)
    {
        if (IsEmptyValue(raw)) return false;

        switch (field)
        {
            case TechPassportField.PlateNumber:
            {
                var plate = NormalizePlate(raw);
                if (plate is null) return false;
                result.Offer(field, plate, TjPlate.IsMatch(plate) ? confidence : Lower(confidence), source);
                return true;
            }
            case TechPassportField.Vin:
            {
                var (vin, isFrame) = NormalizeVin(raw);
                if (vin is null) return false;
                result.Offer(field, vin, isFrame ? Lower(confidence) : confidence, source);
                return true;
            }
            case TechPassportField.Brand:
            {
                var (brand, rest) = MatchBrand(raw, brandIndex);
                if (brand is null || string.IsNullOrWhiteSpace(rest))
                {
                    // «МЕРСЕДЕС БЕНЦ E200 / MERCEDES BENZ» — части через «/», марка может быть не первым словом (мусор OCR)
                    foreach (var part in raw.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var (b, r) = MatchBrandAnywhere(part, brandIndex);
                        if (b is null) continue;
                        brand ??= b;
                        if (!string.IsNullOrWhiteSpace(r) && b == brand) { rest = r; break; }
                    }
                    if (brand is not null && rest is not null && CleanModel(rest) is null) rest = null;
                }
                if (brand is not null)
                {
                    result.Offer(TechPassportField.Brand, brand, confidence, source);
                    if (isBrandModel || !string.IsNullOrWhiteSpace(rest))
                    {
                        var model = CleanModel(rest);
                        if (model is not null) result.Offer(TechPassportField.Model, model, Lower(confidence), source);
                    }
                    return true;
                }
                // Марки нет в списке — берём как есть (первое слово), но с низкой уверенностью
                var word = FirstWords(raw, isBrandModel ? 1 : 2);
                if (word is null || !word.Any(char.IsLetter)) return false;
                result.Offer(TechPassportField.Brand, ToTitle(word), RecognitionConfidence.Low, source);
                if (isBrandModel)
                {
                    var model = CleanModel(raw.Trim()[word.Length..]);
                    if (model is not null) result.Offer(TechPassportField.Model, model, RecognitionConfidence.Low, source);
                }
                return true;
            }
            case TechPassportField.Model:
            {
                var (_, rest) = MatchBrand(raw, brandIndex);       // «TOYOTA CAMRY» в поле модели — отрезаем марку
                var model = CleanModel(string.IsNullOrWhiteSpace(rest) ? raw : rest);
                if (model is null) return false;
                result.Offer(field, model, confidence, source);
                return true;
            }
            case TechPassportField.Year:
            {
                foreach (Match m in Year.Matches(raw))
                {
                    var y = int.Parse(m.Value, CultureInfo.InvariantCulture);
                    if (y < 1950 || y > currentYear + 1) continue;
                    result.Offer(field, y.ToString(CultureInfo.InvariantCulture), confidence, source);
                    return true;
                }
                return false;
            }
            case TechPassportField.Color:
            {
                var color = NormalizeColor(raw);
                if (color is null) return false;
                result.Offer(field, color.Value.Name, color.Value.Known ? confidence : Lower(confidence), source);
                return true;
            }
            case TechPassportField.EngineVolumeCc:
            {
                var cc = ParseEngineCc(raw);
                if (cc is null) return false;
                result.Offer(field, cc.Value.ToString(CultureInfo.InvariantCulture), confidence, source);
                return true;
            }
            case TechPassportField.FuelType:
            {
                var fuel = DetectFuel(Fold(raw));
                if (fuel is null) return false;
                result.Offer(field, fuel.Value.ToString(), confidence, source);
                return true;
            }
            case TechPassportField.Category:
            {
                var category = ParseCategory(raw);
                if (category is null) return false;
                result.Offer(field, category.Value.ToString(), confidence, source);
                return true;
            }
            case TechPassportField.BodyType:
            {
                var body = FindText(Fold(raw), BodyTypes);
                if (body is null) return false;
                result.Offer(field, body, confidence, source);
                return true;
            }
            case TechPassportField.TechPassportNumber:
            {
                var series = NormalizeSeries(raw);
                if (series is null) return false;
                result.Offer(field, series, confidence, source);
                return true;
            }
            case TechPassportField.EngineNumber:
            case TechPassportField.ChassisNumber:
            case TechPassportField.BodyNumber:
            {
                var number = NormalizeUnitNumber(raw);
                if (number is null) return false;
                result.Offer(field, number, confidence, source);
                return true;
            }
            case TechPassportField.OwnerFullName:
            {
                var owner = NormalizeOwner(raw);
                if (owner is null) return false;
                // Английская транслитерация («Owner Akilov …») — запасной вариант, кириллица важнее
                var latinShare = owner.Count(c => c is >= 'A' and <= 'z') / (double)Math.Max(1, owner.Count(char.IsLetter));
                result.Offer(field, owner, latinShare > 0.5 ? RecognitionConfidence.Low : Lower(confidence), source);
                return true;
            }
        }
        return false;
    }

    // ================================================================= 3. шаблоны без подписей

    private static void ParseByPatterns(TechPassportParseResult result, List<string> lines,
        Dictionary<string, string> brandIndex, int currentYear)
    {
        foreach (var line in lines)
        {
            var latin = ToLatinLookalike(line.ToUpperInvariant());
            var folded = Fold(line);

            // VIN: отдельный «токен» из 17 допустимых символов
            if (result.Get(TechPassportField.Vin) is null)
            {
                foreach (var token in Spaces.Split(latin))
                {
                    var t = new string(token.Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').ToArray());
                    if (t.Length != 17) continue;
                    var (vin, _) = NormalizeVin(t);
                    if (vin is not null) { result.Offer(TechPassportField.Vin, vin, RecognitionConfidence.Medium, line); break; }
                }
            }

            // Госномер РТ: 1234 AB 01
            if (result.Get(TechPassportField.PlateNumber) is null && !IsRegistrationBasisLine(folded))
            {
                var m = TjPlate.Match(latin);
                if (m.Success)
                    result.Offer(TechPassportField.PlateNumber, $"{m.Groups[1].Value}{m.Groups[2].Value}{m.Groups[3].Value}{m.Groups[4].Value}", RecognitionConfidence.Medium, line);
            }

            // Объём: «1998 см3»
            if (result.Get(TechPassportField.EngineVolumeCc) is null)
            {
                var m = EngineCc.Match(line);
                if (m.Success && int.TryParse(m.Groups[1].Value.Replace(" ", ""), out var cc) && cc is >= 50 and <= 30000)
                    result.Offer(TechPassportField.EngineVolumeCc, cc.ToString(CultureInfo.InvariantCulture), RecognitionConfidence.Medium, line);
            }

            // Серия и номер свидетельства: «AB 1234567» (не путать с госномером — у него цифры впереди)
            if (result.Get(TechPassportField.TechPassportNumber) is null && !IsRegistrationBasisLine(folded))
            {
                var m = Series.Match(latin);
                if (m.Success && !LooksLikeVinFragment(latin, m.Index))
                    result.Offer(TechPassportField.TechPassportNumber, $"{m.Groups[1].Value} {m.Groups[2].Value}", RecognitionConfidence.Low, line);
            }

            // Марка: слово из справочника в любой строке
            if (result.Get(TechPassportField.Brand) is null)
            {
                var (brand, rest) = MatchBrandAnywhere(line, brandIndex);
                if (brand is not null)
                {
                    result.Offer(TechPassportField.Brand, brand, RecognitionConfidence.Medium, line);
                    var model = CleanModel(rest);
                    if (model is not null) result.Offer(TechPassportField.Model, model, RecognitionConfidence.Low, line);
                }
            }

            // Ключевые слова
            if (DetectFuel(folded) is { } fuel)
                result.Offer(TechPassportField.FuelType, fuel.ToString(), RecognitionConfidence.Low, line);
            if (FindText(folded, BodyTypes) is { } body)
                result.Offer(TechPassportField.BodyType, body, RecognitionConfidence.Low, line);
            if (FindCategory(folded, CategoryKeywords) is { } category && !IsSpecialNotes(folded))
                result.Offer(TechPassportField.Category, category.ToString(), RecognitionConfidence.Low, line);
        }

        // Владелец на двуязычной карточке: строка на таджикском, под ней — «Owner …». Подпись на таджикском
        // OCR часто портит («Сохиё;»), поэтому берём кириллическую строку над «Owner».
        if (result.Fields.TryGetValue(TechPassportField.OwnerFullName, out var ownerField) && ownerField.Confidence == RecognitionConfidence.Low
            || !result.Fields.ContainsKey(TechPassportField.OwnerFullName))
        {
            for (var i = 1; i < lines.Count; i++)
            {
                if (IndexOfWord(Fold(lines[i]), "owner") < 0) continue;
                var above = lines[i - 1];
                if (above.Count(c => c is >= 'А' and <= 'я' or 'Ё' or 'ё' or 'Ҳ' or 'ҳ' or 'Қ' or 'қ' or 'Ӣ' or 'ӣ' or 'Ӯ' or 'ӯ' or 'Ҷ' or 'ҷ' or 'Ғ' or 'ғ') < 6) continue;
                // первое слово — подпись поля («Соҳиб /», «Сохиё;»), дальше ФИО
                var afterLabel = Regex.Replace(above.Trim(), @"^\S+\s*[/:;|.,]?\s*", "");
                var owner = NormalizeOwner(afterLabel);
                if (owner is not null) { result.Offer(TechPassportField.OwnerFullName, owner, RecognitionConfidence.Medium, above); break; }
            }
        }

        // Год без подписи: строка, где есть «год / соли / истеҳсол» и четырёхзначный год
        if (result.Get(TechPassportField.Year) is null)
        {
            foreach (var line in lines)
            {
                var f = Fold(line);
                if (!(HasKeyword(f, "год") || HasKeyword(f, "соли") || HasKeyword(f, "истехсол") || HasKeyword(f, "year"))) continue;
                var y = Year.Matches(line).Select(x => int.Parse(x.Value, CultureInfo.InvariantCulture))
                    .FirstOrDefault(v => v >= 1950 && v <= currentYear + 1);
                if (y > 0) { result.Offer(TechPassportField.Year, y.ToString(CultureInfo.InvariantCulture), RecognitionConfidence.Medium, line); break; }
            }
        }

        // Категорию легковых можно вывести из типа кузова
        if (result.Get(TechPassportField.Category) is null && result.Get(TechPassportField.BodyType) is { } bt &&
            bt is "Седан" or "Хэтчбек" or "Универсал" or "Внедорожник" or "Кроссовер" or "Купе" or "Лифтбек" or "Кабриолет" or "Минивэн")
            result.Offer(TechPassportField.Category, VehicleCategory.PassengerCar.ToString(), RecognitionConfidence.Low, null);
    }

    // ================================================================= нормализация значений

    internal static string? NormalizePlate(string raw)
    {
        var latin = ToLatinLookalike(raw.ToUpperInvariant());
        var tj = TjPlate.Match(latin);
        if (tj.Success) return $"{tj.Groups[1].Value}{tj.Groups[2].Value}{tj.Groups[3].Value}{tj.Groups[4].Value}";

        var compact = new string(latin.TakeWhile(c => c != ',' && c != ';').Where(char.IsLetterOrDigit).ToArray());
        if (compact.Length > 10) compact = compact[..10];
        if (!AnyPlate.IsMatch(compact) || compact.Count(char.IsDigit) < 2 || !compact.Any(char.IsLetter)) return null;
        return compact;
    }

    /// <returns>VIN (17 символов) или номер рамы японского образца (ABC123-1234567, isFrame = true).</returns>
    internal static (string? Vin, bool IsFrame) NormalizeVin(string raw)
    {
        var latin = ToLatinLookalike(raw.ToUpperInvariant());

        // Японский номер рамы (VIN нет): «GX110-6012345»
        var frameCandidate = Spaces.Replace(latin, "").Trim('.', ',', ';', ':');
        if (FrameNumber.IsMatch(frameCandidate)) return (frameCandidate, true);

        var compact = new string(latin.Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').ToArray());
        for (var start = 0; start + 17 <= compact.Length; start++)
        {
            var window = compact.Substring(start, 17)
                .Replace('O', '0').Replace('Q', '0').Replace('I', '1');   // в VIN нет букв I, O, Q
            if (window.Count(char.IsDigit) < 4 || !window.Any(char.IsLetter)) continue;
            // VIN почти всегда заканчивается цифрами (серийный номер)
            if (!window[^4..].All(char.IsDigit)) continue;
            return (window, false);
        }
        return (null, false);
    }

    internal static int? ParseEngineCc(string raw)
    {
        var m = EngineCc.Match(raw);
        if (m.Success && int.TryParse(m.Groups[1].Value.Replace(" ", ""), out var direct) && direct is >= 50 and <= 30000)
            return direct;

        foreach (Match n in Number.Matches(raw))
        {
            var s = n.Value.Replace(" ", "");
            if (s.Contains('.') || s.Contains(','))
            {
                // «1.8» литра → 1800
                if (decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var liters) && liters is > 0.5m and < 20m)
                    return (int)Math.Round(liters * 1000m);
                continue;
            }
            if (int.TryParse(s, out var cc) && cc is >= 50 and <= 30000) return cc;
        }
        return null;
    }

    private static string? NormalizeSeries(string raw)
    {
        var latin = ToLatinLookalike(raw.ToUpperInvariant());
        var m = Series.Match(latin);
        return m.Success ? $"{m.Groups[1].Value} {m.Groups[2].Value}" : null;
    }

    private static string? NormalizeUnitNumber(string raw)
    {
        var latin = ToLatinLookalike(raw.ToUpperInvariant());
        // первый «номер» — токен с цифрами (слова вроде «Номер», «двигателя» пропускаем)
        var tokens = Spaces.Split(latin.Trim()).ToList();
        var first = tokens.FindIndex(t => t.Count(char.IsLetterOrDigit) >= 4 && t.Any(char.IsDigit));
        if (first < 0) return null;
        // OCR разрывает номер пробелами: «WDB21 2B159123» → «WDB212B159123»
        var token = string.Concat(tokens.Skip(first).TakeWhile(t => Regex.IsMatch(t, "^[A-Z0-9-]+$")));
        if (token.Length == 0) token = tokens[first];
        token = new string(token.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray()).Trim('-');
        return token.Length is >= 4 and <= 30 && token.Any(char.IsDigit) ? token : null;
    }

    private static string? NormalizeOwner(string raw)
    {
        // пропускаем мусор в начале («2) РАХИМОВ…»), берём буквы до первой цифры
        var start = Regex.Match(raw, @"\p{L}{2,}");
        if (!start.Success) return null;
        var letters = new string(raw[start.Index..].TakeWhile(c => !char.IsDigit(c)).ToArray());
        // OCR рвёт слова: «Фа гуллоевич» → «Фагуллоевич» (кусок с маленькой буквы — продолжение предыдущего)
        letters = Regex.Replace(letters, @"(?<=\p{L})\s+(?=\p{Ll}{3,})", "");
        var words = Spaces.Split(letters.Trim())
            .Select(w => w.Trim(',', '.', ';', ':'))
            .Where(w => w.Length > 1 && w.All(c => char.IsLetter(c) || c == '-' || c == '\''))
            .Take(4)
            .ToList();
        if (words.Count < 2) return null;
        return string.Join(' ', words.Select(ToTitle));
    }

    private static (string Name, bool Known)? NormalizeColor(string raw)
    {
        var folded = Fold(raw);
        foreach (var (keys, value) in Colors)
            if (keys.Any(k => Regex.IsMatch(folded, $@"(?<![\p{{L}}]){Regex.Escape(k)}")))
                return (value, true);

        var word = FirstWords(raw, 2);
        if (word is null || !word.All(c => char.IsLetter(c) || c == ' ' || c == '-') || word.Length < 3) return null;
        return (ToTitle(word), false);
    }

    private static VehicleCategory? ParseCategory(string raw)
    {
        var keyword = FindCategory(Fold(raw), CategoryKeywords);
        if (keyword is not null) return keyword;

        // Категория по правам: «B», «C», «D», «BE», «C1»…
        var latin = ToLatinLookalike(raw.ToUpperInvariant()).Trim();
        var matches = Regex.Matches(latin, @"(?<![A-Z])([A-E])1?E?(?![A-Z])");
        if (matches.Count == 0) return null;
        return matches[^1].Groups[1].Value switch
        {
            "B" => VehicleCategory.PassengerCar,
            "C" => VehicleCategory.Truck,
            "D" => VehicleCategory.Bus,
            _ => null
        };
    }

    private static string? CleanModel(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().Trim(',', ';', ':', '/', '-', '.', ' ');
        // модель — до запятой/скобки, не длиннее 3 слов
        var cut = s.IndexOfAny([',', ';', '(', '|', '/']);
        if (cut > 0) s = s[..cut];
        var words = Spaces.Split(s.Trim()).Where(w => w.Length > 0).Take(3).ToList();
        if (words.Count == 0) return null;
        var model = string.Join(' ', words);
        if (model.Length < 1 || model.Length > 60 || !model.Any(char.IsLetterOrDigit)) return null;
        return model.ToUpperInvariant();
    }

    // ================================================================= марки

    private static Dictionary<string, string> BuildBrandIndex(IReadOnlyCollection<string> knownBrands)
    {
        // ключ — только буквы/цифры в верхнем регистре
        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        var byKey = knownBrands.Where(b => !string.IsNullOrWhiteSpace(b))
            .GroupBy(BrandKey).ToDictionary(g => g.Key, g => g.First());

        foreach (var (alias, canonical) in BrandAliases)
            index[alias] = byKey.TryGetValue(BrandKey(canonical), out var db) ? db : canonical;
        foreach (var (key, name) in byKey)
            index[key] = name;
        return index;
    }

    private static string BrandKey(string s) => new(s.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Марка в начале значения: «TOYOTA CAMRY» → (Toyota, "CAMRY").</summary>
    private static (string? Brand, string? Tail) MatchBrand(string raw, Dictionary<string, string> index)
    {
        var words = Spaces.Split(raw.Trim().ToUpperInvariant()).Where(w => w.Length > 0).ToList();
        // пробуем 1–3 первых слова, длинные сочетания — первыми («LAND ROVER», «MERCEDES BENZ»)
        for (var n = Math.Min(3, words.Count); n >= 1; n--)
        {
            var key = BrandKey(string.Concat(words.Take(n)));
            if (key.Length < 2 || !index.TryGetValue(key, out var brand)) continue;
            var rest = string.Join(' ', words.Skip(n));
            return (brand, rest);
        }
        return (null, null);
    }

    /// <summary>Марка как отдельное слово в любом месте строки.</summary>
    private static (string? Brand, string? Tail) MatchBrandAnywhere(string line, Dictionary<string, string> index)
    {
        var words = Spaces.Split(line.Trim().ToUpperInvariant()).Where(w => w.Length > 0).ToList();
        for (var i = 0; i < words.Count; i++)
        {
            for (var n = Math.Min(3, words.Count - i); n >= 1; n--)
            {
                var key = BrandKey(string.Concat(words.Skip(i).Take(n)));
                if (key.Length < 3) continue;             // «MAN», «KIA», «BMW» — от 3 символов, чтобы не ловить мусор
                if (AmbiguousBrandWords.Contains(key) || !index.TryGetValue(key, out var brand)) continue;
                return (brand, string.Join(' ', words.Skip(i + n)));
            }
        }
        return (null, null);
    }

    // ================================================================= утилиты

    /// <summary>Свёртка для поиска подписей: нижний регистр, таджикские буквы → русские. Длина строки не меняется.</summary>
    internal static string Fold(string s)
    {
        var chars = s.ToLowerInvariant().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                'ҳ' => 'х', 'ӣ' => 'и', 'ӯ' => 'у', 'қ' => 'к', 'ғ' => 'г', 'ҷ' => 'ч', 'ё' => 'е',
                'і' => 'и', 'ї' => 'и', 'ў' => 'у',
                _ => chars[i]
            };
        }
        return new string(chars);
    }

    /// <summary>Кириллические буквы, похожие на латинские (OCR часто путает) → латиница.</summary>
    internal static string ToLatinLookalike(string upper)
    {
        var sb = new StringBuilder(upper.Length);
        foreach (var c in upper)
        {
            sb.Append(c switch
            {
                'А' => 'A', 'В' => 'B', 'С' => 'C', 'Е' => 'E', 'Н' => 'H', 'К' => 'K', 'М' => 'M',
                'О' => 'O', 'Р' => 'P', 'Т' => 'T', 'Х' => 'X', 'У' => 'Y', 'Ҳ' => 'X', 'Қ' => 'K',
                _ => c
            });
        }
        return sb.ToString();
    }

    /// <summary>Позиция конца самой «правой» подписи в строке (для двуязычных подписей «Ранг / Цвет»), иначе −1.</summary>
    private static int FindLabelEnd(string folded, string[] labels)
    {
        var end = -1;
        foreach (var label in labels)
        {
            var m = MatchLabel(folded, label);
            if (m.Success) end = Math.Max(end, m.Index + m.Length);
        }
        return end;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> LabelRegexCache = new();

    /// <summary>
    /// Поиск подписи как отдельного слова (чтобы «ранг» не находился внутри «оранжевый»).
    /// Между словами подписи допускается любая пунктуация («рақами, қайд», «рег.знак»),
    /// у длинных подписей — короткое окончание («тамгаи», «модели»).
    /// </summary>
    private static int IndexOfWord(string text, string word) => MatchLabel(text, word) is { Success: true } m ? m.Index : -1;

    private static Match MatchLabel(string text, string label)
    {
        var regex = LabelRegexCache.GetOrAdd(label, l =>
        {
            var parts = Regex.Split(l, @"[\s.,:;/|_\-]+").Where(p => p.Length > 0).Select(Regex.Escape);
            var body = string.Join(@"[\s.,:;/|_\-]*", parts);
            var suffix = l.Length >= 4 && char.IsLetter(l[^1]) ? @"\p{L}{0,2}" : "";
            return new Regex($@"(?<![\p{{L}}\d]){body}{suffix}(?![\p{{L}}\d])", RegexOptions.Compiled);
        });
        return regex.Match(text);
    }

    /// <summary>Подписи марки и модели идут подряд («Марка, модель», «Тамға ва модел») — значит, значение общее.</summary>
    private static bool IsCombinedBrandModel(string folded)
    {
        foreach (var b in Labels[TechPassportField.Brand])
        {
            var bm = MatchLabel(folded, b);
            if (!bm.Success) continue;
            foreach (var m in Labels[TechPassportField.Model])
            {
                var mm = MatchLabel(folded, m);
                if (!mm.Success) continue;
                var (from, to) = bm.Index < mm.Index ? (bm.Index + bm.Length, mm.Index) : (mm.Index + mm.Length, bm.Index);
                if (from > to) continue;
                var between = folded[from..to];
                // допускаем окончание подписи («тамгаи»), разделители и союз «и / ва / and»
                if (Regex.IsMatch(between, @"^[\s,./;:|_\-&]*((и|ва|and)[\s,./;:|_\-&]*)?$")) return true;
            }
        }
        return false;
    }

    private static bool ContainsAnyLabel(string folded) =>
        Labels.Values.Any(ls => FindLabelEnd(folded, ls) >= 0) || StopLabels.Any(s => IndexOfWord(folded, s) >= 0);

    /// <summary>Значение после подписи: убираем разделители и обрезаем на следующей подписи в той же строке.</summary>
    private static string CutValue(string line, string folded, int labelEnd, TechPassportField field, bool brandModelCombined)
    {
        if (labelEnd >= line.Length) return string.Empty;
        var tail = folded[labelEnd..];

        // Ближайшая чужая подпись — конец значения
        var stop = tail.Length;
        foreach (var (other, labels) in Labels)
        {
            if (other == field) continue;
            if (brandModelCombined && other == TechPassportField.Model) continue;
            foreach (var l in labels)
            {
                var idx = IndexOfWord(tail, l);
                if (idx > 0 && idx < stop) stop = idx;
            }
        }
        foreach (var l in StopLabels)
        {
            var idx = IndexOfWord(tail, l);
            if (idx > 0 && idx < stop) stop = idx;
        }

        var value = line.Substring(labelEnd, stop);
        // Срезаем «/ Марка», «:», «№», нумерацию пунктов и т.п.
        value = Regex.Replace(value, @"^[\s:;.,\-–—|/№#()]+", "");
        value = Regex.Replace(value, @"^\([^)]{0,6}\)\s*", "");   // короткие коды пунктов вида «(D.1)»
        value = Regex.Replace(value, @"^[\s:;.,\-–—|/№#]+", "");
        return value.Trim().TrimEnd('/', '|', ',', ';', '-', '–', '—').Trim();
    }

    private static bool IsSpecialNotes(string folded) =>
        HasKeyword(folded, "особые") || HasKeyword(folded, "махсус") || HasKeyword(folded, "отметки");

    private static bool IsEmptyValue(string raw)
    {
        var f = Fold(raw).Trim().Trim('.', ':');
        return f.Length == 0 || EmptyValues.Contains(f);
    }

    private static bool LooksLikeVinFragment(string latin, int index) =>
        index > 0 && char.IsLetterOrDigit(latin[index - 1]);

    private static string? FirstWords(string raw, int count)
    {
        var words = Spaces.Split(raw.Trim()).Where(w => w.Length > 0).Take(count).ToList();
        return words.Count == 0 ? null : string.Join(' ', words).Trim(',', ';', ':', '.');
    }

    /// <summary>Ключевое слово как начало слова; короткие (≤ 3 букв) — только целым словом («газ» ≠ «газель»).</summary>
    private static bool HasKeyword(string folded, string key) =>
        Regex.IsMatch(folded, key.Length <= 3
            ? $@"(?<![\p{{L}}\d]){Regex.Escape(key)}(?![\p{{L}}\d])"
            : $@"(?<![\p{{L}}\d]){Regex.Escape(key)}");

    private static string? FindText(string folded, (string[] Keys, string Value)[] table)
    {
        foreach (var (keys, value) in table)
            if (keys.Any(k => HasKeyword(folded, k))) return value;
        return null;
    }

    private static VehicleCategory? FindCategory(string folded, (string[] Keys, VehicleCategory Value)[] table)
    {
        foreach (var (keys, value) in table)
            if (keys.Any(k => HasKeyword(folded, k))) return value;
        return null;
    }

    internal static FuelType? DetectFuel(string folded)
    {
        if (FuelKeys.Hybrid.Any(k => HasKeyword(folded, k))) return FuelType.Hybrid;
        if (FuelKeys.Electric.Any(k => HasKeyword(folded, k))) return FuelType.Electric;
        if (FuelKeys.Diesel.Any(k => HasKeyword(folded, k))) return FuelType.Diesel;
        var petrol = FuelKeys.Petrol.Any(k => HasKeyword(folded, k));
        var gas = FuelKeys.Gas.Any(k => HasKeyword(folded, k));
        if (petrol && gas) return FuelType.PetrolGas;
        if (petrol) return FuelType.Petrol;
        if (gas) return FuelType.Gas;
        return null;
    }

    private static string ToTitle(string s) =>
        CultureInfo.GetCultureInfo("ru-RU").TextInfo.ToTitleCase(s.ToLowerInvariant());

    private static RecognitionConfidence Lower(RecognitionConfidence c) =>
        c == RecognitionConfidence.Low ? c : (RecognitionConfidence)((int)c - 1);
}