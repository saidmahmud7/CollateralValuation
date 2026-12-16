using System.IO.Compression;
using System.Security;
using System.Text;

namespace CollateralValuation.Infrastructure.Documents.OpenXml;

public enum Align { Left, Center, Right, Both }

public record DocCell(string Text, bool Bold = false, Align Align = Align.Left, string? Shade = null);

/// <summary>
/// Минимальный генератор .docx (WordprocessingML) без внешних пакетов:
/// абзацы, таблицы, картинки, разрывы страниц.
/// </summary>
public class DocxBuilder
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string WP = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string PIC = "http://schemas.openxmlformats.org/drawingml/2006/picture";

    private readonly StringBuilder _body = new();
    private readonly List<(string RelId, string Path, byte[] Data)> _images = new();
    private int _drawingId = 1;

    public string FontName { get; set; } = "Times New Roman";
    public int FontSizePt { get; set; } = 12;

    public DocxBuilder Paragraph(string text, bool bold = false, int? sizePt = null, Align align = Align.Left,
        int spaceAfterPt = 4, bool italic = false)
    {
        _body.Append("<w:p>").Append(ParagraphProps(align, spaceAfterPt));
        AppendRuns(text, bold, italic, sizePt);
        _body.Append("</w:p>");
        return this;
    }

    /// <summary>Абзац из нескольких фрагментов (например «Метка: » жирным + значение обычным).</summary>
    public DocxBuilder Mixed(Align align, params (string Text, bool Bold)[] parts)
    {
        _body.Append("<w:p>").Append(ParagraphProps(align, 4));
        foreach (var (text, bold) in parts) AppendRuns(text, bold, false, null);
        _body.Append("</w:p>");
        return this;
    }

    public DocxBuilder Heading(string text, int sizePt = 14, Align align = Align.Center) =>
        Paragraph(text, bold: true, sizePt: sizePt, align: align, spaceAfterPt: 8);

    public DocxBuilder Empty() => Paragraph(string.Empty);

    public DocxBuilder PageBreak()
    {
        _body.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>");
        return this;
    }

    /// <param name="widthsPct">Ширины колонок в процентах (сумма 100).</param>
    public DocxBuilder Table(IReadOnlyList<IReadOnlyList<DocCell>> rows, IReadOnlyList<int> widthsPct, bool borders = true, int? sizePt = null)
    {
        const int totalTwips = 9638; // ширина текста A4 при полях 2 / 1.5 см
        var border = borders ? "single" : "nil";
        _body.Append("<w:tbl><w:tblPr><w:tblW w:w=\"5000\" w:type=\"pct\"/><w:tblLayout w:type=\"fixed\"/>")
            .Append($"<w:tblBorders><w:top w:val=\"{border}\" w:sz=\"4\"/><w:left w:val=\"{border}\" w:sz=\"4\"/><w:bottom w:val=\"{border}\" w:sz=\"4\"/>")
            .Append($"<w:right w:val=\"{border}\" w:sz=\"4\"/><w:insideH w:val=\"{border}\" w:sz=\"4\"/><w:insideV w:val=\"{border}\" w:sz=\"4\"/></w:tblBorders>")
            .Append("<w:tblCellMar><w:left w:w=\"80\" w:type=\"dxa\"/><w:right w:w=\"80\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>");
        foreach (var w in widthsPct) _body.Append($"<w:gridCol w:w=\"{totalTwips * w / 100}\"/>");
        _body.Append("</w:tblGrid>");

        foreach (var row in rows)
        {
            _body.Append("<w:tr><w:trPr><w:cantSplit/></w:trPr>");
            for (var i = 0; i < row.Count; i++)
            {
                var cell = row[i];
                var width = totalTwips * widthsPct[Math.Min(i, widthsPct.Count - 1)] / 100;
                _body.Append($"<w:tc><w:tcPr><w:tcW w:w=\"{width}\" w:type=\"dxa\"/>");
                if (cell.Shade is not null) _body.Append($"<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"{cell.Shade}\"/>");
                _body.Append("<w:vAlign w:val=\"center\"/></w:tcPr><w:p>").Append(ParagraphProps(cell.Align, 0));
                AppendRuns(cell.Text, cell.Bold, false, sizePt);
                _body.Append("</w:p></w:tc>");
            }
            _body.Append("</w:tr>");
        }
        _body.Append("</w:tbl>");
        return Paragraph(string.Empty, spaceAfterPt: 2);
    }

    public DocxBuilder Image(byte[] data, string contentType, double maxWidthCm, double maxHeightCm, Align align = Align.Center)
    {
        var (w, h, ext) = ImageInfo.Read(data, contentType);
        var (cx, cy) = ImageInfo.FitEmu(w, h, maxWidthCm, maxHeightCm);
        var relId = $"rIdImg{_images.Count + 1}";
        var path = $"media/image{_images.Count + 1}.{ext}";
        _images.Add((relId, path, data));
        var id = _drawingId++;

        _body.Append("<w:p>").Append(ParagraphProps(align, 4)).Append("<w:r><w:drawing>")
            .Append($"<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{cx}\" cy=\"{cy}\"/>")
            .Append($"<wp:docPr id=\"{id}\" name=\"Picture {id}\"/>")
            .Append($"<wp:cNvGraphicFramePr><a:graphicFrameLocks xmlns:a=\"{A}\" noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>")
            .Append($"<a:graphic xmlns:a=\"{A}\"><a:graphicData uri=\"{PIC}\"><pic:pic xmlns:pic=\"{PIC}\">")
            .Append($"<pic:nvPicPr><pic:cNvPr id=\"{id}\" name=\"image{id}.{ext}\"/><pic:cNvPicPr/></pic:nvPicPr>")
            .Append($"<pic:blipFill><a:blip r:embed=\"{relId}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
            .Append($"<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>")
            .Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        return this;
    }

    public byte[] Build()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var exts = _images.Select(i => Path.GetExtension(i.Path).TrimStart('.')).Distinct();
            Write(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                string.Concat(exts.Select(e => $"<Default Extension=\"{e}\" ContentType=\"{ImageInfo.ContentTypeFor(e)}\"/>")) +
                "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
                "<Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/>" +
                "</Types>");

            Write(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
                "</Relationships>");

            Write(zip, "word/_rels/document.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rIdStyles\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                string.Concat(_images.Select(i =>
                    $"<Relationship Id=\"{i.RelId}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"{i.Path}\"/>")) +
                "</Relationships>");

            var size = FontSizePt * 2;
            Write(zip, "word/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                $"<w:styles xmlns:w=\"{W}\"><w:docDefaults><w:rPrDefault><w:rPr>" +
                $"<w:rFonts w:ascii=\"{FontName}\" w:hAnsi=\"{FontName}\" w:cs=\"{FontName}\" w:eastAsia=\"{FontName}\"/>" +
                $"<w:sz w:val=\"{size}\"/><w:szCs w:val=\"{size}\"/><w:lang w:val=\"ru-RU\"/></w:rPr></w:rPrDefault>" +
                "<w:pPrDefault><w:pPr><w:spacing w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults>" +
                "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/></w:style>" +
                "</w:styles>");

            Write(zip, "word/document.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                $"<w:document xmlns:w=\"{W}\" xmlns:r=\"{R}\" xmlns:wp=\"{WP}\"><w:body>" +
                _body +
                "<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/>" +
                "<w:pgMar w:top=\"850\" w:right=\"850\" w:bottom=\"850\" w:left=\"1418\" w:header=\"567\" w:footer=\"567\" w:gutter=\"0\"/>" +
                "</w:sectPr></w:body></w:document>");

            foreach (var (_, path, data) in _images)
            {
                var entry = zip.CreateEntry("word/" + path, CompressionLevel.Fastest);
                using var s = entry.Open();
                s.Write(data);
            }
        }
        return ms.ToArray();
    }

    private static string ParagraphProps(Align align, int spaceAfterPt)
    {
        var jc = align switch { Align.Center => "center", Align.Right => "right", Align.Both => "both", _ => "left" };
        return $"<w:pPr><w:spacing w:after=\"{spaceAfterPt * 20}\"/><w:jc w:val=\"{jc}\"/></w:pPr>";
    }

    private void AppendRuns(string text, bool bold, bool italic, int? sizePt)
    {
        var props = new StringBuilder();
        if (bold) props.Append("<w:b/><w:bCs/>");
        if (italic) props.Append("<w:i/>");
        if (sizePt is not null) props.Append($"<w:sz w:val=\"{sizePt * 2}\"/><w:szCs w:val=\"{sizePt * 2}\"/>");
        var rPr = props.Length > 0 ? $"<w:rPr>{props}</w:rPr>" : string.Empty;

        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            _body.Append("<w:r>").Append(rPr);
            if (i > 0) _body.Append("<w:br/>");
            _body.Append("<w:t xml:space=\"preserve\">").Append(SecurityElement.Escape(lines[i])).Append("</w:t></w:r>");
        }
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
        using var s = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        s.Write(content);
    }
}
