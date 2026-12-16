namespace CollateralValuation.Application.Common;

public static class AppClock
{
    /// <summary>Часовой пояс банка — Душанбе (UTC+5, без перехода на летнее время).</summary>
    public static readonly TimeSpan Offset = TimeSpan.FromHours(5);

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.Add(Offset));
}
