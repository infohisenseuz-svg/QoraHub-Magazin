using System.Globalization;
using QoraHub.Magazin.Modules.Clubs;

namespace QoraHub.Magazin.Web;

/// <summary>Display formatting. Money: whole sums with thin grouping; time: club time zone.</summary>
public static class Fmt
{
    private static readonly NumberFormatInfo MoneyFormat = new() { NumberGroupSeparator = " ", NumberGroupSizes = [3] };

    public static string Money(long amount) => amount.ToString("#,0", MoneyFormat);

    public static string SignedMoney(long amount) => (amount > 0 ? "+" : amount < 0 ? "−" : "") + Money(Math.Abs(amount));

    public static string Time(DateTimeOffset utc, string timeZone) => ClubClock.ToLocal(utc, ClubClock.Zone(timeZone)).ToString("HH:mm");

    public static string Date(DateTimeOffset utc, string timeZone) => ClubClock.ToLocal(utc, ClubClock.Zone(timeZone)).ToString("dd.MM.yyyy");

    public static string DateTime(DateTimeOffset utc, string timeZone) => ClubClock.ToLocal(utc, ClubClock.Zone(timeZone)).ToString("dd.MM HH:mm");

    /// <summary>1:05 for an hour and more, otherwise 0:42; never negative.</summary>
    public static string Remaining(TimeSpan left)
    {
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        return $"{(int)left.TotalHours}:{left.Minutes:00}";
    }

    /// <summary>0.45 R-ADMIN-LIVE: «1:24:05» for the ticking hall timers (the same text app.js writes every second).</summary>
    public static string Clock(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>For the data-until / data-since attributes read by app.js.</summary>
    public static long UnixMs(DateTimeOffset t) => t.ToUnixTimeMilliseconds();

    /// <summary>Card style: «1ч 52м», «38м».</summary>
    public static string Short(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        var (h, m) = Uz ? ("s", "d") : ("ч", "м");
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}{h} {t.Minutes:00}{m}" : $"{Math.Max(0, (int)t.TotalMinutes)}{m}";
    }

    /// <summary>«1 ч 30 мин» / «1 soat 30 daq» (1.15.4: Uzbek pages used to show Russian units).</summary>
    public static string Duration(int minutes)
    {
        var (h, m) = Uz ? ("soat", "daq") : ("ч", "мин");
        return minutes < 60 ? $"{Math.Max(0, minutes)} {m}" : minutes % 60 == 0 ? $"{minutes / 60} {h}" : $"{minutes / 60} {h} {minutes % 60} {m}"; // 0.94: «0 мин», not «0 ч»
    }

    /// <summary>Stage 1: «3 шт», «350 г», «1,25 кг», «500 мл», «2 л» (Uzbek: dona, g, kg, ml, l).</summary>
    public static string Qty(long qty, Modules.Sales.ProductUnit unit)
    {
        var sign = qty < 0 ? "−" : "";
        var a = Math.Abs(qty);
        return unit switch
        {
            Modules.Sales.ProductUnit.Kilogram when a < Modules.Sales.Qty.Scale => $"{sign}{a} {(Uz ? "g" : "г")}",
            Modules.Sales.ProductUnit.Liter when a < Modules.Sales.Qty.Scale => $"{sign}{a} {(Uz ? "ml" : "мл")}",
            _ => $"{sign}{Group(Modules.Sales.Qty.Number(a))} {Unit(unit)}",
        };
    }

    /// <summary>«шт», «кг», «л» — for «цена за кг».</summary>
    public static string Unit(Modules.Sales.ProductUnit unit) => unit switch
    {
        Modules.Sales.ProductUnit.Kilogram => Uz ? "kg" : "кг",
        Modules.Sales.ProductUnit.Liter => Uz ? "l" : "л",
        _ => Uz ? "dona" : "шт",
    };

    private static string Group(string number)
    {
        var parts = number.Split(',');
        var whole = long.Parse(parts[0], CultureInfo.InvariantCulture).ToString("#,0", MoneyFormat);
        return parts.Length > 1 ? whole + "," + parts[1] : whole;
    }

    private static bool Uz => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "uz";

    public static string Phone(string? e164) =>
        e164 is { Length: 13 } p && p.StartsWith("+998") ? $"+998 {p[4..6]} {p[6..9]} {p[9..11]} {p[11..13]}" : e164 ?? "";

    /// <summary>Whole sums only: digits and spaces ("50 000"). A minus, comma, dot or letter is an error, not silently dropped
    /// ("-5" must not become 5 and "12,5" must not become 125).</summary>
    public static bool TryParseMoney(string? text, out long amount)
    {
        amount = 0;
        var t = text ?? "";
        if (t.Any(c => !char.IsAsciiDigit(c) && !char.IsWhiteSpace(c))) return false;
        var digits = new string(t.Where(char.IsAsciiDigit).ToArray());
        return long.TryParse(digits, out amount) && amount >= 0;
    }
}
