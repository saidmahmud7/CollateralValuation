namespace CollateralValuation.Application.Common;

public class NotFoundException : Exception
{
    public NotFoundException(string entity, object key) : base($"{entity} ({key}) не найден.") { }
}

public class ForbiddenException : Exception
{
    public ForbiddenException(string message = "Недостаточно прав.") : base(message) { }
}

public class UnauthorizedException : Exception
{
    public UnauthorizedException(string message = "Неверный логин или пароль.") : base(message) { }
}

/// <summary>Функция временно недоступна / не настроена (HTTP 503).</summary>
public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message) : base(message) { }
}

/// <summary>Ошибка внешнего сервиса — Google Vision, Colvir и т.п. (HTTP 502).</summary>
public class ExternalServiceException : Exception
{
    public ExternalServiceException(string message, Exception? inner = null) : base(message, inner) { }
}

public class ValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Ошибка валидации входных данных.")
    {
        Errors = errors;
    }

    public ValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = new[] { error } }) { }
}

/// <summary>Сборщик ошибок валидации.</summary>
public class Validator
{
    private readonly Dictionary<string, List<string>> _errors = new();

    public Validator Required(string? value, string field, string message = "Обязательное поле.")
    {
        if (string.IsNullOrWhiteSpace(value)) Add(field, message);
        return this;
    }

    public Validator MaxLength(string? value, int max, string field)
    {
        if (value is not null && value.Length > max) Add(field, $"Не более {max} символов.");
        return this;
    }

    public Validator Range(decimal? value, decimal min, decimal max, string field)
    {
        if (value is not null && (value < min || value > max)) Add(field, $"Значение должно быть от {min} до {max}.");
        return this;
    }

    public Validator Range(int? value, int min, int max, string field)
    {
        if (value is not null && (value < min || value > max)) Add(field, $"Значение должно быть от {min} до {max}.");
        return this;
    }

    public Validator Must(bool condition, string field, string message)
    {
        if (!condition) Add(field, message);
        return this;
    }

    public Validator Phone(string? value, string field)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var digits = value.Count(char.IsDigit);
            if (digits < 9 || digits > 15) Add(field, "Некорректный номер телефона.");
        }
        return this;
    }

    public Validator Url(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            Add(field, "Некорректная ссылка.");
        return this;
    }

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = new List<string>();
        list.Add(message);
    }

    public void ThrowIfInvalid()
    {
        if (_errors.Count > 0)
            throw new ValidationException(_errors.ToDictionary(x => x.Key, x => x.Value.ToArray()));
    }
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record PageQuery(int Page = 1, int PageSize = 20)
{
    public int SafePage => Page < 1 ? 1 : Page;
    public int SafePageSize => PageSize is < 1 or > 200 ? 20 : PageSize;
    public int Skip => (SafePage - 1) * SafePageSize;
}
