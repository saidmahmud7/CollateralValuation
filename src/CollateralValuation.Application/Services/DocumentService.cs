using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Services;

public enum ValuationDocumentType
{
    Act = 1,               // Санади муайянкунии арзиши гарав (Замимаи №1)
    CalculationSheet = 2,  // Расчётный лист (Excel)
    CommitteeReport = 3    // Отчёт для кредитного комитета
}

/// <summary>Выходные документы (раздел 9).</summary>
public class DocumentService(
    IValuationRepository valuations,
    IFileStorage storage,
    IDocumentGenerator generator,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IUnitOfWork uow)
{
    public const string BankName = "ЧСП «Актив Бонк»";

    public async Task<GeneratedFile> BuildAsync(Guid valuationId, ValuationDocumentType type, CancellationToken ct)
    {
        var v = await valuations.GetAsync(valuationId, ct) ?? throw new NotFoundException("Оценка", valuationId);
        if (currentUser.Role == UserRole.CreditExpert && v.CollateralCase.CreditExpertId != currentUser.UserId)
            throw new ForbiddenException();
        if (v.FairValueTjs is null)
            throw new DomainException("Документы формируются после выполнения расчёта.");

        var model = await BuildModelAsync(v, ct);
        var file = type switch
        {
            ValuationDocumentType.Act => generator.BuildAct(model),
            ValuationDocumentType.CalculationSheet => generator.BuildCalculationSheet(model),
            ValuationDocumentType.CommitteeReport => generator.BuildCommitteeReport(model),
            _ => throw new ValidationException("type", "Неизвестный тип документа.")
        };

        audit.Log("DocumentGenerated", nameof(VehicleValuation), v.Id, new { type });
        await uow.SaveChangesAsync(ct);
        return file;
    }

    private async Task<ValuationDocumentModel> BuildModelAsync(VehicleValuation v, CancellationToken ct)
    {
        var c = v.CollateralCase;

        var collateralPhoto = await LoadImageAsync(c.Attachments.FirstOrDefault(a => a.Kind == AttachmentKind.VehicleFront)
                                                   ?? c.Attachments.FirstOrDefault(a => a.Kind == AttachmentKind.VehicleBack), ct);

        var analogPhotos = new Dictionary<Guid, ImageData>();
        var screenshots = new List<ScreenshotItem>();
        foreach (var analog in v.Analogs.OrderBy(a => a.Order))
        {
            var photo = await LoadImageAsync(v.Attachments.LastOrDefault(a => a.AnalogId == analog.Id && a.Kind == AttachmentKind.AnalogPhoto), ct);
            if (photo is not null) analogPhotos[analog.Id] = photo;

            var shot = await LoadImageAsync(v.Attachments.LastOrDefault(a => a.AnalogId == analog.Id && a.Kind == AttachmentKind.AnalogScreenshot), ct);
            if (shot is not null) screenshots.Add(new ScreenshotItem($"Аналог {analog.Order}: {analog.Title} {analog.Year}", analog.Url, shot));
        }

        var nbt = await LoadImageAsync(v.Attachments.LastOrDefault(a => a.Kind == AttachmentKind.NbtRateScreenshot), ct);
        if (nbt is not null) screenshots.Add(new ScreenshotItem("Курс НБТ на дату оценки", "https://nbt.tj", nbt));

        return new ValuationDocumentModel(BankName, c, v, collateralPhoto, analogPhotos, screenshots, v.StopFactors.Evaluate(c.Vehicle!));
    }

    private async Task<ImageData?> LoadImageAsync(Attachment? attachment, CancellationToken ct)
    {
        if (attachment is null || !attachment.IsImage) return null;
        try
        {
            await using var stream = await storage.OpenReadAsync(attachment.StoragePath, ct);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, ct);
            return new ImageData(ms.ToArray(), attachment.ContentType, attachment.FileName);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
