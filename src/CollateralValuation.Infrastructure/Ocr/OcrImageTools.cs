using CollateralValuation.Application.Common;
using Docnet.Core;
using Docnet.Core.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SImage = SixLabors.ImageSharp.Image;

namespace CollateralValuation.Infrastructure.Ocr;

/// <summary>Подготовка фото и PDF для OCR — общая для Google Vision и Tesseract.</summary>
public static class OcrImageTools
{
    private static readonly object PdfLock = new();   // pdfium не потокобезопасен

    public static bool IsPdf(string contentType, string fileName) =>
        contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) ||
        fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Рендер первых страниц PDF в PNG (через pdfium / Docnet). Фон заливается белым —
    /// pdfium рендерит прозрачный фон, который в JPEG/ч-б становится чёрным, и текст пропадает.
    /// </summary>
    public static List<byte[]> RenderPdf(byte[] pdf, int width, int height, int maxPages)
    {
        var pages = new List<byte[]>();
        try
        {
            lock (PdfLock)
            {
                // DocLib.Instance — общий синглтон, его нельзя Dispose'ить после каждого файла.
                using var reader = DocLib.Instance.GetDocReader(pdf, new PageDimensions(width, height));
                var count = Math.Min(reader.GetPageCount(), Math.Max(1, maxPages));

                for (var i = 0; i < count; i++)
                {
                    using var page = reader.GetPageReader(i);
                    var raw = page.GetImage();
                    using var image = SImage.LoadPixelData<Bgra32>(raw, page.GetPageWidth(), page.GetPageHeight());
                    image.Mutate(x => x.BackgroundColor(Color.White));
                    using var output = new MemoryStream();
                    image.SaveAsPng(output);
                    pages.Add(output.ToArray());
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ValidationException)
        {
            throw new ValidationException("file", "Не удалось открыть PDF — файл повреждён или защищён паролем.");
        }
        return pages;
    }

    /// <summary>Для Google Vision: поворот по EXIF + уменьшение больших фото, JPEG. Не декодируется — отдаём как есть.</summary>
    public static byte[] PrepareForCloud(byte[] content, int maxSide)
    {
        try
        {
            using var image = SImage.Load(content);
            var longest = Math.Max(image.Width, image.Height);
            if (longest <= maxSide && image.Metadata.ExifProfile is null) return content;

            image.Mutate(x =>
            {
                x.AutoOrient();
                if (longest > maxSide)
                    x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(maxSide, maxSide) });
            });
            using var output = new MemoryStream();
            image.SaveAsJpeg(output, new JpegEncoder { Quality = 92 });
            return output.ToArray();
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            return content;
        }
    }

    /// <summary>
    /// Для Tesseract: поворот по EXIF, оттенки серого, приведение размера (мелкий текст Tesseract не читает,
    /// огромные фото — долго), лёгкое усиление контраста и резкости. Результат — PNG (без потерь).
    /// </summary>
    public static byte[] PrepareForTesseract(byte[] content, int targetLongSide)
    {
        try
        {
            using var image = SImage.Load<Rgba32>(content);
            image.Mutate(x =>
            {
                x.AutoOrient();
                x.BackgroundColor(Color.White);   // прозрачный PNG → белый фон
                x.Grayscale();

                var size = x.GetCurrentSize();   // после AutoOrient ширина и высота могли поменяться местами
                var longest = Math.Max(size.Width, size.Height);
                // мелкие фото увеличиваем (текст должен быть ≥ 20–30 px), огромные — уменьшаем
                if (longest < targetLongSide * 0.75 || longest > targetLongSide * 1.3)
                {
                    var scale = (double)targetLongSide / longest;
                    x.Resize((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale), KnownResamplers.Lanczos3);
                }

                x.Contrast(1.15f);
                x.GaussianSharpen(0.8f);
            });
            using var output = new MemoryStream();
            image.SaveAsPng(output, new PngEncoder { ColorType = PngColorType.Grayscale });
            return output.ToArray();
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            throw new ValidationException("file", "Не удалось прочитать изображение — загрузите JPEG, PNG или PDF.");
        }
    }
}
