using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Application.Abstractions;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid UserId { get; }
    string FullName { get; }
    UserRole Role { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface IFileStorage
{
    /// <returns>Относительный путь в хранилище.</returns>
    Task<string> SaveAsync(Stream content, string fileName, string folder, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string path, CancellationToken ct = default);
    Task DeleteAsync(string path, CancellationToken ct = default);
}

/// <summary>Курс НБТ (nbt.tj).</summary>
public interface IExchangeRateProvider
{
    /// <returns>Сомони за 1 USD или null, если курс получить не удалось.</returns>
    Task<decimal?> GetUsdRateAsync(DateOnly date, CancellationToken ct = default);
}

public record ColvirCollateralMessage(
    string CaseNumber,
    string ValuationNumber,
    string BranchCode,
    string PledgorFullName,
    string PledgorPhone,
    string CollateralDescription,
    string? Vin,
    string? PlateNumber,
    DateOnly ValuationDate,
    decimal UsdRate,
    decimal FairValueTjs,
    decimal FairValueUsd,
    decimal Coefficient,
    decimal CollateralValueTjs,
    decimal CollateralValueUsd,
    string AppraiserFullName,
    string ApprovedByFullName);

public record ColvirResult(bool Success, string? Reference, string? Error);

/// <summary>Интеграция с АБС Colvir.</summary>
public interface IColvirClient
{
    Task<ColvirResult> SendCollateralValueAsync(ColvirCollateralMessage message, CancellationToken ct = default);
}
