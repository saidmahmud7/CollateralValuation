using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace CollateralValuation.Infrastructure.Documents.OpenXml;

/// <summary>Индексы стилей ячеек (cellXfs в styles.xml).</summary>
public enum XStyle
{
    Default = 0,
    Text = 1,          // рамка, перенос, по центру
    TextBold = 2,      // рамка, жирный, перенос, по центру
    Int = 3,           // рамка, # ##0
    Money = 4,         // рамка, # ##0.00
    Percent = 5,       // рамка, 0%
    IntBold = 6,       // рамка, жирный, # ##0
    Title = 7,         // жирный 14pt по центру, без рамки
    Plain = 8,         // без рамки, перенос, слева
    Date = 9,          // dd.mm.yyyy
    Rate = 10,         // 0.0000
    Link = 11,         // рамка, синий подчёркнутый
    Label = 12,        // рамка, перенос, слева
    PlainBold = 13,    // без рамки, жирный, по центру, перенос
    Coef = 14          // рамка, 0.00
}

/// <summary>Минимальный генератор .xlsx (SpreadsheetML): значения, формулы, объединения, картинки, ссылки.</summary>
public class XlsxBuilder
{
    public class Sheet
    {
        internal readonly string Name;
        internal readonly SortedDictionary<int, SortedDictionary<int, string>> Cells = new();
        internal readonly Dictionary<int, double> ColWidths = new();
        internal readonly Dictionary<int, double> RowHeights = new();
        internal readonly List<string> Merges = new();
        internal readonly List<(int Col, int Row, byte[] Data, string Ext, long Cx, long Cy)> Images = new();
        internal readonly List<(string Ref, string Url)> Links = new();
        internal bool Landscape;

        internal Sheet(string name) => Name = name;

        public Sheet Width(int col, double width) { ColWidths[col] = width; return this; }
        public Sheet Height(int row, double points) { RowHeights[row] = points; return this; }
        public Sheet Merge(string range) { Merges.Add(range); return this; }
        public Sheet LandscapePage() { Landscape = true; return this; }

        public Sheet Text(string cellRef, string? text, XStyle style = XStyle.Text)
        {
            var (c, r) = Parse(cellRef);
            Put(c, r, $"<c r=\"{cellRef}\" s=\"{(int)style}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(text ?? string.Empty)}</t></is></c>");
            return this;
        }

        public Sheet Number(string cellRef, decimal? value, XStyle style = XStyle.Int)
        {
            var (c, r) = Parse(cellRef);
            Put(c, r, value is null
                ? $"<c r=\"{cellRef}\" s=\"{(int)style}\"/>"
                : $"<c r=\"{cellRef}\" s=\"{(int)style}\"><v>{value.Value.ToString(CultureInfo.InvariantCulture)}</v></c>");
            return this;
        }

        public Sheet Date(string cellRef, DateOnly date)
        {
            var serial = (date.ToDateTime(TimeOnly.MinValue) - new DateTime(1899, 12, 30)).TotalDays;
            return Number(cellRef, (decimal)serial, XStyle.Date);
        }

        /// <summary>Формула (англ. имена функций) + кэшированное значение, чтобы файл читался и без пересчёта.</summary>
        public Sheet Formula(string cellRef, string formula, decimal? cached, XStyle style = XStyle.Money)
        {
            var (c, r) = Parse(cellRef);
            var v = cached is null ? string.Empty : $"<v>{cached.Value.ToString(CultureInfo.InvariantCulture)}</v>";
            Put(c, r, $"<c r=\"{cellRef}\" s=\"{(int)style}\"><f>{SecurityElement.Escape(formula)}</f>{v}</c>");
            return this;
        }

        public Sheet Link(string cellRef, string url)
        {
            Text(cellRef, url, XStyle.Link);
            if (Uri.TryCreate(url, UriKind.Absolute, out _)) Links.Add((cellRef, url));
            return this;
        }

        /// <summary>Пустые ячейки со стилем (чтобы нарисовать рамку у объединённой области).</summary>
        public Sheet Fill(string fromRef, string toRef, XStyle style)
        {
            var (c1, r1) = Parse(fromRef);
            var (c2, r2) = Parse(toRef);
            for (var r = r1; r <= r2; r++)
            for (var c = c1; c <= c2; c++)
            {
                var row = Cells.TryGetValue(r, out var existing) ? existing : null;
                if (row is null || !row.ContainsKey(c))
                    Put(c, r, $"<c r=\"{Ref(c, r)}\" s=\"{(int)style}\"/>");
            }
            return this;
        }

        /// <summary>Картинка, привязанная к левому верхнему углу ячейки и вписанная в рамку (см).</summary>
        public Sheet Image(string cellRef, byte[] data, string contentType, double maxWidthCm, double maxHeightCm)
        {
            var (c, r) = Parse(cellRef);
            var (w, h, ext) = ImageInfo.Read(data, contentType);
            var (cx, cy) = ImageInfo.FitEmu(w, h, maxWidthCm, maxHeightCm);
            Images.Add((c, r, data, ext, cx, cy));
            return this;
        }

        private void Put(int col, int row, string xml)
        {
            if (!Cells.TryGetValue(row, out var cells)) Cells[row] = cells = new SortedDictionary<int, string>();
            cells[col] = xml;
        }
    }

    private readonly List<Sheet> _sheets = new();

    public Sheet AddSheet(string name)
    {
        var sheet = new Sheet(name.Length > 31 ? name[..31] : name);
        _sheets.Add(sheet);
        return sheet;
    }

    public static string Col(int index)   // 1 → A
    {
        var s = string.Empty;
        while (index > 0) { var m = (index - 1) % 26; s = (char)('A' + m) + s; index = (index - 1) / 26; }
        return s;
    }

    public static string Ref(int col, int row) => $"{Col(col)}{row}";

    public static (int Col, int Row) Parse(string cellRef)
    {
        var i = 0;
        var col = 0;
        while (i < cellRef.Length && char.IsLetter(cellRef[i])) { col = col * 26 + (char.ToUpperInvariant(cellRef[i]) - 'A' + 1); i++; }
        return (col, int.Parse(cellRef[i..], CultureInfo.InvariantCulture));
    }

    public byte[] Build()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var imageExts = _sheets.SelectMany(s => s.Images).Select(i => i.Ext).Distinct().ToList();
            var ct = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
                .Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
                .Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
            foreach (var e in imageExts) ct.Append($"<Default Extension=\"{e}\" ContentType=\"{ImageInfo.ContentTypeFor(e)}\"/>");
            ct.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>")
              .Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (var i = 1; i <= _sheets.Count; i++)
            {
                ct.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                if (_sheets[i - 1].Images.Count > 0)
                    ct.Append($"<Override PartName=\"/xl/drawings/drawing{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>");
            }
            ct.Append("</Types>");
            Write(zip, "[Content_Types].xml", ct.ToString());

            Write(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");

            var wb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
                .Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            for (var i = 1; i <= _sheets.Count; i++)
                wb.Append($"<sheet name=\"{SecurityElement.Escape(_sheets[i - 1].Name)}\" sheetId=\"{i}\" r:id=\"rId{i}\"/>");
            wb.Append("</sheets><calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>");
            Write(zip, "xl/workbook.xml", wb.ToString());

            var wbRels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (var i = 1; i <= _sheets.Count; i++)
                wbRels.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
            wbRels.Append($"<Relationship Id=\"rId{_sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
            Write(zip, "xl/_rels/workbook.xml.rels", wbRels.ToString());

            Write(zip, "xl/styles.xml", Styles);

            var imageCounter = 0;
            for (var i = 1; i <= _sheets.Count; i++)
                WriteSheet(zip, _sheets[i - 1], i, ref imageCounter);
        }
        return ms.ToArray();
    }

    private static void WriteSheet(ZipArchive zip, Sheet s, int index, ref int imageCounter)
    {
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">")
            .Append("<sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr>")
            .Append("<sheetViews><sheetView workbookViewId=\"0\" showGridLines=\"0\"/></sheetViews>")
            .Append("<sheetFormatPr defaultRowHeight=\"15\"/>");

        if (s.ColWidths.Count > 0)
        {
            xml.Append("<cols>");
            foreach (var (col, width) in s.ColWidths.OrderBy(x => x.Key))
                xml.Append($"<col min=\"{col}\" max=\"{col}\" width=\"{width.ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            xml.Append("</cols>");
        }

        xml.Append("<sheetData>");
        var rows = s.Cells.Keys.Union(s.RowHeights.Keys).OrderBy(x => x);
        foreach (var r in rows)
        {
            var ht = s.RowHeights.TryGetValue(r, out var h) ? $" ht=\"{h.ToString(CultureInfo.InvariantCulture)}\" customHeight=\"1\"" : string.Empty;
            xml.Append($"<row r=\"{r}\"{ht}>");
            if (s.Cells.TryGetValue(r, out var cells))
                foreach (var cell in cells.Values) xml.Append(cell);
            xml.Append("</row>");
        }
        xml.Append("</sheetData>");

        if (s.Merges.Count > 0)
        {
            xml.Append($"<mergeCells count=\"{s.Merges.Count}\">");
            foreach (var m in s.Merges) xml.Append($"<mergeCell ref=\"{m}\"/>");
            xml.Append("</mergeCells>");
        }

        var sheetRels = new List<string>();
        if (s.Links.Count > 0)
        {
            xml.Append("<hyperlinks>");
            foreach (var (cellRef, url) in s.Links)
            {
                var id = $"rIdL{sheetRels.Count + 1}";
                sheetRels.Add($"<Relationship Id=\"{id}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink\" Target=\"{SecurityElement.Escape(url)}\" TargetMode=\"External\"/>");
                xml.Append($"<hyperlink ref=\"{cellRef}\" r:id=\"{id}\"/>");
            }
            xml.Append("</hyperlinks>");
        }

        xml.Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>")
           .Append($"<pageSetup paperSize=\"9\" orientation=\"{(s.Landscape ? "landscape" : "portrait")}\" fitToWidth=\"1\" fitToHeight=\"0\"/>");

        if (s.Images.Count > 0)
        {
            sheetRels.Add($"<Relationship Id=\"rIdD1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing{index}.xml\"/>");
            xml.Append("<drawing r:id=\"rIdD1\"/>");

            var drawing = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
                .Append("<xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            var drawingRels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");

            var n = 0;
            foreach (var img in s.Images)
            {
                n++;
                imageCounter++;
                var media = $"image{imageCounter}.{img.Ext}";
                drawingRels.Append($"<Relationship Id=\"rIdI{n}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/{media}\"/>");
                drawing.Append("<xdr:oneCellAnchor>")
                    .Append($"<xdr:from><xdr:col>{img.Col - 1}</xdr:col><xdr:colOff>36000</xdr:colOff><xdr:row>{img.Row - 1}</xdr:row><xdr:rowOff>36000</xdr:rowOff></xdr:from>")
                    .Append($"<xdr:ext cx=\"{img.Cx}\" cy=\"{img.Cy}\"/>")
                    .Append($"<xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"{n + 1}\" name=\"Picture {n}\"/><xdr:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></xdr:cNvPicPr></xdr:nvPicPr>")
                    .Append($"<xdr:blipFill><a:blip r:embed=\"rIdI{n}\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill>")
                    .Append($"<xdr:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{img.Cx}\" cy=\"{img.Cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic>")
                    .Append("<xdr:clientData/></xdr:oneCellAnchor>");

                var entry = zip.CreateEntry($"xl/media/{media}", CompressionLevel.Fastest);
                using var es = entry.Open();
                es.Write(img.Data);
            }
            drawing.Append("</xdr:wsDr>");
            drawingRels.Append("</Relationships>");
            Write(zip, $"xl/drawings/drawing{index}.xml", drawing.ToString());
            Write(zip, $"xl/drawings/_rels/drawing{index}.xml.rels", drawingRels.ToString());
        }

        xml.Append("</worksheet>");
        Write(zip, $"xl/worksheets/sheet{index}.xml", xml.ToString());

        if (sheetRels.Count > 0)
            Write(zip, $"xl/worksheets/_rels/sheet{index}.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                string.Concat(sheetRels) + "</Relationships>");
    }

    private const string Styles =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<numFmts count=\"3\"><numFmt numFmtId=\"164\" formatCode=\"dd\\.mm\\.yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"0.0000\"/><numFmt numFmtId=\"166\" formatCode=\"0.00\"/></numFmts>" +
        "<fonts count=\"4\">" +
        "<font><sz val=\"11\"/><name val=\"Times New Roman\"/><family val=\"1\"/></font>" +
        "<font><b/><sz val=\"11\"/><name val=\"Times New Roman\"/><family val=\"1\"/></font>" +
        "<font><b/><sz val=\"14\"/><name val=\"Times New Roman\"/><family val=\"1\"/></font>" +
        "<font><u/><sz val=\"9\"/><color rgb=\"FF0563C1\"/><name val=\"Times New Roman\"/><family val=\"1\"/></font>" +
        "</fonts>" +
        "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
        "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
        "<border><left style=\"thin\"/><right style=\"thin\"/><top style=\"thin\"/><bottom style=\"thin\"/><diagonal/></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"15\">" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +                                                                                                        // 0 Default
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 1 Text
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 2 TextBold
        "<xf numFmtId=\"3\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 3 Int
        "<xf numFmtId=\"4\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 4 Money
        "<xf numFmtId=\"9\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 5 Percent
        "<xf numFmtId=\"3\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 6 IntBold
        "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 7 Title
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment horizontal=\"left\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 8 Plain
        "<xf numFmtId=\"164\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 9 Date
        "<xf numFmtId=\"165\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 10 Rate
        "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 11 Link
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"left\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 12 Label
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" + // 13 PlainBold
        "<xf numFmtId=\"166\" fontId=\"1\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" + // 14 Coef
        "</cellXfs>" +
        "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
        "</styleSheet>";

    private static void Write(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
        using var s = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        s.Write(content);
    }
}
