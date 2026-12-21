using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Dtos;

/// <summary>Насколько можно доверять распознанному значению.</summary>
public enum RecognitionConfidence
{
    /// <summary>Найдено «на глаз» — обязательно проверить.</summary>
    Low = 1,
    /// <summary>Найдено по шаблону без подписи поля — проверить.</summary>
    Medium = 2,
    /// <summary>Найдено рядом с подписью поля и прошло проверку формата.</summary>
    High = 3
}

/// <summary>Поля техпаспорта, которые умеет извлекать распознавание.</summary>
public enum TechPassportField
{
    PlateNumber = 1,
    Vin = 2,
    Brand = 3,
    Model = 4,
    Year = 5,
    Color = 6,
    EngineVolumeCc = 7,
    FuelType = 8,
    Category = 9,
    BodyType = 10,
    TechPassportNumber = 11,
    EngineNumber = 12,
    ChassisNumber = 13,
    BodyNumber = 14,
    OwnerFullName = 15
}

/// <summary>Одно распознанное поле.</summary>
/// <param name="Field">Какое поле.</param>
/// <param name="Value">Нормализованное значение (строкой).</param>
/// <param name="Confidence">Уверенность.</param>
/// <param name="Source">Строка документа, из которой взято значение (для подсветки на фронте / отладки).</param>
public record RecognizedFieldDto(TechPassportField Field, string Value, RecognitionConfidence Confidence, string? Source);

/// <summary>
/// Готовые значения для формы «Данные транспорта». Имена полей совпадают с <see cref="VehicleDto"/>
/// (PUT /api/cases/{id}/vehicle), поэтому фронт может просто подставить непустые значения в форму.
/// Всё nullable: если поле не распознано — null, фронт оставляет то, что уже было в форме.
/// </summary>
public record VehiclePrefillDto(
    VehicleCategory? Category,
    string? Brand,
    string? Model,
    int? Year,
    FuelType? FuelType,
    int? EngineVolumeCc,
    string? Vin,
    string? PlateNumber,
    string? Color,
    string? TechPassportNumber,
    string? TechPassportVin,
    string? BodyType,
    CountryGroup? CountryGroup);

/// <summary>Результат автоматического распознавания техпаспорта.</summary>
/// <param name="Success">true — удалось распознать хотя бы одно поле формы.</param>
/// <param name="Vehicle">Значения для подстановки в форму авто.</param>
/// <param name="Fields">Подробно по каждому найденному полю: значение, уверенность, исходная строка.</param>
/// <param name="OwnerFullName">Владелец по техпаспорту (для сверки с залогодателем), если найден.</param>
/// <param name="EngineNumber">Номер двигателя, если есть в документе.</param>
/// <param name="ChassisNumber">Номер шасси (рамы), если есть.</param>
/// <param name="BodyNumber">Номер кузова, если есть.</param>
/// <param name="NotRecognized">Поля формы, которые распознать не удалось — их эксперт заполняет вручную.</param>
/// <param name="Warnings">Предупреждения: несовпадение VIN, владелец ≠ залогодатель, марки нет в справочнике и т.п.</param>
/// <param name="SavedFiles">Файлы, сохранённые в дело (если распознавали с сохранением).</param>
/// <param name="RawText">Сырой текст OCR (лицевая + оборотная сторона) — для отладки и ручной сверки.</param>
public record TechPassportRecognitionDto(
    bool Success,
    VehiclePrefillDto Vehicle,
    IReadOnlyList<RecognizedFieldDto> Fields,
    string? OwnerFullName,
    string? EngineNumber,
    string? ChassisNumber,
    string? BodyNumber,
    IReadOnlyList<string> NotRecognized,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<AttachmentDto> SavedFiles,
    string RawText);

/// <summary>Файл техпаспорта, пришедший с фронта.</summary>
public record TechPassportFile(byte[] Content, string FileName, string ContentType);

/// <summary>Запрос на распознавание.</summary>
/// <param name="Front">Лицевая сторона (обязательно).</param>
/// <param name="Back">Оборотная сторона (необязательно, но повышает полноту).</param>
/// <param name="SaveFiles">Сохранить файлы в дело как TechPassportFront / TechPassportBack.</param>
public record RecognizeTechPassportRequest(TechPassportFile Front, TechPassportFile? Back, bool SaveFiles);

/// <summary>Состояние сервиса распознавания (для показа / скрытия кнопки на фронте).</summary>
public record TechPassportOcrStatusDto(bool Enabled, string Provider, IReadOnlyList<string> SupportedContentTypes, long MaxFileSizeBytes);
