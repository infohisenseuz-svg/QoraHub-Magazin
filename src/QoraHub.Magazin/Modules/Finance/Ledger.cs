using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Finance;

/// <summary>Who performs a money operation inside a transaction.</summary>
public sealed record MoneyContext(Guid ClubId, Guid? ShiftId, Guid? EmployeeId, Guid OperationId, DateTimeOffset Now);

/// <summary>
/// The only place that writes LedgerEntries (R-FIN-1). Always called inside a transaction together with the business change.
/// </summary>
public static class Ledger
{
    public static void EnsureTillMethod(PaymentMethod method)
    {
        if (method is not (PaymentMethod.Cash or PaymentMethod.Card))
            throw new DomainException(ErrorCodes.PaymentMethodInvalid);
    }

    public static void EnsureAmount(long amount)
    {
        if (amount <= 0) throw new DomainException(ErrorCodes.AmountInvalid);
    }

    /// <summary>
    /// How a till payment of <paramref name="total"/> is taken. Split = <paramref name="cash"/> in cash, the rest by card;
    /// a part of 0 disappears (all cash → plain Cash, no cash → plain Card). Cash outside 0..total → amount_invalid.
    /// </summary>
    public static IReadOnlyList<(PaymentMethod Method, long Amount)> TillParts(long total, PaymentMethod method, long cash)
    {
        if (method != PaymentMethod.Split) return [(method, total)];
        if (cash < 0 || cash > total) throw new DomainException(ErrorCodes.AmountInvalid);
        if (cash == total) return [(PaymentMethod.Cash, total)];
        if (cash == 0) return [(PaymentMethod.Card, total)];
        return [(PaymentMethod.Cash, cash), (PaymentMethod.Card, total - cash)];
    }

    /// <summary>The method a purchase is shown with: Split only when both parts are there.</summary>
    public static PaymentMethod ShownMethod(IReadOnlyList<(PaymentMethod Method, long Amount)> parts) =>
        parts.Count == 1 ? parts[0].Method : PaymentMethod.Split;

    public static LedgerEntry Expense(QoraHubDbContext db, MoneyContext ctx, Guid categoryId, long amount, PaymentMethod method, string? comment)
    {
        EnsureAmount(amount);
        EnsureTillMethod(method);
        return Add(db, ctx, LedgerType.Expense, method, -amount, expenseCategoryId: categoryId, comment: comment);
    }

    /// <summary>Cash in (+) or out (−) of the till: not revenue, not an expense.</summary>
    public static LedgerEntry CashMove(QoraHubDbContext db, MoneyContext ctx, long amount, string? comment)
    {
        if (amount == 0) throw new DomainException(ErrorCodes.AmountInvalid);
        return Add(db, ctx, amount > 0 ? LedgerType.CashIn : LedgerType.CashOut, PaymentMethod.Cash, amount, comment: comment);
    }

    /// <summary>One payment part of a receipt (cash or card).</summary>
    public static LedgerEntry Sale(QoraHubDbContext db, MoneyContext ctx, PaymentMethod method, long amount, Guid saleId)
    {
        EnsureAmount(amount);
        EnsureTillMethod(method);
        var e = Add(db, ctx, LedgerType.Sale, method, amount);
        e.SaleId = saleId;
        return e;
    }

    /// <summary>Money given back for a return (till −).</summary>
    public static LedgerEntry SaleReturn(QoraHubDbContext db, MoneyContext ctx, PaymentMethod method, long amount, Guid returnId)
    {
        EnsureAmount(amount);
        EnsureTillMethod(method);
        var e = Add(db, ctx, LedgerType.SaleReturn, method, -amount);
        e.SaleReturnId = returnId;
        return e;
    }

    /// <summary>Exact opposite of an entry (no deletes).</summary>
    public static LedgerEntry Reverse(QoraHubDbContext db, MoneyContext ctx, LedgerEntry original, string? comment) =>
        Add(db, ctx, LedgerType.Reversal, original.PaymentMethod, -original.TillAmount,
            expenseCategoryId: original.ExpenseCategoryId, reversalOfId: original.Id, comment: comment);

    private static LedgerEntry Add(QoraHubDbContext db, MoneyContext ctx, LedgerType type, PaymentMethod method, long till,
        Guid? expenseCategoryId = null, Guid? reversalOfId = null, string? comment = null)
    {
        var entry = new LedgerEntry
        {
            Id = Guid.CreateVersion7(ctx.Now),
            ClubId = ctx.ClubId,
            ShiftId = ctx.ShiftId,
            EmployeeId = ctx.EmployeeId,
            OccurredAt = ctx.Now,
            Type = type,
            PaymentMethod = method,
            TillAmount = till,
            ExpenseCategoryId = expenseCategoryId,
            ReversalOfId = reversalOfId,
            OperationId = ctx.OperationId,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
        };
        db.LedgerEntries.Add(entry);
        return entry;
    }
}
