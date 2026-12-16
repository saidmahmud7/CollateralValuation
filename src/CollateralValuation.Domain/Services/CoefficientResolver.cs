using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Domain.Services;

public record CoefficientSuggestion(
    int VehicleAge,
    AgeBucket? AgeBucket,
    CountryGroup CountryGroupUsed,
    decimal? BaseCoefficient,
    bool ManualRequired,
    decimal ManualMin,
    decimal ManualMax,
    string Explanation);

public record CoefficientDecision(
    decimal? BaseCoefficient,
    decimal Coefficient,
    bool IsManual,
    string? Justification,
    IReadOnlyList<JustificationFactor> Factors);

/// <summary>Шаг 5: базовый коэффициент по таблице Замимаи №5 + правила ручной корректировки.</summary>
public static class CoefficientResolver
{
    public static int GetAge(int manufactureYear, DateOnly valuationDate) =>
        Math.Max(0, valuationDate.Year - manufactureYear);

    public static AgeBucket? GetBucket(int age) => age switch
    {
        < 1 => AgeBucket.UpTo1,
        < 2 => AgeBucket.From1To2,
        < 5 => AgeBucket.From2To5,
        < 7 => AgeBucket.From5To7,
        < 10 => AgeBucket.From7To10,
        < 15 => AgeBucket.From10To15,
        _ => null   // старше таблицы
    };

    public static CoefficientSuggestion Suggest(
        VehicleInfo vehicle,
        DateOnly valuationDate,
        IReadOnlyCollection<CoefficientRule> rules,
        ValuationSettings settings)
    {
        var age = GetAge(vehicle.Year, valuationDate);
        var bucket = GetBucket(age);
        var groupUsed = vehicle.CountryGroup;
        decimal? baseCoef = null;

        if (bucket is not null)
        {
            var rule = FindRule(rules, vehicle.Category, vehicle.CountryGroup, bucket.Value, out groupUsed);
            baseCoef = rule?.Coefficient;
        }

        bool manualRequired = baseCoef is null;
        decimal min, max;
        string explanation;

        if (manualRequired)
        {
            min = 0.01m;
            max = settings.OutOfTableMaxCoefficient;
            explanation = bucket is null
                ? $"Возраст {age} лет превышает таблицу — коэффициент не более {max}, обоснование обязательно."
                : $"В таблице «X» для возраста {age} лет — коэффициент не более {max}, обоснование обязательно.";
        }
        else if (vehicle.Category == VehicleCategory.PassengerCar)
        {
            min = settings.PassengerManualMin;
            max = settings.PassengerManualMax;
            explanation = $"Базовый коэффициент {baseCoef} (возраст {age} лет). Ручная корректировка для легковых: {min}–{max} с обоснованием.";
        }
        else
        {
            min = 0.01m;
            max = 1m;
            explanation = $"Базовый коэффициент {baseCoef} (возраст {age} лет). Ручная корректировка — с обоснованием.";
        }

        return new CoefficientSuggestion(age, bucket, groupUsed, baseCoef, manualRequired, min, max, explanation);
    }

    public static CoefficientDecision Decide(
        CoefficientSuggestion suggestion,
        decimal? chosen,
        string? justification,
        IReadOnlyCollection<JustificationFactor>? factors)
    {
        factors ??= Array.Empty<JustificationFactor>();

        if (chosen is null || (suggestion.BaseCoefficient is not null && chosen == suggestion.BaseCoefficient))
        {
            if (suggestion.BaseCoefficient is null)
                throw new DomainException("Для этого авто в таблице нет коэффициента — введите его вручную с обоснованием.");
            return new CoefficientDecision(suggestion.BaseCoefficient, suggestion.BaseCoefficient.Value, false, null, Array.Empty<JustificationFactor>());
        }

        var value = chosen.Value;
        if (value < suggestion.ManualMin || value > suggestion.ManualMax)
            throw new DomainException($"Коэффициент должен быть в диапазоне {suggestion.ManualMin}–{suggestion.ManualMax}.");
        if (string.IsNullOrWhiteSpace(justification))
            throw new DomainException("Обоснование ручного коэффициента обязательно (состояние, пробег, ликвидность).");
        if (factors.Count == 0)
            throw new DomainException("Укажите хотя бы один фактор из Замимаи №4 (марка, год, пробег, состояние, комплектация).");

        return new CoefficientDecision(suggestion.BaseCoefficient, value, true, justification.Trim(), factors.Distinct().ToList());
    }

    private static CoefficientRule? FindRule(
        IReadOnlyCollection<CoefficientRule> rules, VehicleCategory category, CountryGroup group, AgeBucket bucket, out CountryGroup used)
    {
        // В разных категориях СНГ разбит по-разному («СНГ» vs «КамАЗ, МАЗ» / «Другие СНГ») — пробуем эквиваленты.
        var candidates = group switch
        {
            CountryGroup.Cis => new[] { CountryGroup.Cis, CountryGroup.OtherCis },
            CountryGroup.OtherCis => new[] { CountryGroup.OtherCis, CountryGroup.Cis },
            CountryGroup.KamazMaz => new[] { CountryGroup.KamazMaz, CountryGroup.Cis },
            _ => new[] { group }
        };

        foreach (var g in candidates)
        {
            var rule = rules.FirstOrDefault(r => r.Category == category && r.CountryGroup == g && r.AgeBucket == bucket);
            if (rule is not null) { used = g; return rule; }
        }

        used = group;
        return null;
    }
}
