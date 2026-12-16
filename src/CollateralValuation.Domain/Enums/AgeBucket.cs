namespace CollateralValuation.Domain.Enums;
/// <summary>Возрастные интервалы таблицы коэффициентов.</summary>
public enum AgeBucket
{
    UpTo1 = 0,      // до 1 г.
    From1To2 = 1,   // 1–2
    From2To5 = 2,   // 2–5
    From5To7 = 3,   // 5–7
    From7To10 = 4,  // 7–10
    From10To15 = 5  // 10–15
}