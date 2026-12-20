using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Finance;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Shifts;

/// <summary>One ledger row with the type of the entry it reverses (for reversals). Input of every money total.</summary>
public sealed record LedgerFact(
    LedgerType Type, PaymentMethod Method, long Till, LedgerType? OrigType,
    DateTimeOffset OccurredAt, Guid? ShiftId, Guid? EmployeeId, Guid? ExpenseCategoryId)
{
    public static async Task<List<LedgerFact>> LoadAsync(IQueryable<LedgerEntry> entries, QoraHubDbContext db) =>
        await entries
            .Select(e => new LedgerFact(
                e.Type, e.PaymentMethod, e.TillAmount,
                e.ReversalOfId == null ? null : db.LedgerEntries.Where(o => o.Id == e.ReversalOfId).Select(o => (LedgerType?)o.Type).FirstOrDefault(),
                e.OccurredAt, e.ShiftId, e.EmployeeId, e.ExpenseCategoryId))
            .ToListAsync();

    /// <summary>The business type this row counts for: a reversal counts (negatively) for what it reverses.</summary>
    public LedgerType Kind => Type == LedgerType.Reversal && OrigType is { } o ? o : Type;
    public bool IsReversal => Type == LedgerType.Reversal;
}

/// <summary>Money of a shift / day / period, computed from the ledger (R-FIN-6). Positive = into the till.</summary>
public sealed record ShiftTotals
{
    public long SalesCash { get; init; }
    public long SalesCard { get; init; }
    /// <summary>Money given back for returns (positive numbers).</summary>
    public long ReturnsCash { get; init; }
    public long ReturnsCard { get; init; }
    public long ExpensesCash { get; init; }
    public long ExpensesCard { get; init; }
    /// <summary>Cash put in (+) and taken out (−), net.</summary>
    public long CashIn { get; init; }
    public long CashOut { get; init; }

    public long NetCash => SalesCash - ReturnsCash + CashIn - CashOut - ExpensesCash;
    public long NetCard => SalesCard - ReturnsCard - ExpensesCard;
    public long Total => NetCash + NetCard;
    /// <summary>Sales minus returns (cash and card).</summary>
    public long Revenue => SalesCash + SalesCard - ReturnsCash - ReturnsCard;
    public long Returns => ReturnsCash + ReturnsCard;
    public long Expenses => ExpensesCash + ExpensesCard;

    public static ShiftTotals From(IEnumerable<LedgerFact> facts)
    {
        var rows = facts as IReadOnlyCollection<LedgerFact> ?? facts.ToList();
        long Net(LedgerType kind, PaymentMethod m) => rows.Where(r => r.Kind == kind && r.Method == m).Sum(r => r.Till);
        return new ShiftTotals
        {
            SalesCash = Net(LedgerType.Sale, PaymentMethod.Cash),
            SalesCard = Net(LedgerType.Sale, PaymentMethod.Card),
            ReturnsCash = -Net(LedgerType.SaleReturn, PaymentMethod.Cash),
            ReturnsCard = -Net(LedgerType.SaleReturn, PaymentMethod.Card),
            ExpensesCash = -Net(LedgerType.Expense, PaymentMethod.Cash),
            ExpensesCard = -Net(LedgerType.Expense, PaymentMethod.Card),
            CashIn = Net(LedgerType.CashIn, PaymentMethod.Cash),
            CashOut = -Net(LedgerType.CashOut, PaymentMethod.Cash),
        };
    }
}
