using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using Google.Api.Gax.Grpc;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Vision.V1;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using GImage = Google.Cloud.Vision.V1.Image;

namespace CollateralValuation.Infrastructure.Ocr;

public class GoogleVisionOptions
{
    /// <summary>Путь к JSON-ключу сервисного аккаунта Google. Если пусто — используется GOOGLE_APPLICATION_CREDENTIALS.</summary>
    public string? CredentialsPath { get; set; }

    /// <summary>Подсказки языков для OCR (таджикский, русский, английский).</summary>
    public string[] LanguageHints { get; set; } = ["tg", "ru", "en"];

    /// <summary>Сколько первых страниц PDF распознавать (техпаспорт — 1–2 страницы).</summary>
    public int PdfMaxPages { get; set; } = 2;

    /// <summary>Размер рендера страницы PDF (≈ A4 при 300 dpi).</summary>
    public int PdfRenderWidth { get; set; } = 2480;
    public int PdfRenderHeight { get; set; } = 3508;

    /// <summary>Фото больше этого размера по длинной стороне уменьшаются (быстрее и дешевле, точность не теряется).</summary>
    public int MaxImageSide { get; set; } = 3500;

    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Подписывать токен Google по времени Google, а не по часам сервера
    /// (лечит ошибку «invalid_grant: Invalid JWT … iat and exp», если часы сервера сбиты).
    /// </summary>
    public bool CorrectClockSkew { get; set; } = true;
}

/// <summary>
/// OCR техпаспорта через Google Cloud Vision (DOCUMENT_TEXT_DETECTION).
/// Фото: поворот по EXIF, уменьшение, перекодирование в JPEG. PDF: рендер первых страниц через Docnet (pdfium).
/// Помимо текста строит «визуальные строки» по координатам слов — подпись поля и значение
/// на одной высоте попадают в одну строку, это сильно упрощает разбор карточки.
/// </summary>
public sealed class GoogleVisionTechPassportOcr : ITechPassportOcr
{
    private readonly GoogleVisionOptions _options;
    private readonly ILogger<GoogleVisionTechPassportOcr> _logger;
    private readonly Lazy<ImageAnnotatorClient> _client;

    public GoogleVisionTechPassportOcr(IOptions<GoogleVisionOptions> options, ILogger<GoogleVisionTechPassportOcr> logger)
    {
        _options = options.Value;
        _logger = logger;
        _client = new Lazy<ImageAnnotatorClient>(BuildClient, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string Provider => "Google Cloud Vision (DOCUMENT_TEXT_DETECTION)";

    public bool IsConfigured =>
        (!string.IsNullOrWhiteSpace(_options.CredentialsPath) && File.Exists(_options.CredentialsPath)) ||
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS"));

    public async Task<OcrResult> RecognizeAsync(OcrSource source, CancellationToken ct = default)
    {
        List<byte[]> pages = OcrImageTools.IsPdf(source.ContentType, source.FileName)
            ? OcrImageTools.RenderPdf(source.Content, _options.PdfRenderWidth, _options.PdfRenderHeight, _options.PdfMaxPages)
            : [OcrImageTools.PrepareForCloud(source.Content, _options.MaxImageSide)];
        _logger.LogInformation("OCR техпаспорта: {File}, страниц: {Count}", source.FileName, pages.Count);

        var texts = new List<string>();
        var rows = new List<string>();
        foreach (var page in pages)
        {
            var annotation = await AnnotateAsync(page, ct);
            if (annotation is null) continue;
            texts.Add(annotation.Text ?? string.Empty);
            rows.AddRange(BuildRows(annotation));
        }

        var text = string.Join("\n", texts).Trim();
        _logger.LogInformation("OCR завершён: {Chars} символов, {Rows} строк", text.Length, rows.Count);
        return new OcrResult(text, rows);
    }

    // ------------------------------------------------------------------ Google Vision

    private ImageAnnotatorClient BuildClient()
    {
        var builder = new ImageAnnotatorClientBuilder();
        var path = !string.IsNullOrWhiteSpace(_options.CredentialsPath)
            ? _options.CredentialsPath
            : Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

        if (!string.IsNullOrWhiteSpace(path))
        {
            var credential = GoogleCredential.FromFile(path);

            // Поправка на неверные часы сервера: Google принимает токен, только если время в нём
            // совпадает с реальным (± несколько минут). Узнаём точное время у Google и подписываем токен с ним.
            if (_options.CorrectClockSkew && credential.UnderlyingCredential is ServiceAccountCredential sa)
            {
                var skew = MeasureClockSkew();
                _logger.LogInformation("Расхождение часов сервера с Google: {Offset}", skew?.ToString() ?? "не удалось определить");
                if (skew is { } offset && Math.Abs(offset.TotalSeconds) >= 30)
                {
                    _logger.LogWarning(
                        "Часы сервера расходятся с временем Google на {Offset}. Токен будет подписан с поправкой. " +
                        "Рекомендуется синхронизировать время и проверить часовой пояс.", offset);

                    sa = new ServiceAccountCredential(new ServiceAccountCredential.Initializer(sa.Id)
                    {
                        ProjectId = sa.ProjectId,
                        KeyId = sa.KeyId,
                        Key = sa.Key,
                        Clock = new OffsetClock(offset)
                    });
                    credential = GoogleCredential.FromServiceAccountCredential(sa);
                }
            }

            builder.Credential = credential.CreateScoped(ImageAnnotatorClient.DefaultScopes);
        }
        return builder.Build();   // без ключа — Application Default Credentials
    }

    /// <summary>Разница между временем Google (заголовок Date) и часами этого сервера. null — не удалось узнать.</summary>
    private TimeSpan? MeasureClockSkew()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var request = new HttpRequestMessage(HttpMethod.Head, "https://oauth2.googleapis.com/token");
            var sentAt = DateTime.UtcNow;
            using var response = http.Send(request);
            var receivedAt = DateTime.UtcNow;
            if (response.Headers.Date is not { } googleTime) return null;
            var localMid = sentAt + (receivedAt - sentAt) / 2;
            return googleTime.UtcDateTime - localMid;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Не удалось сверить время с Google: {Message}", ex.Message);
            return null;
        }
    }

    /// <summary>Часы с поправкой — используются только для подписи токена Google.</summary>
    private sealed class OffsetClock(TimeSpan offset) : Google.Apis.Util.IClock
    {
        public DateTime Now => DateTime.Now + offset;
        public DateTime UtcNow => DateTime.UtcNow + offset;
    }

    private async Task<TextAnnotation?> AnnotateAsync(byte[] imageBytes, CancellationToken ct)
    {
        var context = new ImageContext();
        context.LanguageHints.AddRange(_options.LanguageHints);

        var request = new AnnotateImageRequest
        {
            Image = GImage.FromBytes(imageBytes),
            ImageContext = context,
            Features = { new Feature { Type = Feature.Types.Type.DocumentTextDetection } }
        };

        AnnotateImageResponse response;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
            response = await _client.Value.AnnotateAsync(request, CallSettings.FromCancellationToken(cts.Token));
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "Google Vision: {Status}", ex.StatusCode);

            // Ошибки получения токена (приходят как Internal / Unauthenticated с invalid_grant внутри)
            var detail = ex.Status.Detail ?? string.Empty;
            if (detail.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase))
            {
                if (detail.Contains("iat", StringComparison.OrdinalIgnoreCase) || detail.Contains("timeframe", StringComparison.OrdinalIgnoreCase))
                    throw new ExternalServiceException(
                        "Google Vision отклонил токен: часы на сервере расходятся с реальным временем. " +
                        "Синхронизируйте время сервера (w32tm /resync или NTP) и перезапустите API.", ex);
                if (detail.Contains("Signature", StringComparison.OrdinalIgnoreCase) || detail.Contains("account not found", StringComparison.OrdinalIgnoreCase))
                    throw new ExternalServiceException(
                        "Google Vision: ключ сервисного аккаунта недействителен (удалён или перевыпущен) — скачайте новый JSON-ключ.", ex);
                throw new ExternalServiceException("Google Vision: не удалось получить токен доступа (invalid_grant) — проверьте ключ и время сервера.", ex);
            }

            throw new ExternalServiceException(ex.StatusCode switch
            {
                StatusCode.Unauthenticated or StatusCode.PermissionDenied =>
                    "Google Vision: нет доступа — проверьте ключ сервисного аккаунта и что Cloud Vision API включён.",
                StatusCode.ResourceExhausted => "Google Vision: превышена квота запросов, попробуйте позже.",
                StatusCode.DeadlineExceeded or StatusCode.Cancelled => "Google Vision не ответил вовремя, попробуйте ещё раз.",
                _ => "Сервис распознавания временно недоступен, попробуйте позже."
            }, ex);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ExternalServiceException("Google Vision не ответил вовремя, попробуйте ещё раз.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("credentials", StringComparison.OrdinalIgnoreCase))
        {
            throw new ServiceUnavailableException("Google Vision не настроен: не найдены учётные данные.");
        }

        if (response.Error is { } error)
        {
            _logger.LogError("Google Vision ошибка: {Code} - {Message}", error.Code, error.Message);
            // 3 = INVALID_ARGUMENT: битый файл / неподдерживаемый формат
            if (error.Code == 3) throw new ValidationException("file", "Не удалось прочитать изображение — загрузите JPEG, PNG или PDF.");
            throw new ExternalServiceException($"Google Vision: {error.Message}");
        }

        return response.FullTextAnnotation;
    }

    // ------------------------------------------------------------------ визуальные строки

    internal static List<string> BuildRows(TextAnnotation annotation)
    {
        var words = new List<OcrWord>();
        foreach (var page in annotation.Pages)
        foreach (var block in page.Blocks)
        foreach (var paragraph in block.Paragraphs)
        foreach (var word in paragraph.Words)
        {
            var text = string.Concat(word.Symbols.Select(s => s.Text));
            var vertices = word.BoundingBox?.Vertices;
            if (string.IsNullOrWhiteSpace(text) || vertices is null || vertices.Count < 4) continue;
            words.Add(new OcrWord(text, vertices.Select(v => ((double)v.X, (double)v.Y)).ToList()));
        }
        return OcrRowBuilder.Build(words);
    }
}
