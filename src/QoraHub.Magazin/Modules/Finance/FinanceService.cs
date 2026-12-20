using System.Data;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Shifts;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Finance;

public sealed record LedgerRowDto(Guid Id, DateTimeOffset OccurredAt, LedgerType Type, PaymentMethod PaymentMethod,
    long TillAmount, string? EmployeeName, string? Details, string? Comment, bool IsReversed, Guid? ShiftId = null);

/// <summary>Cash desk operations: expenses, cash in/out, journal history (DOMAIN_RULES §7).</summary>
public sealed class FinanceService(
    IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, IdempotencyService ops, TimeProvider time, INoticeSink notices)
{
    public async Task<Guid> AddExpenseAsync(Guid operationId, Guid categoryId, long amount, PaymentMethod method, string? comment)
    {
        var actor = await actors.RequireAsync(Permissions.ExpensesCreate);
        Ledger.EnsureAmount(amount);
        Ledger.EnsureTillMethod(method);
        return await ops.ExecuteAsync(operationId, "finance.expense", actor.ClubId, request: new { categoryId, amount, method }, operation: async db =>
        {
            var ctx = await ContextAsync(db, actor, operationId, time.GetUtcNow());
            if (!await db.ExpenseCategories.AnyAsync(c => c.Id == categoryId && c.ArchivedAt == null))
                throw new DomainException(ErrorCodes.NotFound);
            var entry = Ledger.Expense(db, ctx, categoryId, amount, method, comment);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "finance.expense", "LedgerEntry", entry.Id, newValue: new { amount, method, comment });
            return entry.Id;
        }, isolation: IsolationLevel.Serializable);
    }

    /// <summary>Cash put into (+) or taken out of (−) the till. Comment required.</summary>
    public async Task<Guid> MoveCashAsync(Guid operationId, long amount, string comment)
    {
        var actor = await actors.RequireAsync(Permissions.ShiftsOperate);
        if (string.IsNullOrWhiteSpace(comment)) throw new DomainException(ErrorCodes.ValidationFailed);
        return await ops.ExecuteAsync(operationId, "finance.cash_move", actor.ClubId, request: new { amount }, operation: async db =>
        {
            var ctx = await ContextAsync(db, actor, operationId, time.GetUtcNow());
            var entry = Ledger.CashMove(db, ctx, amount, comment);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "finance.cash_move", "LedgerEntry", entry.Id, newValue: new { amount, comment });
            return entry.Id;
        }, isolation: IsolationLevel.Serializable);
    }

    /// <summary>Correct a mistaken expense or cash move by an exact reversal (no deletes). Needs finance.adjust.</summary>
    public async Task<Guid> ReverseEntryAsync(Guid operationId, Guid entryId, string comment)
    {
        var actor = await actors.RequireAsync(Permissions.FinanceAdjust);
        if (string.IsNullOrWhiteSpace(comment)) throw new DomainException(ErrorCodes.ValidationFailed);
        string? noticeText = null;
        var result = await ops.ExecuteAsync(operationId, "finance.reverse", actor.ClubId, async db =>
        {
            var ctx = await ContextAsync(db, actor, operationId, time.GetUtcNow());
            var entry = await db.LedgerEntries.FirstOrDefaultAsync(e => e.Id == entryId) ?? throw new DomainException(ErrorCodes.NotFound);
            if (entry.Type is not (LedgerType.Expense or LedgerType.CashIn or LedgerType.CashOut)) throw new DomainException(ErrorCodes.ValidationFailed);
            if (await db.LedgerEntries.AnyAsync(r => r.ReversalOfId == entry.Id)) throw new DomainException(ErrorCodes.ValidationFailed);
            var reversal = Ledger.Reverse(db, ctx, entry, comment);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "finance.reversed", "LedgerEntry", entry.Id, newValue: new { reversal.Id, comment });
            noticeText = $"↩️ Сторно: {Web.Fmt.Money(Math.Abs(entry.TillAmount))} сум ({entry.Type}), {actor.DisplayName}. Причина: {comment}";
            return reversal.Id;
        }, IsolationLevel.Serializable);
        if (noticeText is not null) notices.Publish(new Notice(NoticeKinds.Refund, noticeText));
        return result;
    }

    public async Task<IReadOnlyList<LedgerRowDto>> ListShiftEntriesAsync(Guid shiftId)
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.FinanceView) && !actor.Has(Permissions.ShiftsOperate)) throw new DomainException(ErrorCodes.Forbidden);
        await using var db = await dbf.CreateDbContextAsync();
        return await ProjectRows(db.LedgerEntries.AsNoTracking().Where(e => e.ShiftId == shiftId), db);
    }

    /// <summary>«Скачать Excel»: every operation of a period (owner / finance).</summary>
    public async Task<IReadOnlyList<LedgerRowDto>> ListRangeAsync(DateTimeOffset from, DateTimeOffset to)
    {
        await actors.RequireAsync(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        return await ProjectRows(db.LedgerEntries.AsNoTracking().Where(e => e.OccurredAt >= from && e.OccurredAt < to), db, 200_000);
    }

    internal static async Task<MoneyContext> ContextAsync(QoraHubDbContext db, Actor actor, Guid operationId, DateTimeOffset now) =>
        new(actor.ClubId, await ShiftService.RequireOpenShiftAsync(db), actor.EmployeeId, operationId, now);

    private static async Task<IReadOnlyList<LedgerRowDto>> ProjectRows(IQueryable<LedgerEntry> q, QoraHubDbContext db, int take = 1000) =>
        await q.OrderByDescending(e => e.OccurredAt).Take(take)
            .Select(e => new LedgerRowDto(e.Id, e.OccurredAt, e.Type, e.PaymentMethod, e.TillAmount,
                db.Employees.Where(x => x.Id == e.EmployeeId).Select(x => x.DisplayName).FirstOrDefault(),
                db.ExpenseCategories.Where(c => c.Id == e.ExpenseCategoryId).Select(c => c.Name).FirstOrDefault()
                    ?? db.Sales.Where(s => s.Id == e.SaleId).Select(s => "№" + s.Number).FirstOrDefault()
                    ?? db.SaleReturns.Where(r => r.Id == e.SaleReturnId).Select(r => db.Sales.Where(s => s.Id == r.SaleId).Select(s => "№" + s.Number).FirstOrDefault()).FirstOrDefault(),
                e.Comment,
                db.LedgerEntries.Any(r => r.ReversalOfId == e.Id),
                e.ShiftId))
            .ToListAsync();
}
