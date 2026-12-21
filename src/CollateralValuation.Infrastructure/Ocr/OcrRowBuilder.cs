namespace CollateralValuation.Infrastructure.Ocr;

/// <summary>Слово, найденное OCR, с вершинами рамки: 0 — левый верх, 1 — правый верх, 2 — правый низ, 3 — левый низ.</summary>
public sealed record OcrWord(string Text, IReadOnlyList<(double X, double Y)> Vertices)
{
    /// <summary>Рамка, параллельная осям (как у Tesseract).</summary>
    public static OcrWord FromRect(string text, double x1, double y1, double x2, double y2) =>
        new(text, [(x1, y1), (x2, y1), (x2, y2), (x1, y2)]);
}

/// <summary>
/// Собирает слова в «визуальные строки» по вертикальной координате — подпись поля и значение,
/// стоящие на одной высоте, попадают в одну строку. Учитывает наклон / поворот снимка:
/// координаты поворачиваются на медианный угол слов. Общий для всех OCR-движков, без зависимостей.
/// </summary>
public static class OcrRowBuilder
{
    private sealed record Box(string Text, double X, double Y, double Height);

    public static List<string> Build(IReadOnlyList<OcrWord> input)
    {
        var raw = input.Where(w => !string.IsNullOrWhiteSpace(w.Text) && w.Vertices.Count >= 4).ToList();
        if (raw.Count == 0) return [];

        // Направление текста: вектор от вершины 0 к вершине 1 (верхний край слова)
        var angles = raw.Select(w => Math.Atan2(w.Vertices[1].Y - w.Vertices[0].Y, w.Vertices[1].X - w.Vertices[0].X))
            .OrderBy(a => a).ToList();
        var angle = angles[angles.Count / 2];
        var cos = Math.Cos(-angle);
        var sin = Math.Sin(-angle);

        var words = raw.Select(w =>
        {
            var pts = w.Vertices.Select(p => (X: p.X * cos - p.Y * sin, Y: p.X * sin + p.Y * cos)).ToList();
            var minY = pts.Min(p => p.Y);
            var maxY = pts.Max(p => p.Y);
            return new Box(w.Text.Trim(), pts.Min(p => p.X), (minY + maxY) / 2, Math.Max(1, maxY - minY));
        }).OrderBy(w => w.Y).ToList();

        var medianHeight = words.Select(w => w.Height).OrderBy(h => h).ElementAt(words.Count / 2);
        var rows = new List<List<Box>>();
        foreach (var w in words)
        {
            var row = rows.LastOrDefault();
            if (row is not null && Math.Abs(row.Average(r => r.Y) - w.Y) <= medianHeight * 0.55)
                row.Add(w);
            else
                rows.Add([w]);
        }

        return rows
            .Select(r => Join(r.OrderBy(w => w.X).ToList()))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
    }

    /// <summary>Слова через пробел; знаки препинания приклеиваем к предыдущему слову.</summary>
    private static string Join(List<Box> row)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var w in row)
        {
            var glue = w.Text.Length == 1 && ",.:;)".Contains(w.Text[0]);
            if (sb.Length > 0 && !glue) sb.Append(' ');
            sb.Append(w.Text);
        }
        return sb.ToString();
    }
}
