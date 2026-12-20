using System.Globalization;

namespace QoraHub.Magazin.Modules.Sales;

/// <summary>Quantities in thousandths of the unit and the money math of a receipt. Pure functions, no database.</summary>
public static class Qty
{
    /// <summary>1 unit = 1000 (1 кг = 1000 г, 1 л = 1000 мл, 1 шт = 1000).</summary>
    public const long Scale = 1000;
    /// <summary>A sane upper bound for one line or one stock value (one million units).</summary>
    public const long Max = 1_000_000 * Scale;

    public static long Units(long whole) => whole * Scale;

    /// <summary>«1», «0,35», «0.350», «1 250,5». At most 3 digits after the comma; pieces only whole; must be > 0 unless allowZero.
    /// For kg and l the small unit can be typed too: «350 г» / «350g» = 0,350 кг, «500 мл» / «500ml» = 0,5 л.</summary>
    public static bool TryParse(string? text, ProductUnit unit, out long qty, bool allowZero = false, bool allowNegative = false)
    {
        qty = 0;
        var t = (text ?? "").Replace(" ", "").Replace("\u00A0", "").Replace(',', '.').ToLowerInvariant();
        var small = unit switch
        {
            ProductUnit.Kilogram => new[] { "гр", "г", "gr", "g" },
            ProductUnit.Liter => ["мл", "ml"],
            _ => [],
        };
        var big = unit switch
        {
            ProductUnit.Kilogram => new[] { "кг", "kg" },
            ProductUnit.Liter => ["л", "l"],
            _ => ["шт", "dona"],
        };
        // The longest ending wins: «кг» is kilograms, not «к» + grams; «мл» is millilitres, not «м» + litres.
        var ending = big.Select(x => (Text: x, Small: false)).Concat(small.Select(x => (Text: x, Small: true)))
            .Where(x => t.EndsWith(x.Text, StringComparison.Ordinal)).OrderByDescending(x => x.Text.Length).FirstOrDefault();
        if (ending.Text is not null && !ending.Small) t = t[..^ending.Text.Length];
        else if (ending.Text is { } sm)
        {
            var digits = t[..^sm.Length];
            if (digits.Length == 0 || digits.Length > 12 || digits.Any(c => !char.IsAsciiDigit(c))) return false;
            var v = long.Parse(digits, CultureInfo.InvariantCulture);
            if (v > Max || (v == 0 && !allowZero)) return false;
            qty = v;
            return true;
        }
        if (t.Length == 0) return false;
        var negative = allowNegative && (t[0] == '-' || t[0] == '−');
        if (negative) t = t[1..];
        if (t.Length == 0 || t.Any(c => !char.IsAsciiDigit(c) && c != '.') || t.Count(c => c == '.') > 1) return false;
        var parts = t.Split('.');
        if (parts[0].Length == 0) parts[0] = "0";
        var frac = parts.Length > 1 ? parts[1] : "";
        if (frac.Length > 3 || parts[0].Length > 9) return false;
        if (unit == ProductUnit.Piece && frac.Trim('0').Length > 0) return false;
        var value = long.Parse(parts[0], CultureInfo.InvariantCulture) * Scale + (frac.Length == 0 ? 0 : long.Parse(frac.PadRight(3, '0'), CultureInfo.InvariantCulture));
        if (value > Max) return false;
        if (value == 0 && !allowZero) return false;
        qty = negative ? -value : value;
        return true;
    }

    /// <summary>Plain number for an input field: «2», «0,35».</summary>
    public static string Number(long qty)
    {
        var sign = qty < 0 ? "-" : "";
        var a = Math.Abs(qty);
        var whole = a / Scale;
        var frac = a % Scale;
        return sign + (frac == 0 ? whole.ToString(CultureInfo.InvariantCulture) : $"{whole},{frac:000}".TrimEnd('0'));
    }

    /// <summary>Price × quantity, rounded half away from zero to a whole sum.</summary>
    public static long Amount(long pricePerUnit, long qty) =>
        (long)Math.Round((decimal)pricePerUnit * qty / Scale, MidpointRounding.AwayFromZero);

    /// <summary>Splits a receipt discount over the lines in proportion to their sums (largest remainder),
    /// so the parts add up exactly and no line gets more than its sum.</summary>
    public static long[] SplitDiscount(IReadOnlyList<long> gross, long discount)
    {
        var total = gross.Sum();
        if (discount < 0 || discount > total) throw new ArgumentOutOfRangeException(nameof(discount));
        var parts = new long[gross.Count];
        if (discount == 0 || total == 0) return parts;
        var remainders = new decimal[gross.Count];
        for (var i = 0; i < gross.Count; i++)
        {
            var exact = (decimal)gross[i] * discount / total;
            parts[i] = (long)Math.Floor(exact);
            remainders[i] = exact - parts[i];
        }
        var left = discount - parts.Sum();
        foreach (var i in Enumerable.Range(0, gross.Count).OrderByDescending(i => remainders[i]).ThenBy(i => i))
        {
            if (left == 0) break;
            if (parts[i] < gross[i]) { parts[i]++; left--; }
        }
        return parts;
    }

    /// <summary>The part of a line's money that goes with <paramref name="qty"/> of it being returned. The last return of a
    /// line gets exactly what is left, so the returns of a line never add up to more or less than was paid.</summary>
    public static long ReturnShare(long lineAmount, long lineQty, long alreadyQty, long alreadyAmount, long qty)
    {
        if (qty <= 0 || alreadyQty + qty > lineQty) throw new ArgumentOutOfRangeException(nameof(qty));
        if (alreadyQty + qty == lineQty) return lineAmount - alreadyAmount;
        var share = (long)Math.Round((decimal)lineAmount * qty / lineQty, MidpointRounding.AwayFromZero);
        return Math.Min(share, lineAmount - alreadyAmount);
    }

    /// <summary>Discount in per cent → whole sums of the subtotal.</summary>
    public static long Percent(long subtotal, decimal percent) =>
        (long)Math.Round(subtotal * percent / 100m, MidpointRounding.AwayFromZero);
}
