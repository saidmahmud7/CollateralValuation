using System.Globalization;
using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;
using CollateralValuation.Domain.Services;
using CollateralValuation.Infrastructure.Documents.OpenXml;

namespace CollateralValuation.Infrastructure.Documents;

/// <summary>Выходные документы: акт (Замимаи №1), расчётный лист Excel, отчёт для кредитного комитета.</summary>
public class DocumentGenerator : IDocumentGenerator
{
    private const string DocxType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly string[] TjMonths =
        { "январ", "феврал", "март", "апрел", "май", "июн", "июл", "август", "сентябр", "октябр", "ноябр", "декабр" };

    // ======================================================================
    // Расчётный лист (повторяет образец Excel из «Схема проекта, часть 2»)
    // ======================================================================
    public GeneratedFile BuildCalculationSheet(ValuationDocumentModel m)
    {
        var v = m.Valuation;
        var car = m.Case.Vehicle!;
        var analogs = v.Analogs.OrderBy(a => a.Order).ToList();
        var lastCol = 2 + analogs.Count;                       // B = залог, C.. = аналоги
        var last = XlsxBuilder.Col(lastCol);
        var digits = v.RoundingStep switch { 1 => 2, 10 => -1, 100 => -2, 1000 => -3, _ => -2 };

        var xlsx = new XlsxBuilder();
        var s = xlsx.AddSheet("Ҳисоб");
        s.Width(1, 32).Width(2, 20);
        for (var c = 3; c <= lastCol; c++) s.Width(c, 20);

        // Шапка: курс, коэффициент, дата, город
        s.Text("A1", "Қурби асъор", XStyle.PlainBold).Number("B1", v.UsdRate, XStyle.Rate).Date("C1", v.ValuationDate);
        s.Text("A2", "Коэффисиенти пардохтпазирӣ", XStyle.PlainBold).Number("B2", v.Coefficient, XStyle.Coef);
        s.Date("A3", v.ValuationDate).Text($"{last}3", v.City, XStyle.PlainBold);

        s.Merge($"A5:{last}5").Height(5, 30)
         .Text("A5", $"{car.Title} *VIN {car.Vin}* {car.PlateNumber}", XStyle.Title);

        // 7 — фото
        s.Height(7, 115).Text("A7", "Аналогҳо", XStyle.TextBold).Fill("B7", $"{last}7", XStyle.Text);
        if (m.CollateralPhoto is { } photo) s.Image("B7", photo.Content, photo.ContentType, 3.6, 3.9);
        for (var i = 0; i < analogs.Count; i++)
            if (m.AnalogPhotos.TryGetValue(analogs[i].Id, out var ap))
                s.Image(XlsxBuilder.Ref(3 + i, 7), ap.Content, ap.ContentType, 3.6, 3.9);

        // 8–13 — описание
        s.Height(8, 45).Text("A8", "Манбаи маълумот", XStyle.Label).Text("B8", "Залог (объекти баҳодиҳӣ)", XStyle.Text);
        s.Text("A9", "Марка, модел", XStyle.Label).Text("B9", car.Title, XStyle.TextBold);
        s.Height(10, 30).Text("A10", "Ҳаҷми муҳаррик, куб.см. / сӯзишворӣ", XStyle.Label).Text("B10", EngineText(car.EngineVolumeCc, car.FuelType));
        s.Text("A11", "Соли барориш", XStyle.Label).Number("B11", car.Year, XStyle.Text);
        s.Height(12, 30).Text("A12", "Масофа/соат, км/моточас", XStyle.Label).Number("B12", car.Mileage, XStyle.Int);
        s.Text("A13", "Ҳолати ҳозира", XStyle.Label).Text("B13", ConditionTj(car.Condition));

        for (var i = 0; i < analogs.Count; i++)
        {
            var a = analogs[i];
            var col = XlsxBuilder.Col(3 + i);
            s.Link($"{col}8", a.Url)
             .Text($"{col}9", a.Title, XStyle.TextBold)
             .Text($"{col}10", EngineText(a.EngineVolumeCc, a.FuelType))
             .Number($"{col}11", a.Year, XStyle.Text)
             .Number($"{col}12", a.Mileage, XStyle.Int)
             .Text($"{col}13", ConditionTj(a.Condition));
        }

        // 14–29 — цены и корректировки (формулы как в образце)
        var labels = new (int Row, string Text)[]
        {
            (14, "Нархи пешниҳод ба сомонӣ"), (15, "Нархи пешниҳод ба доллар USD"),
            (16, "Ислоҳ барои шартҳои фурӯш, %"), (17, "Арзиши тасҳеҳшуда ба сомонӣ"),
            (18, "Ислоҳ барои соли барориш, %"), (19, "Арзиши тасҳеҳшуда, сомонӣ"),
            (20, "Ислоҳ барои ҳолати ҳозира, %"), (21, "Арзиши тасҳеҳшуда, сомонӣ"),
            (22, "Ислоҳ барои ҳаҷми муҳаррик, %"), (23, "Арзиши тасҳеҳшуда, сомонӣ"),
            (24, "Ислоҳ барои хусусиятҳои технологӣ, %"), (25, "Арзиши тасҳеҳшуда, сомонӣ"),
            (26, "Ислоҳ барои намуди кузов, %"), (27, "Арзиши тасҳеҳшуда, сомонӣ"),
            (28, "Ислоҳ барои масофа (километр), %"), (29, "Арзиши тасҳеҳшуда, сомонӣ")
        };
        foreach (var (lr, text) in labels)
        {
            s.Text($"A{lr}", text, lr is 14 or 15 ? XStyle.TextBold : XStyle.Label).Fill($"B{lr}", $"B{lr}", XStyle.Text);
            if (lr >= 16) s.Height(lr, 28);
        }

        for (var i = 0; i < analogs.Count; i++)
        {
            var a = analogs[i];
            var c = XlsxBuilder.Col(3 + i);
            var adj = a.Adjustments.InOrder();
            var steps = new decimal?[] { a.AfterSaleConditions, a.AfterYear, a.AfterCondition, a.AfterEngine, a.AfterTechnical, a.AfterBody, a.AdjustedPriceTjs };

            s.Number($"{c}14", a.PriceTjs, XStyle.IntBold)
             .Formula($"{c}15", $"{c}14/$B$1", a.PriceUsd, XStyle.IntBold);

            for (var k = 0; k < 7; k++)
            {
                var adjRow = 16 + k * 2;
                var valRow = adjRow + 1;
                var prevRow = k == 0 ? 14 : adjRow - 1;
                s.Number($"{c}{adjRow}", adj[k].Percent / 100m, XStyle.Percent)
                 .Formula($"{c}{valRow}", $"{c}{prevRow}*(1+{c}{adjRow})", steps[k], XStyle.Money);
            }
        }

        // 30–33 — итог
        var range = $"C29:{last}29";
        s.Height(30, 30).Text("A30", "Нархи одилона, сомонӣ", XStyle.TextBold)
         .Formula("B30", $"ROUND(AVERAGE({range}),{digits})", v.FairValueTjs, XStyle.IntBold);
        s.Height(31, 22).Text("A31", "Нарх, USD", XStyle.TextBold)
         .Formula("B31", $"ROUND(B30/B1,{digits})", v.FairValueUsd, XStyle.IntBold);
        s.Height(32, 30).Text("A32", "Нархи гарав, сомонӣ", XStyle.TextBold)
         .Formula("B32", "ROUND(B30*B2,2)", v.CollateralValueTjs, XStyle.IntBold);
        s.Height(33, 22).Text("A33", "Нарх, USD", XStyle.TextBold)
         .Formula("B33", "ROUND(B32/B1,2)", v.CollateralValueUsd, XStyle.IntBold);

        // 34 — текст о курсе НБТ
        s.Merge($"A34:{last}34").Height(34, 36)
         .Text("A34", NbtText(v.ValuationDate, v.UsdRate), XStyle.PlainBold);

        // 35–38 — суммы прописью (п. 23)
        var row = 35;
        foreach (var (label, value, cur) in new[]
                 {
                     ("Нархи одилона", v.FairValueTjs, Currency.Tjs), ("Нархи одилона", v.FairValueUsd, Currency.Usd),
                     ("Нархи гарав", v.CollateralValueTjs, Currency.Tjs), ("Нархи гарав", v.CollateralValueUsd, Currency.Usd)
                 })
        {
            if (value is null) continue;
            s.Merge($"A{row}:{last}{row}").Height(row, 30)
             .Text($"A{row}", $"{label}: {Fmt(value.Value)} ({NumberToWords.MoneyTajik(value.Value, cur)})", XStyle.Plain);
            row++;
        }

        if (v.CoefficientIsManual)
        {
            s.Merge($"A{row}:{last}{row}").Height(row, 45)
             .Text($"A{row}", $"Коэффисиент {v.Coefficient} (дар ҷадвал: {v.BaseCoefficient?.ToString(CultureInfo.InvariantCulture) ?? "X"}). Асоснок: {v.CoefficientJustification}", XStyle.Plain);
            row++;
        }

        row++;
        s.Text($"A{row}", "Баҳодиҳанда (МБГ):", XStyle.Plain).Text($"B{row}", v.Appraiser.FullName, XStyle.Plain);
        s.Text($"A{row + 1}", "Тасдиқ кард:", XStyle.Plain).Text($"B{row + 1}", v.ApprovedBy?.FullName ?? "________________", XStyle.Plain);

        // Лист 2 — скриншоты (доказательство источника цены)
        var shots = xlsx.AddSheet("Скриншотҳо").LandscapePage();
        shots.Width(1, 120);
        shots.Text("A1", "Скриншотҳои манбаи маълумот дар бораи нарх", XStyle.Title).Height(1, 24);
        var r = 3;
        if (m.Screenshots.Count == 0)
            shots.Text("A3", "Скриншотҳо замима нашудаанд.", XStyle.Plain);
        foreach (var shot in m.Screenshots)
        {
            shots.Text($"A{r}", shot.Title, XStyle.PlainBold);
            if (shot.Url is not null) shots.Link($"A{r + 1}", shot.Url);
            shots.Image($"A{r + 2}", shot.Image.Content, shot.Image.ContentType, 22, 12);
            r += 2 + 25;   // ~12 см картинка ≈ 23 строки по 15pt
        }

        return new GeneratedFile(xlsx.Build(), $"Расчёт_{v.Number}.xlsx", XlsxType);
    }

    // ======================================================================
    // Санади муайянкунии арзиши гарав (Замимаи №1)
    // ======================================================================
    public GeneratedFile BuildAct(ValuationDocumentModel m)
    {
        var v = m.Valuation;
        var c = m.Case;
        var car = c.Vehicle!;
        var d = new DocxBuilder();

        d.Paragraph($"Замимаи №1\nба Сиёсати гарави {m.BankName}", sizePt: 10, align: Align.Right);
        d.Heading($"САНАДИ МУАЙЯНКУНИИ АРЗИШИ ГАРАВ № {v.Number}");
        d.Table(new[]
        {
            Row(new DocCell($"ш. {v.City}"), new DocCell(TjDate(v.ValuationDate), Align: Align.Right))
        }, new[] { 50, 50 }, borders: false);

        d.Paragraph(
            $"Баҳодиҳанда (МБГ) {v.Appraiser.FullName} бо иштироки мутахассиси қарзӣ {c.CreditExpert.FullName} " +
            $"дар асоси маълумоти муоина, нархҳои бозории аналогҳо (somon.tj) ва қурби расмии Бонки миллии Тоҷикистон " +
            $"арзиши одилона ва арзиши гаравии амволи зеринро муайян намуд.", align: Align.Both, spaceAfterPt: 8);

        d.Paragraph("1. Воҳиди сохторӣ ва гаравдиҳанда", bold: true);
        d.Table(new[]
        {
            Row(L("Воҳиди сохторӣ"), new DocCell($"{c.Branch.Code} — {c.Branch.Name}")),
            Row(L("Суроға"), new DocCell(Join(c.Branch.City, c.Branch.District, c.Branch.Street))),
            Row(L("Директори воҳид"), new DocCell(Join(c.Branch.DirectorFullName, c.Branch.DirectorPhone))),
            Row(L("Мутахассиси қарзӣ"), new DocCell(Join(c.CreditExpert.FullName, c.CreditExpert.Position, c.CreditExpert.Phone))),
            Row(L("Гаравдиҳанда"), new DocCell(c.Pledgor.FullName, Bold: true)),
            Row(L("Телефони гаравдиҳанда"), new DocCell(c.Pledgor.Phone)),
        }, new[] { 35, 65 });

        d.Paragraph("2. Тавсифи амволи гаравӣ", bold: true);
        d.Table(new[]
        {
            Row(L("Намуди нақлиёт"), new DocCell(EnumTitles.Title(car.Category))),
            Row(L("Тамға ва модел"), new DocCell(car.Title, Bold: true)),
            Row(L("Соли истеҳсол"), new DocCell(car.Year.ToString(CultureInfo.InvariantCulture))),
            Row(L("Навъи сӯзишворӣ"), new DocCell(FuelTj(car.FuelType))),
            Row(L("Ҳаҷми муҳаррик, см³"), new DocCell(car.EngineVolumeCc?.ToString(CultureInfo.InvariantCulture) ?? "—")),
            Row(L("Масофаи тайшуда"), new DocCell($"{Fmt(car.Mileage)} {(car.MileageUnit == MileageUnit.Kilometers ? "км" : "моточас")}")),
            Row(L("VIN"), new DocCell(car.Vin ?? "—")),
            Row(L("Рақами давлатӣ"), new DocCell(car.PlateNumber ?? "—")),
            Row(L("Ранг"), new DocCell(car.Color ?? "—")),
            Row(L("Рақами шиносномаи техникӣ"), new DocCell(car.TechPassportNumber ?? "—")),
            Row(L("Ҳолати техникӣ"), new DocCell($"{ConditionTj(car.Condition)}; {EnumTitles.Title(car.DamageLevel)}")),
            Row(L("Ҷойгиршавӣ (геолокатсия)"), new DocCell(car.Latitude is null ? "—" : $"{car.Latitude:0.000000}, {car.Longitude:0.000000}")),
        }, new[] { 35, 65 });

        if (m.CollateralPhoto is { } photo) d.Image(photo.Content, photo.ContentType, 9, 6.5);

        d.Paragraph("3. Аналогҳо (somon.tj)", bold: true);
        var analogRows = new List<IReadOnlyList<DocCell>>
        {
            Row(H("№"), H("Тамға, модел"), H("Сол"), H("Масофа"), H("Нарх, сомонӣ"), H("Нархи тасҳеҳшуда, сомонӣ"))
        };
        analogRows.AddRange(v.Analogs.OrderBy(a => a.Order).Select(a => Row(
            new DocCell(a.Order.ToString(CultureInfo.InvariantCulture), Align: Align.Center), new DocCell(a.Title),
            new DocCell(a.Year.ToString(CultureInfo.InvariantCulture), Align: Align.Center), new DocCell(Fmt(a.Mileage), Align: Align.Center),
            new DocCell(Fmt(a.PriceTjs), Align: Align.Right), new DocCell(Fmt(a.AdjustedPriceTjs), Align: Align.Right))));
        d.Table(analogRows, new[] { 6, 34, 10, 14, 17, 19 }, sizePt: 10);

        d.Paragraph("4. Натиҷаи баҳодиҳӣ", bold: true);
        d.Table(new[]
        {
            Row(L($"Қурби расмии БМТ ба {v.ValuationDate:dd.MM.yyyy}"), new DocCell($"1 USD = {FmtRate(v.UsdRate)} сомонӣ")),
            Row(L("Арзиши одилона (бозорӣ), сомонӣ"), Money(v.FairValueTjs, Currency.Tjs)),
            Row(L("Арзиши одилона, USD"), Money(v.FairValueUsd, Currency.Usd)),
            Row(L("Коэффисиенти пардохтпазирӣ"), new DocCell(CoefText(v))),
            Row(L("Арзиши гаравӣ, сомонӣ"), Money(v.CollateralValueTjs, Currency.Tjs, bold: true)),
            Row(L("Арзиши гаравӣ, USD"), Money(v.CollateralValueUsd, Currency.Usd)),
        }, new[] { 40, 60 });

        d.Paragraph(m.StopFactorCheck.Count == 0
            ? "Омилҳои манъкунанда (банди 15-и Сиёсат): ошкор нашуданд."
            : "Омилҳои манъкунанда: " + string.Join("; ", m.StopFactorCheck), italic: true, spaceAfterPt: 10);

        d.Paragraph("5. Имзоҳо", bold: true);
        d.Table(new[]
        {
            Row(H("Вазифа"), H("Ному насаб"), H("Имзо")),
            Row(new DocCell("Баҳодиҳанда (МБГ)"), new DocCell(v.Appraiser.FullName), new DocCell("")),
            Row(new DocCell("Роҳбари воҳиди қарзӣ"), new DocCell(v.ApprovedBy?.FullName ?? ""), new DocCell("")),
            Row(new DocCell("Мутахассиси қарзӣ"), new DocCell(c.CreditExpert.FullName), new DocCell("")),
            Row(new DocCell("Гаравдиҳанда (бо арзиши муайяншуда розӣ ҳастам)"), new DocCell(c.Pledgor.FullName), new DocCell("")),
        }, new[] { 40, 35, 25 });

        return new GeneratedFile(d.Build(), $"Санад_{v.Number}.docx", DocxType);
    }

    // ======================================================================
    // Отчёт для кредитного комитета
    // ======================================================================
    public GeneratedFile BuildCommitteeReport(ValuationDocumentModel m)
    {
        var v = m.Valuation;
        var c = m.Case;
        var car = c.Vehicle!;
        var analogs = v.Analogs.OrderBy(a => a.Order).ToList();
        var d = new DocxBuilder { FontSizePt = 11 };

        d.Paragraph(m.BankName, bold: true, align: Align.Center);
        d.Heading("ОТЧЁТ ОБ ОЦЕНКЕ ЗАЛОГА\nдля кредитного комитета");

        d.Paragraph("1. Общие сведения", bold: true);
        d.Table(new[]
        {
            Row(L("Залоговое дело"), new DocCell(c.Number)),
            Row(L("Оценка"), new DocCell($"{v.Number}{(v.IsRevaluation ? " (переоценка)" : "")} от {v.ValuationDate:dd.MM.yyyy}, г. {v.City}")),
            Row(L("Статус"), new DocCell(EnumTitles.Title(v.Status))),
            Row(L("Подразделение"), new DocCell($"{c.Branch.Code} — {c.Branch.Name}, директор {c.Branch.DirectorFullName}")),
            Row(L("Кредитный эксперт"), new DocCell(Join(c.CreditExpert.FullName, c.CreditExpert.Position, c.CreditExpert.Phone))),
            Row(L("Оценщик (МБГ)"), new DocCell(v.Appraiser.FullName)),
            Row(L("Согласовал"), new DocCell(v.ApprovedBy is null ? "—" : $"{v.ApprovedBy.FullName}, {ToLocal(v.ApprovedAt)}")),
            Row(L("Залогодатель"), new DocCell($"{c.Pledgor.FullName}, тел. {c.Pledgor.Phone}")),
        }, new[] { 30, 70 });

        d.Paragraph("2. Объект оценки", bold: true);
        d.Table(new[]
        {
            Row(L("ТС"), new DocCell($"{car.Title}, {car.Year} г.в., {EnumTitles.Title(car.Category)}")),
            Row(L("Страна производителя"), new DocCell(EnumTitles.Title(car.CountryGroup))),
            Row(L("Двигатель / топливо"), new DocCell(car.EngineVolumeCc is null
                ? EnumTitles.Title(car.FuelType)
                : $"{car.EngineVolumeCc.Value.ToString(CultureInfo.InvariantCulture)} см³, {EnumTitles.Title(car.FuelType)}")),
            Row(L("Пробег"), new DocCell($"{Fmt(car.Mileage)} {EnumTitles.Title(car.MileageUnit)}")),
            Row(L("VIN / госномер"), new DocCell($"{car.Vin} / {car.PlateNumber}")),
            Row(L("Техпаспорт"), new DocCell($"№ {car.TechPassportNumber}; VIN по техпаспорту: {car.TechPassportVin ?? "—"}")),
            Row(L("Состояние"), new DocCell($"{EnumTitles.Title(car.Condition)}, {EnumTitles.Title(car.DamageLevel)}")),
        }, new[] { 30, 70 });

        d.Paragraph("3. Проверка стоп-факторов (п. 15 политики)", bold: true);
        d.Paragraph(m.StopFactorCheck.Count == 0 ? "Стоп-факторы не выявлены." : string.Join("\n", m.StopFactorCheck.Select(x => "• " + x)));

        d.Paragraph("4. Аналоги и корректировки", bold: true);
        var widths = new List<int> { 28 };
        var each = 72 / Math.Max(1, analogs.Count);
        widths.AddRange(analogs.Select(_ => each));
        var rows = new List<IReadOnlyList<DocCell>>
        {
            Row(new[] { H("Показатель") }.Concat(analogs.Select(a => H($"Аналог {a.Order}"))).ToArray()),
            Row(new[] { L("Источник") }.Concat(analogs.Select(a => new DocCell(a.Url))).ToArray()),
            Row(new[] { L("Марка, модель, год") }.Concat(analogs.Select(a => new DocCell($"{a.Title}, {a.Year}"))).ToArray()),
            Row(new[] { L("Пробег") }.Concat(analogs.Select(a => new DocCell(Fmt(a.Mileage), Align: Align.Center))).ToArray()),
            Row(new[] { L("Состояние") }.Concat(analogs.Select(a => new DocCell(EnumTitles.Title(a.Condition), Align: Align.Center))).ToArray()),
            Row(new[] { L("Цена, сомони") }.Concat(analogs.Select(a => new DocCell(Fmt(a.PriceTjs), true, Align.Center))).ToArray()),
        };
        foreach (AdjustmentType t in Enum.GetValues<AdjustmentType>())
            rows.Add(Row(new[] { L($"{EnumTitles.Title(t)}, %") }
                .Concat(analogs.Select(a => new DocCell(Pct(a.Adjustments.Get(t)), Align: Align.Center))).ToArray()));
        rows.Add(Row(new[] { new DocCell("Скорр. стоимость, сомони", true) }
            .Concat(analogs.Select(a => new DocCell(Fmt(a.AdjustedPriceTjs), true, Align.Center))).ToArray()));
        d.Table(rows, widths, sizePt: 9);

        d.Paragraph("5. Результат", bold: true);
        d.Table(new[]
        {
            Row(L("Курс НБТ"), new DocCell($"{FmtRate(v.UsdRate)} ({(v.RateSource is null ? "—" : EnumTitles.Title(v.RateSource.Value))})")),
            Row(L("Среднее скорр. значение"), new DocCell(Fmt(v.AverageAdjustedPriceTjs) + " сомони")),
            Row(L("Справедливая стоимость"), new DocCell($"{Fmt(v.FairValueTjs)} сомони ({NumberToWords.MoneyRussian(v.FairValueTjs ?? 0, Currency.Tjs)}) / {Fmt(v.FairValueUsd)} USD", true)),
            Row(L("Коэффициент пардохтпазирӣ"), new DocCell(CoefText(v) + (v.CoefficientIsManual
                ? $"\nОбоснование: {v.CoefficientJustification}\nФакторы: {string.Join(", ", v.JustificationFactors.Select(f => EnumTitles.Title(f)))}"
                : ""))),
            Row(L("Залоговая стоимость"), new DocCell($"{Fmt(v.CollateralValueTjs)} сомони ({NumberToWords.MoneyRussian(v.CollateralValueTjs ?? 0, Currency.Tjs)}) / {Fmt(v.CollateralValueUsd)} USD ({NumberToWords.MoneyRussian(v.CollateralValueUsd ?? 0, Currency.Usd)})", true)),
        }, new[] { 30, 70 });

        d.Paragraph("6. Согласование и мониторинг", bold: true);
        d.Paragraph($"Подпись залогодателя: {(v.PledgorConsentSigned ? "получена " + ToLocal(v.PledgorConsentAt) : "нет")}.");
        d.Paragraph($"Оформление залога: {(v.PledgeRegisteredAt is null ? "не выполнено" : "выполнено " + ToLocal(v.PledgeRegisteredAt))}.");        d.Paragraph($"Мониторинг (п. 27): переоценка каждые {(c.IsProblemLoan ? "3 месяца (проблемный кредит)" : "12 месяцев с выездом МБГ")}" +
                    (c.NextRevaluationDate is null ? "." : $", следующая — {c.NextRevaluationDate:dd.MM.yyyy}."));

        d.Empty();
        d.Table(new[]
        {
            Row(new DocCell("Оценщик (МБГ)"), new DocCell(v.Appraiser.FullName), new DocCell("_____________")),
            Row(new DocCell("Руководитель кредитного подразделения"), new DocCell(v.ApprovedBy?.FullName ?? ""), new DocCell("_____________")),
        }, new[] { 40, 35, 25 }, borders: false);

        return new GeneratedFile(d.Build(), $"Отчёт_КК_{v.Number}.docx", DocxType);
    }

    // ---------------- helpers ----------------

    private static IReadOnlyList<DocCell> Row(params DocCell[] cells) => cells;
    private static DocCell L(string text) => new(text, false, Align.Left, "F2F2F2");
    private static DocCell H(string text) => new(text, true, Align.Center, "D9E2F3");

    private static DocCell Money(decimal? value, Currency currency, bool bold = false) =>
        value is null ? new DocCell("—") : new DocCell($"{Fmt(value)}\n({NumberToWords.MoneyTajik(value.Value, currency)})", bold);

    private static string CoefText(VehicleValuation v) =>
        $"{v.Coefficient?.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')}" +
        (v.CoefficientIsManual ? $" (дастӣ; дар ҷадвал: {v.BaseCoefficient?.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') ?? "X"})" : " (аз ҷадвал)");

    /// <summary>149400 → «149 400», 139500.5 → «139 500,50».</summary>
    public static string Fmt(decimal? value)
    {
        if (value is null) return "—";
        var format = value.Value == Math.Truncate(value.Value) ? "#,##0" : "#,##0.00";
        return value.Value.ToString(format, CultureInfo.InvariantCulture).Replace(',', ' ').Replace('.', ',');
    }

    private static string Fmt(int value) => Fmt((decimal)value);

    private static string FmtRate(decimal? rate) => rate?.ToString("0.0000", CultureInfo.InvariantCulture).Replace('.', ',') ?? "—";

    private static string Pct(decimal value) => (value > 0 ? "+" : "") + value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') + "%";

    private static string TjDate(DateOnly d) => $"«{d.Day:00}» {TjMonths[d.Month - 1]}и {d.Year} сол";

    private static string NbtText(DateOnly d, decimal? rate) =>
        $"Бонки миллии Тоҷикистон бо мақсади баҳисобгирии муҳосибӣ ва пардохтҳои гумрукӣ аз {d.Day} {TjMonths[d.Month - 1]} {d.Year} сол.\n" +
        $"Қурби расмии асъори хориҷӣ ва сомонӣ: 1 доллар США – {FmtRate(rate)} сомонӣ.";

    private static string ConditionTj(VehicleCondition c) => c switch
    {
        VehicleCondition.New => "дар ҳолати нав",
        VehicleCondition.Average => "дар ҳолати миёна",
        _ => "дар ҳолати кӯҳна"
    };

    private static string FuelTj(FuelType f) => f switch
    {
        FuelType.Petrol => "Бензин",
        FuelType.Diesel => "Дизел",
        FuelType.Gas => "Газ",
        FuelType.PetrolGas => "Бензин/газ",
        FuelType.Hybrid => "Гибрид",
        _ => "Мошини барқӣ"
    };

    private static string EngineText(int? cc, FuelType fuel) =>
        fuel == FuelType.Electric ? "Мошини барқӣ" : $"{cc?.ToString(CultureInfo.InvariantCulture) ?? "—"} / {FuelTj(fuel)}";

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string ToLocal(DateTime? utc) => utc is null ? "—" : utc.Value.Add(AppClock.Offset).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}
