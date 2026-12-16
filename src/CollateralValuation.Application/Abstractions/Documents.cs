using CollateralValuation.Domain.Entities;

namespace CollateralValuation.Application.Abstractions;

public record ImageData(byte[] Content, string ContentType, string FileName);

public record ScreenshotItem(string Title, string? Url, ImageData Image);

/// <summary>Всё, что нужно для формирования выходных документов (раздел 9).</summary>
public record ValuationDocumentModel(
    string BankName,
    CollateralCase Case,
    VehicleValuation Valuation,
    ImageData? CollateralPhoto,
    IReadOnlyDictionary<Guid, ImageData> AnalogPhotos,
    IReadOnlyList<ScreenshotItem> Screenshots,
    IReadOnlyList<string> StopFactorCheck);

public record GeneratedFile(byte[] Content, string FileName, string ContentType);

public interface IDocumentGenerator
{
    /// <summary>«Санади муайянкунии арзиши гарав» (Замимаи №1), .docx</summary>
    GeneratedFile BuildAct(ValuationDocumentModel model);

    /// <summary>Расчётный лист (аналог Excel-образца с формулами), .xlsx</summary>
    GeneratedFile BuildCalculationSheet(ValuationDocumentModel model);

    /// <summary>Отчёт для кредитного комитета, .docx</summary>
    GeneratedFile BuildCommitteeReport(ValuationDocumentModel model);
}
