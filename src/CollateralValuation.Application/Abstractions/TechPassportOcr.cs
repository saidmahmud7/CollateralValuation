namespace CollateralValuation.Application.Abstractions;

/// <summary>Файл (фото или PDF), который нужно распознать.</summary>
public record OcrSource(byte[] Content, string ContentType, string FileName);

/// <summary>
/// Результат OCR одной стороны документа.
/// <para><see cref="Rows"/> — визуальные строки, собранные по координатам слов (подпись и значение,
/// стоящие на одной высоте, оказываются в одной строке — так надёжнее разбирать карточку техпаспорта).</para>
/// <para><see cref="Text"/> — обычный текст в порядке чтения, как его отдаёт OCR.</para>
/// </summary>
public record OcrResult(string Text, IReadOnlyList<string> Rows)
{
    public static readonly OcrResult Empty = new(string.Empty, Array.Empty<string>());
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && Rows.Count == 0;
}

/// <summary>Движок распознавания текста (реализации — Tesseract (локально) и Google Cloud Vision, см. Infrastructure).</summary>
public interface ITechPassportOcr
{
    /// <summary>Название движка — для GET /api/tech-passport/status.</summary>
    string Provider { get; }

    /// <summary>Настроен ли движок (есть ключ сервисного аккаунта / учётные данные).</summary>
    bool IsConfigured { get; }

    /// <summary>Распознаёт текст на изображении или в PDF (первые страницы).</summary>
    Task<OcrResult> RecognizeAsync(OcrSource source, CancellationToken ct = default);
}
