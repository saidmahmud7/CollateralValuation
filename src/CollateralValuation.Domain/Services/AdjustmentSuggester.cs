using CollateralValuation.Domain.Entities;
using CollateralValuation.Domain.Enums;

namespace CollateralValuation.Domain.Services;

public record AdjustmentSuggestion(Adjustments Adjustments, IReadOnlyList<string> Notes);

/// <summary>
/// Типовые значения корректировок по методике (Схема проекта, часть 2).
/// Это подсказки: оценщик может изменить любое значение в пределах справочника.
/// </summary>
public static class AdjustmentSuggester
{
    public static AdjustmentSuggestion Suggest(
        VehicleInfo collateral,
        ValuationAnalog analog,
        ValuationSettings settings,
        IReadOnlyCollection<AdjustmentRule> rules)
    {
        var notes = new List<string>();
        decimal Default(AdjustmentType t) => rules.FirstOrDefault(r => r.Type == t)?.DefaultPercent ?? 0;

        // 1. Условия продажи — всем аналогам одинаково (по методике −5%).
        var sale = Default(AdjustmentType.SaleConditions);
        notes.Add($"Условия продажи: {sale}% (типовое значение).");

        // 2. Год выпуска: тот же год → 0; разница 1–2 года → −5%; > 2 лет → −10% (независимо от направления).
        var yearDiff = Math.Abs(analog.Year - collateral.Year);
        var year = yearDiff switch
        {
            0 => 0m,
            <= 2 => settings.YearDiff1To2Percent,
            _ => settings.YearDiffOver2Percent
        };
        notes.Add($"Год: залог {collateral.Year}, аналог {analog.Year} (разница {yearDiff}) → {year}%.");

        // 3. Текущее состояние — зависит от повреждений залога.
        var condition = collateral.DamageLevel switch
        {
            DamageLevel.Minor => settings.MinorDamagePercent,
            DamageLevel.Noticeable => settings.NoticeableDamagePercent,
            DamageLevel.Serious => settings.SeriousDamagePercent,
            _ => 0m
        };
        notes.Add(collateral.DamageLevel == DamageLevel.Critical
            ? "Состояние: слишком серьёзные повреждения — стоп-фактор, залог не принимается."
            : $"Состояние: повреждения залога «{collateral.DamageLevel}» → {condition}%.");

        // 4–6. Двигатель, тех. характеристики, кузов — по умолчанию 0%.
        var engine = Default(AdjustmentType.Engine);
        var technical = Default(AdjustmentType.Technical);
        var body = Default(AdjustmentType.Body);

        // 7. Пробег: если у залога пробег меньше, а у аналога больше → аналогу −3%; наоборот → +3%.
        var mileageDiff = analog.Mileage - collateral.Mileage;
        var mileage = 0m;
        if (Math.Abs(mileageDiff) >= settings.MileageThreshold)
            mileage = mileageDiff > 0 ? -settings.MileageAdjustmentPercent : settings.MileageAdjustmentPercent;
        notes.Add(
            $"Пробег: залог {collateral.Mileage}, аналог {analog.Mileage} (порог {settings.MileageThreshold}) → {mileage}%.");

        return new AdjustmentSuggestion(new Adjustments
        {
            SaleConditions = sale,
            Year = year,
            Condition = condition,
            Engine = engine,
            Technical = technical,
            Body = body,
            Mileage = mileage
        }, notes);
    }
}