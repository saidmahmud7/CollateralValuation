using System.Collections.Concurrent;
using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Services.TechPassport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tesseract;

namespace CollateralValuation.Infrastructure.Ocr;

public class TesseractOptions
{
    /// <summary>Папка с языковыми моделями (*.traineddata). Относительный путь — от папки приложения (bin).</summary>
    public string TessDataPath { get; set; } = "tessdata";

    /// <summary>Языки: русский + таджикский + английский (латиница в VIN, марках).</summary>
    public string Languages { get; set; } = "rus+tgk+eng";

    /// <summary>Сколько распознаваний одновременно (каждое — отдельный экземпляр Tesseract в памяти, ~100–200 МБ).</summary>
    public int MaxParallel { get; set; } = 2;

    /// <summary>Если текст читается плохо — пробовать повернуть фото на 90/180/270°.</summary>
    public bool AutoRotate { get; set; } = true;

    /// <summary>Длинная сторона изображения перед распознаванием, px (≈ 300 dpi для карточки техпаспорта).</summary>
    public int TargetLongSide { get; set; } = 3000;

    /// <summary>Слова с уверенностью ниже этого порога (0–100) отбрасываются как мусор.</summary>
    public int MinWordConfidence { get; set; } = 20;

    public int PdfMaxPages { get; set; } = 2;
    public int PdfRenderWidth { get; set; } = 2480;
    public int PdfRenderHeight { get; set; } = 3508;
}

/// <summary>
/// Локальное распознавание техпаспорта через Tesseract OCR. Данные клиента не покидают сервер,
/// интернет и оплата не нужны. Нужна папка tessdata с rus/tgk/eng.traineddata (лежит в проекте Web).
/// </summary>
public sealed class TesseractTechPassportOcr : ITechPassportOcr, IDisposable
{
    private readonly TesseractOptions _options;
    private readonly ILogger<TesseractTechPassportOcr> _logger;
    private readonly string _dataPath;
    private readonly ConcurrentBag<TesseractEngine> _engines = new();
    private readonly SemaphoreSlim _gate;

    public TesseractTechPassportOcr(IOptions<TesseractOptions> options, ILogger<TesseractTechPassportOcr> logger)
    {
        _options = options.Value;
        _logger = logger;
        _dataPath = Path.IsPathRooted(_options.TessDataPath)
            ? _options.TessDataPath
            : Path.Combine(AppContext.BaseDirectory, _options.TessDataPath);
        _gate = new SemaphoreSlim(Math.Max(1, _options.MaxParallel));
    }

    public string Provider => "Tesseract OCR (локально)";

    public bool IsConfigured =>
        Directory.Exists(_dataPath) &&
        _options.Languages.Split('+', StringSplitOptions.RemoveEmptyEntries)
            .All(l => File.Exists(Path.Combine(_dataPath, $"{l}.traineddata")));

    public async Task<OcrResult> RecognizeAsync(OcrSource source, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new ServiceUnavailableException(
                $"Tesseract не настроен: в папке «{_dataPath}» нет файлов {_options.Languages.Replace("+", ", ")}.traineddata.");

        var images = OcrImageTools.IsPdf(source.ContentType, source.FileName)
            ? OcrImageTools.RenderPdf(source.Content, _options.PdfRenderWidth, _options.PdfRenderHeight, _options.PdfMaxPages)
            : [source.Content];
        _logger.LogInformation("OCR техпаспорта (Tesseract): {File}, страниц: {Count}", source.FileName, images.Count);

        var texts = new List<string>();
        var rows = new List<string>();
        foreach (var image in images)
        {
            ct.ThrowIfCancellationRequested();
            var prepared = OcrImageTools.PrepareForTesseract(image, _options.TargetLongSide);

            await _gate.WaitAsync(ct);
            try
            {
                var page = await Task.Run(() => RecognizePage(prepared), ct);
                texts.Add(page.Text);
                rows.AddRange(page.Rows);
            }
            finally
            {
                _gate.Release();
            }
        }

        var text = string.Join("\n", texts).Trim();
        _logger.LogInformation("OCR завершён: {Chars} символов, {Rows} строк", text.Length, rows.Count);
        return new OcrResult(text, rows);
    }

    // ------------------------------------------------------------------ Tesseract

    private sealed record PageResult(string Text, List<OcrWord> Words, List<string> Rows, float MeanConfidence, int GoodWords, int Fields, int Rotation)
    {
        /// <summary>Главное — сколько полей техпаспорта нашлось; при равенстве — сколько уверенно прочитанных слов.</summary>
        public int Score => Fields * 1000 + GoodWords;
    }

    private PageResult RecognizePage(byte[] png)
    {
        var engine = RentEngine();
        try
        {
            using var pix = Pix.LoadFromMemory(png);
            var best = Run(engine, pix, 0);

            // Фото «боком» или вверх ногами: если полей почти не нашлось — пробуем другие повороты
            // и берём тот, где распознаётся больше полей техпаспорта (уверенность OCR тут обманчива).
            if (_options.AutoRotate && best.Fields < 4)
            {
                using var r90 = pix.Rotate90(1);
                using var r180 = r90.Rotate90(1);
                using var r270 = pix.Rotate90(-1);
                foreach (var (rotated, degrees) in new[] { (r90, 90), (r270, 270), (r180, 180) })
                {
                    var candidate = Run(engine, rotated, degrees);
                    if (candidate.Score > best.Score) best = candidate;
                    if (best.Fields >= 6) break;   // явно нашли правильную ориентацию
                }
                if (best.Rotation != 0)
                    _logger.LogInformation("Tesseract: изображение повернуто на {Degrees}°", best.Rotation);
            }

            _logger.LogInformation("Tesseract: уверенность {Confidence:P0}, слов {Words}, полей {Fields}", best.MeanConfidence, best.Words.Count, best.Fields);
            return best;
        }
        catch (TesseractException ex)
        {
            _logger.LogError(ex, "Ошибка Tesseract");
            throw new ExternalServiceException("Ошибка локального распознавания (Tesseract): " + ex.Message, ex);
        }
        finally
        {
            _engines.Add(engine);
        }
    }

    private PageResult Run(TesseractEngine engine, Pix pix, int rotation)
    {
        using var page = engine.Process(pix, PageSegMode.Auto);
        var text = page.GetText() ?? string.Empty;
        var mean = page.GetMeanConfidence();

        var words = new List<OcrWord>();
        var good = 0;
        using var iterator = page.GetIterator();
        iterator.Begin();
        do
        {
            var word = iterator.GetText(PageIteratorLevel.Word);
            if (string.IsNullOrWhiteSpace(word)) continue;
            var confidence = iterator.GetConfidence(PageIteratorLevel.Word);
            if (confidence < _options.MinWordConfidence) continue;
            if (!iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var box)) continue;

            if (confidence >= 60 && word.Count(char.IsLetterOrDigit) >= 2) good++;
            words.Add(ToWord(iterator, word.Trim(), box));
        } while (iterator.Next(PageIteratorLevel.Word));

        var rows = OcrRowBuilder.Build(words);
        var fields = TechPassportParser.Parse(rows, text, Array.Empty<string>(), DateTime.UtcNow.Year).Fields.Count;
        return new PageResult(text, words, rows, mean, good, fields, rotation);
    }

    /// <summary>
    /// Рамка слова с учётом наклона: Tesseract отдаёт прямоугольник, параллельный осям, а наклон строки —
    /// через базовую линию. Строим наклонённую рамку, чтобы OcrRowBuilder выровнял строки на фото «под углом».
    /// </summary>
    private static OcrWord ToWord(ResultIterator iterator, string text, Rect box)
    {
        if (iterator.TryGetBaseline(PageIteratorLevel.Word, out var baseline) && baseline.X2 - baseline.X1 > 2)
        {
            var slope = (double)(baseline.Y2 - baseline.Y1) / (baseline.X2 - baseline.X1);
            if (Math.Abs(slope) < 0.35)   // > ~20° — скорее ошибка, чем наклон
            {
                var h = Math.Max(1, box.Y2 - box.Y1);
                double YAt(double x) => baseline.Y1 + slope * (x - baseline.X1);
                return new OcrWord(text,
                [
                    (box.X1, YAt(box.X1) - h), (box.X2, YAt(box.X2) - h),
                    (box.X2, YAt(box.X2)), (box.X1, YAt(box.X1))
                ]);
            }
        }
        return OcrWord.FromRect(text, box.X1, box.Y1, box.X2, box.Y2);
    }

    private TesseractEngine RentEngine()
    {
        if (_engines.TryTake(out var engine)) return engine;

        _logger.LogInformation("Tesseract: загрузка моделей {Languages} из {Path}", _options.Languages, _dataPath);
        try
        {
            engine = new TesseractEngine(_dataPath, _options.Languages, EngineMode.LstmOnly);
        }
        catch (TesseractException ex)
        {
            throw new ServiceUnavailableException($"Не удалось запустить Tesseract ({ex.Message}). Проверьте папку tessdata.");
        }
        catch (DllNotFoundException ex)
        {
            throw new ServiceUnavailableException(
                "Не найдены библиотеки Tesseract. На Windows установите Microsoft Visual C++ Redistributable 2015–2022 (x64). " + ex.Message);
        }
        engine.SetVariable("user_defined_dpi", "300");
        engine.SetVariable("preserve_interword_spaces", "1");
        return engine;
    }

    public void Dispose()
    {
        while (_engines.TryTake(out var engine)) engine.Dispose();
        _gate.Dispose();
    }
}
