using System.Text.Json;
using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Domain.Entities;

namespace CollateralValuation.Application.Services;

public interface IAuditLogger
{
    /// <summary>Добавляет запись в журнал (сохраняется вместе с SaveChanges вызывающего сервиса).</summary>
    void Log(string action, string entityType, Guid? entityId, object? details = null);
}

public class AuditLogger(IAuditRepository repository, ICurrentUser currentUser) : IAuditLogger
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public void Log(string action, string entityType, Guid? entityId, object? details = null)
    {
        repository.Add(new AuditEntry
        {
            UserId = currentUser.IsAuthenticated ? currentUser.UserId : null,
            UserName = currentUser.IsAuthenticated ? currentUser.FullName : "system",
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details is null ? null : JsonSerializer.Serialize(details, Json)
        });
    }
}

public class AuditService(IAuditRepository repository)
{
    public async Task<PagedResult<AuditEntryDto>> SearchAsync(AuditFilter filter, CancellationToken ct)
    {
        var page = await repository.SearchAsync(filter, ct);
        return new PagedResult<AuditEntryDto>(
            page.Items.Select(a => new AuditEntryDto(a.Id, a.Timestamp, a.UserId, a.UserName, a.Action, a.EntityType, a.EntityId, a.Details)).ToList(),
            page.Total, page.Page, page.PageSize);
    }
}
