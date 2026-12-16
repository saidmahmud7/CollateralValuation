using System.Text;

namespace CollateralValuation.Domain.Services;

public enum Currency { Tjs, Usd }

/// <summary>Суммы прописью (часть 2, п.23 — «все цифры также указать буквами»).</summary>
public static class NumberToWords
{
    // ---------------- Русский ----------------
    private static readonly string[] RuUnitsM = { "", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять" };
    private static readonly string[] RuUnitsF = { "", "одна", "две", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять" };
    private static readonly string[] RuTeens = { "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать" };
    private static readonly string[] RuTens = { "", "", "двадцать", "тридцать", "сорок", "пятьдесят", "шестьдесят", "семьдесят", "восемьдесят", "девяносто" };
    private static readonly string[] RuHundreds = { "", "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот", "семьсот", "восемьсот", "девятьсот" };

    public static string ToRussian(long number)
    {
        if (number == 0) return "ноль";
        var sb = new StringBuilder();
        if (number < 0) { sb.Append("минус "); number = -number; }

        var groups = new (long Div, bool Female, string One, string Few, string Many)[]
        {
            (1_000_000_000, false, "миллиард", "миллиарда", "миллиардов"),
            (1_000_000, false, "миллион", "миллиона", "миллионов"),
            (1_000, true, "тысяча", "тысячи", "тысяч"),
        };

        foreach (var g in groups)
        {
            var n = (int)(number / g.Div);
            number %= g.Div;
            if (n == 0) continue;
            sb.Append(RuTriad(n, g.Female)).Append(' ').Append(Plural(n, g.One, g.Few, g.Many)).Append(' ');
        }

        if (number > 0) sb.Append(RuTriad((int)number, false));
        return sb.ToString().Trim();
    }

    private static string RuTriad(int n, bool female)
    {
        var parts = new List<string>();
        if (n / 100 > 0) parts.Add(RuHundreds[n / 100]);
        var rest = n % 100;
        if (rest is >= 10 and < 20) parts.Add(RuTeens[rest - 10]);
        else
        {
            if (rest / 10 > 0) parts.Add(RuTens[rest / 10]);
            if (rest % 10 > 0) parts.Add((female ? RuUnitsF : RuUnitsM)[rest % 10]);
        }
        return string.Join(' ', parts);
    }

    public static string Plural(long n, string one, string few, string many)
    {
        n = Math.Abs(n) % 100;
        if (n is >= 11 and <= 19) return many;
        return (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
    }

    public static string MoneyRussian(decimal amount, Currency currency)
    {
        var whole = (long)Math.Truncate(amount);
        var cents = (int)Math.Round((amount - whole) * 100);
        var words = ToRussian(whole);
        string main, sub;
        if (currency == Currency.Tjs)
        {
            main = "сомони";
            sub = $"{cents:00} дирам";
        }
        else
        {
            main = Plural(whole, "доллар", "доллара", "долларов") + " США";
            sub = $"{cents:00} " + Plural(cents, "цент", "цента", "центов");
        }
        return Capitalize($"{words} {main} {sub}");
    }

    // ---------------- Тоҷикӣ ----------------
    private static readonly string[] TjUnits = { "", "як", "ду", "се", "чор", "панҷ", "шаш", "ҳафт", "ҳашт", "нӯҳ" };
    private static readonly string[] TjTeens = { "даҳ", "ёздаҳ", "дувоздаҳ", "сенздаҳ", "чордаҳ", "понздаҳ", "шонздаҳ", "ҳабдаҳ", "ҳаждаҳ", "нуздаҳ" };
    private static readonly string[] TjTens = { "", "", "бист", "сӣ", "чил", "панҷоҳ", "шаст", "ҳафтод", "ҳаштод", "навад" };
    private static readonly string[] TjHundreds = { "", "сад", "дусад", "сесад", "чорсад", "панҷсад", "шашсад", "ҳафтсад", "ҳаштсад", "нӯҳсад" };

    public static string ToTajik(long number)
    {
        if (number == 0) return "сифр";
        var words = new List<string>();
        if (number < 0) { words.Add("минус"); number = -number; }

        var groups = new (long Div, string Name)[] { (1_000_000_000, "миллиард"), (1_000_000, "миллион"), (1_000, "ҳазор") };
        foreach (var g in groups)
        {
            var n = (int)(number / g.Div);
            number %= g.Div;
            if (n == 0) continue;
            // «ҳазор» без «як»: 1000 = ҳазор, 2000 = ду ҳазор
            if (!(n == 1 && g.Div == 1_000)) words.AddRange(TjTriad(n));
            words.Add(g.Name);
        }
        if (number > 0) words.AddRange(TjTriad((int)number));

        // Части числа соединяются изафетом «-у» / «-ю»: бисту як, саду бист, ҳазору сесад.
        for (var i = 0; i < words.Count - 1; i++)
            if (words[i] != "минус" && !IsMultiplierFollowing(words, i)) words[i] = Connect(words[i]);

        return string.Join(' ', words);
    }

    private static bool IsMultiplierFollowing(List<string> words, int i) =>
        words[i + 1] is "ҳазор" or "миллион" or "миллиард";

    private static List<string> TjTriad(int n)
    {
        var parts = new List<string>();
        if (n / 100 > 0) parts.Add(TjHundreds[n / 100]);
        var rest = n % 100;
        if (rest is >= 10 and < 20) parts.Add(TjTeens[rest - 10]);
        else
        {
            if (rest / 10 > 0) parts.Add(TjTens[rest / 10]);
            if (rest % 10 > 0) parts.Add(TjUnits[rest % 10]);
        }
        return parts;
    }

    private static string Connect(string word)
    {
        if (word.EndsWith('ӣ')) return word[..^1] + "ию";
        return "аеиоуэюяӯ".Contains(word[^1]) ? word + "ю" : word + "у";
    }

    public static string MoneyTajik(decimal amount, Currency currency)
    {
        var whole = (long)Math.Truncate(amount);
        var cents = (int)Math.Round((amount - whole) * 100);
        var main = currency == Currency.Tjs ? "сомонӣ" : "доллари ИМА";
        var sub = currency == Currency.Tjs ? "дирам" : "сент";
        return Capitalize($"{ToTajik(whole)} {main} {cents:00} {sub}");
    }

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
}
