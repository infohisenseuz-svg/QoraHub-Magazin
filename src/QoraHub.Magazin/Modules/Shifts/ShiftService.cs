using System.Data;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Shifts;

public sealed record ShiftDto(Guid Id, DateTimeOffset OpenedAt, string OpenedByName, long OpeningCash,
    DateTimeOffset? ClosedAt, string? ClosedByName, long? ExpectedCash, long? CountedCash, long? CashDifference, string? Comment,
    string? HandoverNote = null);

public sealed class ShiftService(
    IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit,
    IdempotencyService ops, TimeProvider time, INoticeSink notices)
{
    /// <summary>R-SHIFT-7: warn when a shift stays open too long.</summary>
    public static readonly TimeSpan LongShift = TimeSpan.FromHours(16);

    public async Task<ShiftDto?> GetOpenAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        return await Project(db.Shifts.AsNoTracking().Where(s => s.ClosedAt == null), db).FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<ShiftDto>> ListRecentAsync(int take = 30)
    {
        await actors.RequireAsync(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        return await Project(db.Shifts.AsNoTracking().OrderByDescending(s => s.OpenedAt).Take(take), db).ToListAsync();
    }

    /// <summary>Opening cash suggestion = counted cash of the last closed shift.</summary>
    public async Task<long> SuggestOpeningCashAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Shifts.AsNoTracking().Where(s => s.ClosedAt != null)
            .OrderByDescending(s => s.ClosedAt).Select(s => s.CountedCash ?? 0).FirstOrDefaultAsync();
    }

    /// <summary>R-SHIFT-9: opening a shift needs the PIN of the employee who is logged in.</summary>
    public async Task<Guid> OpenAsync(Guid operationId, long openingCash, string? pin)
    {
        var actor = await actors.RequireAsync(Permissions.ShiftsOperate);
        if (openingCash < 0) throw new DomainException(ErrorCodes.AmountInvalid);
        await CheckOwnPinAsync(actor, pin);
        return await ops.ExecuteAsync(operationId, "shift.open", actor.ClubId, async db =>
        {
            if (await db.Shifts.AnyAsync(s => s.ClosedAt == null)) throw new DomainException(ErrorCodes.ShiftAlreadyOpen);
            var shift = new Shift
            {
                Id = Ids.New(time), ClubId = actor.ClubId, OpenedAt = time.GetUtcNow(),
                OpenedBy = actor.EmployeeId, OpeningCash = openingCash,
            };
            db.Shifts.Add(shift);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "shift.opened", "Shift", shift.Id, newValue: new { openingCash });
            return shift.Id;
        }, IsolationLevel.Serializable);
    }

    /// <summary>
    /// Wrong PINs are counted and audited in their own transaction (so the shift transaction can't roll them back);
    /// 5 wrong → the same pause as the login. A right PIN resets the counter.
    /// </summary>
    private async Task CheckOwnPinAsync(Actor actor, string? pin)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.FirstAsync(e => e.Id == actor.EmployeeId);
        await StaffAuthService.CheckPinAsync(db, emp, pin, time.GetUtcNow(), audit, "shift.open_pin_failed");
        if (emp.FailedPinCount != 0) { emp.FailedPinCount = 0; await db.SaveChangesAsync(); }
    }

    /// <summary>R-SHIFT-4: expected cash from the ledger; the counted amount and the difference are recorded.</summary>
    public async Task<ShiftDto> CloseAsync(Guid operationId, long countedCash, string? comment, string? handoverNote = null)
    {
        var actor = await actors.RequireAsync(Permissions.ShiftsOperate);
        if (countedCash < 0) throw new DomainException(ErrorCodes.AmountInvalid);
        handoverNote = string.IsNullOrWhiteSpace(handoverNote) ? null : handoverNote.Trim();
        if (handoverNote?.Length > MaxHandoverNote || comment?.Trim().Length > 500) throw new DomainException(ErrorCodes.ValidationFailed);
        var shiftId = await ops.ExecuteAsync(operationId, "shift.close", actor.ClubId, async db =>
        {
            var shift = await db.Shifts.FirstOrDefaultAsync(s => s.ClosedAt == null)
                ?? throw new DomainException(ErrorCodes.ShiftNotOpen);
            // R-SHIFT-8 (0.32.3): the till is closed by whoever opened the shift, or by the owner — nobody else.
            if (!actor.IsOwner && shift.OpenedBy != actor.EmployeeId)
                throw new DomainException(ErrorCodes.ShiftCloseNotYours)
                {
                    Args = [await db.Employees.Where(e => e.Id == shift.OpenedBy).Select(e => e.DisplayName).FirstOrDefaultAsync() ?? "?"],
                };
            var totals = await ComputeTotalsAsync(db, shift.Id);
            shift.ClosedAt = time.GetUtcNow();
            shift.ClosedBy = actor.EmployeeId;
            shift.ExpectedCash = shift.OpeningCash + totals.NetCash;
            shift.CountedCash = countedCash;
            shift.CashDifference = countedCash - shift.ExpectedCash;
            shift.Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
            shift.HandoverNote = handoverNote;
            audit.Add(db, actor.ClubId, actor.EmployeeId, "shift.closed", "Shift", shift.Id,
                newValue: new { shift.ExpectedCash, countedCash, shift.CashDifference });
            return shift.Id;
        }, IsolationLevel.Serializable);

        await using var read = await dbf.CreateDbContextAsync();
        var closed = await Project(read.Shifts.AsNoTracking().Where(s => s.Id == shiftId), read).SingleAsync();
        var diff = closed.CashDifference ?? 0;
        notices.Publish(new Notice(NoticeKinds.ShiftClosed,
            $"{(diff == 0 ? "✅" : "⚠️")} Смена закрыта ({actor.DisplayName}). По системе {Web.Fmt.Money(closed.ExpectedCash ?? 0)}, "
            + $"пересчитано {Web.Fmt.Money(closed.CountedCash ?? 0)}, разница {Web.Fmt.SignedMoney(diff)} сум."));
        return closed;
    }

    public const int MaxHandoverNote = 500;

    /// <summary>R-ADMIN-EASY-6 (0.93): the last closed shift if it left a note for the next shift (null = no note).</summary>
    public async Task<ShiftDto?> LastHandoverAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var last = await Project(db.Shifts.AsNoTracking().Where(s => s.ClosedAt != null).OrderByDescending(s => s.ClosedAt).Take(1), db).FirstOrDefaultAsync();
        return last?.HandoverNote is null ? null : last;
    }

    /// <summary>R-SIMPLE-4 (0.94): «Касса» with no shift open shows how the last shift ended (same rights as the open shift's totals).</summary>
    public async Task<(ShiftDto Shift, ShiftTotals Totals)?> LastClosedWithTotalsAsync()
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.ShiftsOperate) && !actor.Has(Permissions.FinanceView))
            throw new DomainException(ErrorCodes.Forbidden);
        await using var db = await dbf.CreateDbContextAsync();
        var last = await Project(db.Shifts.AsNoTracking().Where(s => s.ClosedAt != null).OrderByDescending(s => s.ClosedAt).Take(1), db).FirstOrDefaultAsync();
        if (last is null) return null;
        return (last, await ComputeTotalsAsync(db, last.Id));
    }

    public async Task<ShiftTotals> GetTotalsAsync(Guid shiftId)
    {
        await actors.RequireAsync(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        return await ComputeTotalsAsync(db, shiftId);
    }

    /// <summary>Totals of the currently open shift for the shift owner screen (needs shifts.operate or finance.view).</summary>
    public async Task<(ShiftDto Shift, ShiftTotals Totals)?> GetOpenWithTotalsAsync()
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.ShiftsOperate) && !actor.Has(Permissions.FinanceView))
            throw new DomainException(ErrorCodes.Forbidden);
        await using var db = await dbf.CreateDbContextAsync();
        var shift = await Project(db.Shifts.AsNoTracking().Where(s => s.ClosedAt == null), db).FirstOrDefaultAsync();
        if (shift is null) return null;
        return (shift, await ComputeTotalsAsync(db, shift.Id));
    }


    /// <summary>R-SHIFT-8 (0.32.3): may the current employee close the open shift (its opener or the owner)? For the «Закрыть смену» button.</summary>
    public async Task<bool> CanCloseOpenShiftAsync()
    {
        var actor = await actors.RequireAsync();
        if (!actor.Has(Permissions.ShiftsOperate)) return false;
        if (actor.IsOwner) return true;
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Shifts.AsNoTracking().AnyAsync(s => s.ClosedAt == null && s.OpenedBy == actor.EmployeeId);
    }

    /// <summary>Open shift id or shift_not_open (R-SHIFT-2). Call inside the operation's transaction.</summary>
    public static async Task<Guid> RequireOpenShiftAsync(QoraHubDbContext db) =>
        await db.Shifts.Where(s => s.ClosedAt == null).Select(s => (Guid?)s.Id).FirstOrDefaultAsync()
        ?? throw new DomainException(ErrorCodes.ShiftNotOpen);

    public static Task<ShiftTotals> ComputeTotalsAsync(QoraHubDbContext db, Guid shiftId) =>
        ComputeTotalsAsync(db.LedgerEntries.Where(e => e.ShiftId == shiftId), db);

    /// <summary>Totals for any set of ledger entries (shift, business day, period). One definition for every screen.</summary>
    public static async Task<ShiftTotals> ComputeTotalsAsync(IQueryable<LedgerEntry> entries, QoraHubDbContext db) =>
        ShiftTotals.From(await LedgerFact.LoadAsync(entries, db));

    private static IQueryable<ShiftDto> Project(IQueryable<Shift> q, QoraHubDbContext db) =>
        q.Select(s => new ShiftDto(s.Id, s.OpenedAt,
            db.Employees.Where(e => e.Id == s.OpenedBy).Select(e => e.DisplayName).FirstOrDefault() ?? "?",
            s.OpeningCash, s.ClosedAt,
            db.Employees.Where(e => e.Id == s.ClosedBy).Select(e => e.DisplayName).FirstOrDefault(),
            s.ExpectedCash, s.CountedCash, s.CashDifference, s.Comment, s.HandoverNote));
}
