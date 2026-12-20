using QoraHub.Magazin.Modules.Finance;

namespace QoraHub.Magazin.Components.Shared;

/// <summary>The kinds of operation in «Касса».</summary>
public enum OpFilter { All, Sales, Returns, Expenses, CashMoves, Refunds }

public static class LedgerView
{
    public static readonly IReadOnlyList<OpFilter> Filters = Enum.GetValues<OpFilter>();

    public static bool Match(LedgerRowDto e, OpFilter f) => f switch
    {
        OpFilter.Sales => e.Type == LedgerType.Sale,
        OpFilter.Returns => e.Type == LedgerType.SaleReturn,
        OpFilter.Expenses => e.Type == LedgerType.Expense,
        OpFilter.CashMoves => e.Type is LedgerType.CashIn or LedgerType.CashOut,
        OpFilter.Refunds => e.Type == LedgerType.Reversal,
        _ => true,
    };

    public static string Badge(LedgerType t) => t switch
    {
        LedgerType.Sale => "badge-ok",
        LedgerType.SaleReturn => "badge-warn",
        LedgerType.Expense => "badge-danger",
        LedgerType.CashIn => "badge-ok",
        LedgerType.CashOut => "badge-warn",
        _ => "badge-muted",
    };
}

/// <summary>1.7 R-CASH-17: how «Касса» shows its rows — money outside the till, the search, the day lines.</summary>
public static class CashView
{
    public static string AmountText(LedgerRowDto e) => Web.Fmt.SignedMoney(e.TillAmount);

    /// <summary>R-CASH-17-13: a word of the details, the employee, the comment, or a sum («50000», «50 000»).</summary>
    public static bool Matches(LedgerRowDto e, string? query)
    {
        var q = (query ?? "").Trim();
        if (q.Length == 0) return true;
        if ((e.Details?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (e.EmployeeName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (e.Comment?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)) return true;
        var digits = new string(q.Where(char.IsAsciiDigit).ToArray());
        return digits.Length > 0 && digits.Length == q.Count(c => !char.IsWhiteSpace(c))
            && Math.Abs(e.TillAmount).ToString().Contains(digits);
    }

    /// <summary>R-CASH-17-6: the club's day of each row (newest first) and whether a day line goes before it.</summary>
    public static IEnumerable<(LedgerRowDto Row, DateOnly? NewDay)> WithDays(IEnumerable<LedgerRowDto> rows, string timeZone)
    {
        var zone = Modules.Clubs.ClubClock.Zone(timeZone);
        DateOnly? last = null;
        foreach (var e in rows)
        {
            var day = DateOnly.FromDateTime(Modules.Clubs.ClubClock.ToLocal(e.OccurredAt, zone));
            yield return (e, day != last ? day : null);
            last = day;
        }
    }
}
