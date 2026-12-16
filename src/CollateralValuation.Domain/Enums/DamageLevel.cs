namespace CollateralValuation.Domain.Enums;

public enum DamageLevel
{
    None = 0,        // повреждений нет → 0%
    Minor = 1,       // мелкие → −3%
    Noticeable = 2,  // заметные → −5%
    Serious = 3,     // серьёзные → −7%
    Critical = 4     // слишком серьёзные → не принимается в залог (стоп-фактор)
}