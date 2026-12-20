using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Clubs;
using QoraHub.Magazin.Modules.Shifts;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

/// <summary>
/// R-PAY (owner 2026-10-04, 0.26): how an employee is paid. A shift counts for the employee who opened it.
/// Pay = hours × PerHour + shifts × PerShift + ShopPercent % of the shop revenue + RevenuePercent % of the play revenue of his shifts
/// − cash shortages (when DeductShortage) + manual adjustments.
/// </summary>
public sealed class EmployeePay : IClubOwned
{
    public Guid EmployeeId { get; set; }
    public Guid ClubId { get; set; }
    public long PerHour { get; set; }
    public long PerShift { get; set; }
    public int ShopPercent { get; set; }
    public int RevenuePercent { get; set; }
    public bool DeductShortage { get; set; }
}

/// <summary>A bonus (+) or a fine (−) for a month, with a reason.</summary>
public sealed class PayAdjustment : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid EmployeeId { get; set; }
    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }
    public long Amount { get; set; }
    public string Comment { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public Guid CreatedBy { get; set; }
}

/// <summary>«Выплачено»: what was paid for a month (the owner pays outside the program).</summary>
public sealed class PayPayout : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly Month { get; set; }
    public long Amount { get; set; }
    public DateTimeOffset PaidAt { get; set; }
    public Guid PaidBy { get; set; }
}

public sealed record PayRuleDto(Guid EmployeeId, string Name, long PerHour, long PerShift, int ShopPercent, int RevenuePercent, bool DeductShortage);

public sealed record PayrollRow(Guid EmployeeId, string Name, int Shifts, double Hours, long ForHours, long ForShifts, long ShopRevenue, long ForShop,
    long PlayRevenue, long ForRevenue, long Shortage, long Adjustments, long Total, long Paid)
{
    public long Left => Total - Paid;
}

public sealed record PayAdjustmentDto(Guid Id, Guid EmployeeId, long Amount, string Comment, DateTimeOffset At);

/// <summary>0.46: one «Выплачено» record of the month.</summary>
public sealed record PayPayoutDto(Guid EmployeeId, long Amount, DateTimeOffset PaidAt);

/// <summary>0.46 «Зарплата» cards: the role of each employee, the payouts of the month and the cash shortage of each employee's
/// closed shifts of the month — whether or not his rule deducts it (the pay itself still comes only from <see cref="PayrollService.MonthAsync"/>).</summary>
public sealed record PayMonthInfo(string TimeZone, IReadOnlyDictionary<Guid, string> Roles, IReadOnlyList<PayPayoutDto> Payouts,
    IReadOnlyDictionary<Guid, long> CashShortage);

public sealed class PayrollService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, TimeProvider time)
{
    private async Task<Actor> OwnerAsync()
    {
        var actor = await actors.RequireAsync();
        if (!actor.IsOwner) throw new DomainException(ErrorCodes.OwnerOnly);
        return actor;
    }

    public async Task<IReadOnlyList<PayRuleDto>> RulesAsync()
    {
        await OwnerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var rules = await db.Set<EmployeePay>().AsNoTracking().ToDictionaryAsync(r => r.EmployeeId);
        // 1.13 R-REST-13-19: the owner is not on the pay list with the admins — unless a rate was set for him
        return (await db.Employees.AsNoTracking().Where(e => e.ArchivedAt == null && (!e.Role.IsOwner || rules.Keys.Contains(e.Id)))
                .OrderBy(e => e.DisplayName).ToListAsync())
            .Select(e => rules.TryGetValue(e.Id, out var r)
                ? new PayRuleDto(e.Id, e.DisplayName, r.PerHour, r.PerShift, r.ShopPercent, r.RevenuePercent, r.DeductShortage)
                : new PayRuleDto(e.Id, e.DisplayName, 0, 0, 0, 0, false))
            .ToList();
    }

    public async Task SaveRuleAsync(PayRuleDto r)
    {
        var actor = await OwnerAsync();
        if (r.PerHour is < 0 or > 100_000_000 || r.PerShift is < 0 or > 100_000_000 || r.ShopPercent is < 0 or > 100 || r.RevenuePercent is < 0 or > 100)
            throw new DomainException(ErrorCodes.ValidationFailed);
        await using var db = await dbf.CreateDbContextAsync();
        if (!await db.Employees.AnyAsync(e => e.Id == r.EmployeeId)) throw new DomainException(ErrorCodes.NotFound);
        var row = await db.Set<EmployeePay>().FirstOrDefaultAsync(x => x.EmployeeId == r.EmployeeId);
        if (row is null) db.Add(row = new EmployeePay { EmployeeId = r.EmployeeId, ClubId = actor.ClubId });
        (row.PerHour, row.PerShift, row.ShopPercent, row.RevenuePercent, row.DeductShortage) = (r.PerHour, r.PerShift, r.ShopPercent, r.RevenuePercent, r.DeductShortage);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "pay.rule_changed", "Employee", r.EmployeeId, newValue: r);
        await db.SaveChangesAsync();
    }

    public async Task AddAdjustmentAsync(Guid employeeId, DateOnly month, long amount, string comment)
    {
        var actor = await OwnerAsync();
        comment = (comment ?? "").Trim();
        if (amount == 0 || Math.Abs(amount) > 1_000_000_000 || comment.Length is 0 or > 200) throw new DomainException(ErrorCodes.ValidationFailed);
        await using var db = await dbf.CreateDbContextAsync();
        db.Add(new PayAdjustment
        {
            Id = Ids.New(time), ClubId = actor.ClubId, EmployeeId = employeeId, Month = First(month), Amount = amount, Comment = comment,
            CreatedAt = time.GetUtcNow(), CreatedBy = actor.EmployeeId,
        });
        audit.Add(db, actor.ClubId, actor.EmployeeId, "pay.adjusted", "Employee", employeeId, newValue: new { month, amount, comment });
        await db.SaveChangesAsync();
    }

    public async Task DeleteAdjustmentAsync(Guid id)
    {
        var actor = await OwnerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var a = await db.Set<PayAdjustment>().FirstOrDefaultAsync(x => x.Id == id) ?? throw new DomainException(ErrorCodes.NotFound);
        db.Remove(a);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "pay.adjustment_removed", "Employee", a.EmployeeId, oldValue: new { a.Month, a.Amount, a.Comment });
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<PayAdjustmentDto>> AdjustmentsAsync(DateOnly month)
    {
        await OwnerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var m = First(month);
        return await db.Set<PayAdjustment>().AsNoTracking().Where(a => a.Month == m).OrderBy(a => a.CreatedAt)
            .Select(a => new PayAdjustmentDto(a.Id, a.EmployeeId, a.Amount, a.Comment, a.CreatedAt)).ToListAsync();
    }

    /// <summary>«Выплачено»: records the payment of what is left for the month.</summary>
    public async Task MarkPaidAsync(Guid employeeId, DateOnly month, long amount)
    {
        var actor = await OwnerAsync();
        if (amount is <= 0 or > 1_000_000_000) throw new DomainException(ErrorCodes.AmountInvalid);
        await using var db = await dbf.CreateDbContextAsync();
        db.Add(new PayPayout { Id = Ids.New(time), ClubId = actor.ClubId, EmployeeId = employeeId, Month = First(month), Amount = amount, PaidAt = time.GetUtcNow(), PaidBy = actor.EmployeeId });
        audit.Add(db, actor.ClubId, actor.EmployeeId, "pay.paid", "Employee", employeeId, newValue: new { month, amount });
        await db.SaveChangesAsync();
    }

    /// <summary>0.46, read-only: what the month cards show next to the pay (roles, payouts with dates, cash shortages).
    /// The shifts are the same as in <see cref="MonthAsync"/>: closed, opened in the month's business days.</summary>
    public async Task<PayMonthInfo> MonthInfoAsync(DateOnly month)
    {
        await OwnerAsync();
        var m = First(month);
        await using var db = await dbf.CreateDbContextAsync();
        var club = await db.Clubs.AsNoTracking().SingleAsync();
        var tz = ClubClock.Zone(club.TimeZone);
        var start = ClubClock.BusinessDayRange(m, club.BusinessDayCutoff, tz).Start;
        var end = ClubClock.BusinessDayRange(m.AddMonths(1), club.BusinessDayCutoff, tz).Start;
        var shortage = (await db.Shifts.AsNoTracking()
                .Where(s => s.OpenedAt >= start && s.OpenedAt < end && s.ClosedAt != null && s.CashDifference < 0)
                .Select(s => new { s.OpenedBy, s.CashDifference }).ToListAsync())
            .GroupBy(s => s.OpenedBy).ToDictionary(g => g.Key, g => g.Sum(s => -s.CashDifference!.Value));
        var roles = await db.Employees.AsNoTracking().Select(e => new { e.Id, e.Role.Name }).ToDictionaryAsync(x => x.Id, x => x.Name);
        var payouts = await db.Set<PayPayout>().AsNoTracking().Where(p => p.Month == m).OrderBy(p => p.PaidAt)
            .Select(p => new PayPayoutDto(p.EmployeeId, p.Amount, p.PaidAt)).ToListAsync();
        return new PayMonthInfo(club.TimeZone, roles, payouts, shortage);
    }

    public static DateOnly First(DateOnly d) => new(d.Year, d.Month, 1);

    /// <summary>The pay of every employee for a month (closed shifts opened in that month's business days).</summary>
    public async Task<IReadOnlyList<PayrollRow>> MonthAsync(DateOnly month)
    {
        await OwnerAsync();
        var m = First(month);
        await using var db = await dbf.CreateDbContextAsync();
        var club = await db.Clubs.AsNoTracking().SingleAsync();
        var tz = ClubClock.Zone(club.TimeZone);
        var start = ClubClock.BusinessDayRange(m, club.BusinessDayCutoff, tz).Start;
        var end = ClubClock.BusinessDayRange(m.AddMonths(1), club.BusinessDayCutoff, tz).Start;
        var shifts = await db.Shifts.AsNoTracking().Where(s => s.OpenedAt >= start && s.OpenedAt < end && s.ClosedAt != null).ToListAsync();
        var rules = await db.Set<EmployeePay>().AsNoTracking().ToDictionaryAsync(r => r.EmployeeId);
        var adjustments = await db.Set<PayAdjustment>().AsNoTracking().Where(a => a.Month == m).ToListAsync();
        var paid = await db.Set<PayPayout>().AsNoTracking().Where(p => p.Month == m).GroupBy(p => p.EmployeeId)
            .Select(g => new { g.Key, Sum = g.Sum(p => p.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
        var employees = await db.Employees.AsNoTracking().Where(e => e.ArchivedAt == null || shifts.Select(s => s.OpenedBy).Contains(e.Id))
            .OrderBy(e => e.DisplayName).Select(e => new { e.Id, e.DisplayName, e.Role.IsOwner }).ToListAsync();

        var rows = new List<PayrollRow>();
        foreach (var e in employees)
        {
            var mine = shifts.Where(s => s.OpenedBy == e.Id).ToList();
            var r = rules.GetValueOrDefault(e.Id) ?? new EmployeePay();
            long shop = 0, play = 0;
            foreach (var s in mine)
            {
                var t = await ShiftService.ComputeTotalsAsync(db.LedgerEntries.Where(x => x.ShiftId == s.Id), db);
                shop += t.Revenue; // the store: «% от продаж» of the shifts (sales come with the till, stage 2)
            }
            var hours = mine.Sum(s => (s.ClosedAt!.Value - s.OpenedAt).TotalHours);
            var forHours = (long)Math.Round(hours * r.PerHour);
            var forShifts = mine.Count * r.PerShift;
            var forShop = shop * r.ShopPercent / 100;
            var forRevenue = play * r.RevenuePercent / 100;
            var shortage = r.DeductShortage ? mine.Where(s => s.CashDifference < 0).Sum(s => -s.CashDifference!.Value) : 0;
            var adj = adjustments.Where(a => a.EmployeeId == e.Id).Sum(a => a.Amount);
            var total = forHours + forShifts + forShop + forRevenue - shortage + adj;
            if (mine.Count == 0 && adj == 0 && !rules.ContainsKey(e.Id)) continue;
            if (e.IsOwner && adj == 0 && !rules.ContainsKey(e.Id)) continue; // 1.13 R-REST-13-19
            rows.Add(new PayrollRow(e.Id, e.DisplayName, mine.Count, Math.Round(hours, 1), forHours, forShifts, shop, forShop, play, forRevenue,
                shortage, adj, total, paid.GetValueOrDefault(e.Id)));
        }
        return rows;
    }
}
