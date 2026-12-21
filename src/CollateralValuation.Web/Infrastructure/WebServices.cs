using System.Security.Claims;
using CollateralValuation.Application.Abstractions;
using CollateralValuation.Application.Common;
using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Enums;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CollateralValuation.Web.Infrastructure;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid UserId => Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : throw new UnauthorizedException("Требуется вход в систему.");

    public string FullName => Principal?.FindFirstValue(ClaimTypes.Name) ?? string.Empty;

    public UserRole Role => Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimTypes.Role), out var role)
        ? role
        : throw new UnauthorizedException("Требуется вход в систему.");
}

public class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Ошибка валидации"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Нарушено бизнес-правило"),
            NotFoundException => (StatusCodes.Status404NotFound, "Не найдено"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Доступ запрещён"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Не авторизован"),
            ServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Сервис недоступен"),
            ExternalServiceException => (StatusCodes.Status502BadGateway, "Ошибка внешнего сервиса"),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Некорректный запрос"),
            _ => (StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Необработанная ошибка");
        else if (status == StatusCodes.Status502BadGateway)
            logger.LogError(exception, "Ошибка внешнего сервиса");

        var details = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError ? "Попробуйте позже или обратитесь к администратору." : exception.Message
        };
        if (exception is ValidationException ve) details.Extensions["errors"] = ve.Errors;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = details, Exception = exception });
    }
}

public static class Roles
{
    public const string CreditExpert = nameof(UserRole.CreditExpert);
    public const string Appraiser = nameof(UserRole.Appraiser);
    public const string Head = nameof(UserRole.Head);
    public const string RiskManager = nameof(UserRole.RiskManager);
    public const string Admin = nameof(UserRole.Admin);
}
