using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Finance;

/// <summary>What moved the money.</summary>
public enum LedgerType
{
    /// <summary>Money paid out of the till for the store's needs (till −).</summary>
    Expense,
    /// <summary>Exact opposite of an earlier entry (no deletes).</summary>
    Reversal,
    /// <summary>Cash put into the till during a shift (change money), till +, not revenue.</summary>
    CashIn,
    /// <summary>Cash taken out of the till during a shift (to the owner, to the bank), till −, not an expense.</summary>
    CashOut,
    /// <summary>A receipt paid at the till (till +, revenue). SaleId points at the receipt.</summary>
    Sale,
    /// <summary>Money given back for returned goods (till −, revenue −). SaleReturnId points at the return.</summary>
    SaleReturn,
}

/// <summary>Split: one purchase paid partly in cash, partly by card — the journal always gets a Cash line and a Card line.</summary>
public enum PaymentMethod { Cash, Card, Split, Other }

/// <summary>
/// Immutable money movement (DOMAIN_RULES §7). UPDATE/DELETE blocked by DB trigger.
/// TillAmount: ± money in the till (cash or card, see PaymentMethod).
/// </summary>
public sealed class LedgerEntry : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? EmployeeId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public LedgerType Type { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public long TillAmount { get; set; }
    public Guid? ExpenseCategoryId { get; set; }
    public Guid? ReversalOfId { get; set; }
    public Guid? SaleId { get; set; }
    public Guid? SaleReturnId { get; set; }
    public Guid OperationId { get; set; }
    public string? Comment { get; set; }
}

public sealed class ExpenseCategory : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset? ArchivedAt { get; set; }
}
