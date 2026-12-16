using CollateralValuation.Domain.Common;
using CollateralValuation.Domain.Entities;

namespace CollateralValuation.Domain.Services;

public record AnalogInput(decimal PriceTjs, Adjustments Adjustments);

/// <param name="Steps">7 значений: стоимость после каждой корректировки (строки 17, 19, 21, 23, 25, 27, 29).</param>
public record AnalogResult(decimal PriceUsd, IReadOnlyList<decimal> Steps);

public record ValuationResult(
    IReadOnlyList<AnalogResult> Analogs,
    decimal AverageAdjustedPriceTjs,
    decimal FairValueTjs,
    decimal FairValueUsd,
    decimal CollateralValueTjs,
    decimal CollateralValueUsd);

/// <summary>
/// Чистый расчёт — повторяет формулы образца Excel:
/// стр.15  =C14/$B$1
/// стр.17  =C14*(1+C16), стр.19 =C17*(1+C18) … стр.29 =C27*(1+C28)  (мультипликативно)
/// стр.30  =ОКРУГЛ((C29+D29+E29)/3;-2)          — справедливая (рыночная) стоимость
/// стр.31  =ОКРУГЛ(B30/B1;-2)
/// стр.32  =B30*коэффициент                        — залоговая стоимость
/// стр.33  =B32/B1
/// </summary>
public static class ValuationCalculator
{   
    public static ValuationResult Calculate(IReadOnlyList<AnalogInput> analogs, decimal usdRate, decimal coefficient, int roundingStep)
    {
        if (analogs.Count == 0) throw new DomainException("Нет аналогов для расчёта.");
        if (usdRate <= 0) throw new DomainException("Курс должен быть больше нуля.");
        if (coefficient <= 0 || coefficient > 1) throw new DomainException("Коэффициент должен быть в диапазоне (0; 1].");

        var results = new List<AnalogResult>();
        var finals = new List<decimal>();

        foreach (var analog in analogs)
        {
            if (analog.PriceTjs <= 0) throw new DomainException("Цена аналога должна быть больше нуля.");

            var current = analog.PriceTjs;
            var steps = new List<decimal>(7);
            foreach (var (_, percent) in analog.Adjustments.InOrder())
            {
                current *= 1 + percent / 100m;
                steps.Add(current);
            }

            finals.Add(current);
            results.Add(new AnalogResult(
                Math.Round(analog.PriceTjs / usdRate, 2),
                steps.Select(s => Math.Round(s, 2)).ToList()));
        }

        var average = finals.Average();
        var fairTjs = RoundToStep(average, roundingStep);
        var fairUsd = RoundToStep(fairTjs / usdRate, roundingStep);
        var collateralTjs = Math.Round(fairTjs * coefficient, 2);
        var collateralUsd = Math.Round(collateralTjs / usdRate, 2);

        return new ValuationResult(results, Math.Round(average, 2), fairTjs, fairUsd, collateralTjs, collateralUsd);
    }

    /// <summary>Аналог Excel ОКРУГЛ(x; -2): к ближайшему, середина — от нуля.</summary>
    public static decimal RoundToStep(decimal value, int step)
    {
        if (step <= 1) return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        return Math.Round(value / step, 0, MidpointRounding.AwayFromZero) * step;
    }
}
