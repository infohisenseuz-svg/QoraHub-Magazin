using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Clubs;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

public sealed record EmployeeDto(
    Guid Id, string DisplayName, Guid RoleId, string RoleName, bool IsOwner,
    bool IsBlocked, bool IsLocked, bool MustChangePin, bool IsArchived, DateTimeOffset CreatedAt, string? Phone = null,
    bool CloudPassword = false, DateTimeOffset? LockedUntil = null, int FailedPins = 0);

/// <summary>0.46 «Сотрудники»: one employee's shifts this month (Discrepancies is null without the money permission).</summary>
public sealed record StaffShiftStat(Guid EmployeeId, int MonthShifts, double MonthHours, int? MonthDiscrepancies,
    DateTimeOffset? OnShiftSince, DateTimeOffset? LastShiftAt);

/// <summary>0.46: one shift on the 14-day line and in «Нужно проверить».</summary>
public sealed record StaffShiftLine(Guid Id, Guid OpenedBy, string OpenedByName, DateTimeOffset OpenedAt, DateTimeOffset? ClosedAt,
    string? ClosedByName, long? CountedCash, long? CashDifference);

/// <summary>0.46: «Касса за 30 дней» — closed shifts, counted cash, how many matched, the shortage and the surplus.</summary>
public sealed record StaffCashSummary(int Shifts, long Counted, int Matched, long Shortage, long Surplus);

/// <summary>0.46: what the «Сотрудники» page shows next to the list. Timeline, Problems and Cash are null without
/// the money permission (the shifts table was hidden from such staff before 0.46 too).</summary>
public sealed record StaffOverview(DateTimeOffset Now, string TimeZone, IReadOnlyList<StaffShiftStat> Stats,
    IReadOnlyList<StaffShiftLine>? Timeline, IReadOnlyList<StaffShiftLine>? Problems, StaffCashSummary? Cash)
{
    public const int TimelineDays = 14;
    /// <summary>1.13 R-REST-13-11: a shift open longer than this was most likely forgotten (24-hour shifts are normal in clubs).</summary>
    public const int TooLongHours = 26;
    public const int ProblemsShown = 5;
    public static bool IsTooLong(DateTimeOffset since, DateTimeOffset now) => now - since > TimeSpan.FromHours(TooLongHours);
    /// <summary>1.13 R-REST-13-13: «Нужно проверить» — shortages first, then surpluses, each newest first.</summary>
    public static IReadOnlyList<StaffShiftLine> Order(IEnumerable<StaffShiftLine> problems) =>
        problems.OrderBy(s => s.CashDifference < 0 ? 0 : 1).ThenByDescending(s => s.OpenedAt).ToList();
    public const int CashDays = 30;
}

/// <summary>
/// Employee management (R-STAFF-2..5).
/// Rules: only an Owner may create/modify Owners or assign the Owner role;
/// the club always keeps at least one active Owner; nobody blocks/archives himself.
/// </summary>
public sealed class EmployeeService(
    IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit,
    IdempotencyService idempotency, TimeProvider time)
{
    public async Task<IReadOnlyList<EmployeeDto>> ListAsync(bool includeArchived = false)
    {
        await actors.RequireAsync(Permissions.StaffView);
        await using var db = await dbf.CreateDbContextAsync();
        var now = time.GetUtcNow();
        return await db.Employees.AsNoTracking()
            .Where(e => includeArchived || e.ArchivedAt == null)
            .OrderByDescending(e => e.Role.IsOwner).ThenBy(e => e.DisplayName)
            .Select(e => new EmployeeDto(e.Id, e.DisplayName, e.RoleId, e.Role.Name, e.Role.IsOwner,
                e.IsBlocked, e.LockedUntil != null && e.LockedUntil > now, e.MustChangePin, e.ArchivedAt != null, e.CreatedAt, e.Phone,
                e.CloudPasswordHash != null,
                // 1.15.2 R-STAFF-LOCK-VIEW: until when the login is locked, and the wrong passwords in a row so far
                e.LockedUntil != null && e.LockedUntil > now ? e.LockedUntil : null, e.FailedPinCount))
            .ToListAsync();
    }

    /// <summary>Creates an employee with a temporary PIN; first login forces a PIN change.</summary>
    public async Task<Guid> CreateAsync(Guid operationId, string displayName, Guid roleId, string temporaryPin, string? phone = null)
    {
        var actor = await actors.RequireAsync(Permissions.StaffManage);
        displayName = (displayName ?? "").Trim();
        if (displayName.Length is 0 or > 100) throw new DomainException(ErrorCodes.ValidationFailed);
        PinPolicy.EnsureFormat(temporaryPin);
        var normalizedPhone = string.IsNullOrWhiteSpace(phone) ? null : Clients.PhoneNumber.Normalize(phone);

        var id = await idempotency.ExecuteAsync(operationId, "staff.create", actor.ClubId, async db =>
        {
            var role = await LoadActiveRoleAsync(db, roleId);
            if (role.IsOwner && !actor.IsOwner) throw new DomainException(ErrorCodes.OwnerOnly);
            if (normalizedPhone is not null && await db.Employees.IgnoreQueryFilters().AnyAsync(x => x.ClubId == actor.ClubId && x.Phone == normalizedPhone))
                throw new DomainException(ErrorCodes.PhoneTaken);

            var emp = new Employee
            {
                Id = Ids.New(time),
                ClubId = actor.ClubId,
                DisplayName = displayName,
                Phone = normalizedPhone,
                RoleId = role.Id,
                PinHash = PinPolicy.Hash(temporaryPin),
                MustChangePin = true,
                SecurityStamp = Guid.NewGuid(),
                CreatedAt = time.GetUtcNow(),
            };
            db.Employees.Add(emp);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "staff.created", "Employee", emp.Id,
                newValue: new { emp.DisplayName, Role = role.Name });
            return emp.Id;
        });
        return id;
    }

    public Task RenameAsync(Guid employeeId, string displayName) =>
        MutateAsync(employeeId, "staff.renamed", async (db, actor, emp) =>
        {
            displayName = (displayName ?? "").Trim();
            if (displayName.Length is 0 or > 100) throw new DomainException(ErrorCodes.ValidationFailed);
            var old = emp.DisplayName;
            emp.DisplayName = displayName;
            await Task.CompletedTask;
            return (new { DisplayName = old }, new { DisplayName = displayName });
        });

    /// <summary>R-STAFF-1 (0.52): the phone the employee signs in with (empty = none, then by name only).</summary>
    public Task SetPhoneAsync(Guid employeeId, string? phone) =>
        MutateAsync(employeeId, "staff.phone_changed", async (db, actor, emp) =>
        {
            var normalized = string.IsNullOrWhiteSpace(phone) ? null : Clients.PhoneNumber.Normalize(phone);
            if (normalized is not null && await db.Employees.IgnoreQueryFilters()
                    .AnyAsync(x => x.ClubId == emp.ClubId && x.Phone == normalized && x.Id != emp.Id))
                throw new DomainException(ErrorCodes.PhoneTaken);
            var old = emp.Phone;
            emp.Phone = normalized;
            return (new { Phone = old }, new { Phone = normalized });
        });

    public Task ChangeRoleAsync(Guid employeeId, Guid roleId) =>
        MutateAsync(employeeId, "staff.role_changed", async (db, actor, emp) =>
        {
            var role = await LoadActiveRoleAsync(db, roleId);
            if (role.IsOwner && !actor.IsOwner) throw new DomainException(ErrorCodes.OwnerOnly);
            if (emp.Role.IsOwner && !role.IsOwner) await EnsureAnotherActiveOwnerAsync(db, emp.Id);
            var old = emp.Role.Name;
            emp.RoleId = role.Id;
            emp.SecurityStamp = Guid.NewGuid();
            return (new { Role = old }, new { Role = role.Name });
        });

    public Task SetBlockedAsync(Guid employeeId, bool blocked) =>
        MutateAsync(employeeId, blocked ? "staff.blocked" : "staff.unblocked", async (db, actor, emp) =>
        {
            if (blocked && emp.Id == actor.EmployeeId) throw new DomainException(ErrorCodes.Forbidden, "Cannot block yourself");
            if (blocked && emp.Role.IsOwner) await EnsureAnotherActiveOwnerAsync(db, emp.Id);
            emp.IsBlocked = blocked;
            emp.SecurityStamp = Guid.NewGuid();
            return (new { IsBlocked = !blocked }, new { IsBlocked = blocked });
        });

    /// <summary>Removes the 5-wrong-PIN lock (R-STAFF-3).</summary>
    public Task UnlockAsync(Guid employeeId) =>
        MutateAsync(employeeId, "staff.unlocked", async (db, actor, emp) =>
        {
            emp.FailedPinCount = 0;
            emp.LockedUntil = null;
            await Task.CompletedTask;
            return (null, null);
        });

    /// <summary>Sets a new temporary PIN; the employee must change it at next login.</summary>
    public Task ResetPinAsync(Guid employeeId, string temporaryPin) =>
        MutateAsync(employeeId, "staff.pin_reset", async (db, actor, emp) =>
        {
            PinPolicy.EnsureFormat(temporaryPin);
            emp.PinHash = PinPolicy.Hash(temporaryPin);
            emp.MustChangePin = true;
            emp.FailedPinCount = 0;
            emp.LockedUntil = null;
            emp.SecurityStamp = Guid.NewGuid();
            await Task.CompletedTask;
            return (null, null);
        });

    public Task ArchiveAsync(Guid employeeId) =>
        MutateAsync(employeeId, "staff.archived", async (db, actor, emp) =>
        {
            if (emp.Id == actor.EmployeeId) throw new DomainException(ErrorCodes.Forbidden, "Cannot archive yourself");
            if (emp.Role.IsOwner) await EnsureAnotherActiveOwnerAsync(db, emp.Id);
            emp.ArchivedAt = time.GetUtcNow();
            emp.ArchivedBy = actor.EmployeeId;
            emp.SecurityStamp = Guid.NewGuid();
            return (null, new { emp.ArchivedAt });
        });

    private async Task MutateAsync(Guid employeeId, string action,
        Func<QoraHubDbContext, Actor, Employee, Task<(object? Old, object? New)>> change)
    {
        var actor = await actors.RequireAsync(Permissions.StaffManage);
        await using var db = await dbf.CreateDbContextAsync();
        // Serializable: "last active Owner" check must hold against concurrent changes.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var emp = await db.Employees.Include(e => e.Role)
            .FirstOrDefaultAsync(e => e.Id == employeeId && e.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.NotFound);
        if (emp.Role.IsOwner && !actor.IsOwner) throw new DomainException(ErrorCodes.OwnerOnly);

        var (oldValue, newValue) = await change(db, actor, emp);
        audit.Add(db, actor.ClubId, actor.EmployeeId, action, "Employee", emp.Id, oldValue, newValue);
        try
        {
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (Exception ex) when (DbErrors.IsConcurrency(ex))
        {
            throw new DomainException(ErrorCodes.ConcurrencyConflict);
        }
    }

    /// <summary>
    /// 0.46 R-ADMIN-LIVE, read-only: shifts per employee this month (business days of the club, the running shift counted up to
    /// now), who is on shift now, the last shift; with the money permission also the 14-day shift line, the cash of 30 days and
    /// the shifts whose cash did not match. A shift belongs to the employee who opened it (as in the pay, R-PAY).
    /// </summary>
    public async Task<StaffOverview> OverviewAsync()
    {
        var actor = await actors.RequireAsync(Permissions.StaffView);
        var money = actor.Has(Permissions.FinanceView);
        await using var db = await dbf.CreateDbContextAsync();
        var now = time.GetUtcNow();
        var club = await db.Clubs.AsNoTracking().SingleAsync();
        var tz = ClubClock.Zone(club.TimeZone);
        var today = ClubClock.BusinessDayOf(now, club.BusinessDayCutoff, tz);
        var monthStart = ClubClock.BusinessDayRange(new DateOnly(today.Year, today.Month, 1), club.BusinessDayCutoff, tz).Start;

        var month = await db.Shifts.AsNoTracking().Where(s => s.OpenedAt >= monthStart)
            .Select(s => new { s.OpenedBy, s.OpenedAt, s.ClosedAt, s.CashDifference }).ToListAsync();
        var open = await db.Shifts.AsNoTracking().Where(s => s.ClosedAt == null).Select(s => new { s.OpenedBy, s.OpenedAt }).ToListAsync();
        var last = await db.Shifts.AsNoTracking().GroupBy(s => s.OpenedBy).Select(g => new { g.Key, At = g.Max(s => s.OpenedAt) })
            .ToDictionaryAsync(x => x.Key, x => x.At);
        var ids = await db.Employees.AsNoTracking().Where(e => e.ArchivedAt == null).Select(e => e.Id).ToListAsync();
        var stats = ids.Select(id =>
        {
            var mine = month.Where(s => s.OpenedBy == id).ToList();
            var hours = mine.Sum(s => ((s.ClosedAt ?? now) - s.OpenedAt).TotalHours);
            return new StaffShiftStat(id, mine.Count, Math.Round(Math.Max(0, hours), 1),
                money ? mine.Count(s => s.ClosedAt != null && s.CashDifference is { } d && d != 0) : null,
                open.Where(s => s.OpenedBy == id).Select(s => (DateTimeOffset?)s.OpenedAt).FirstOrDefault(),
                last.TryGetValue(id, out var at) ? at : null);
        }).ToList();
        if (!money) return new StaffOverview(now, club.TimeZone, stats, null, null, null);

        var lineFrom = now.AddDays(-StaffOverview.TimelineDays);
        var cashFrom = now.AddDays(-StaffOverview.CashDays);
        var lines = await (from s in db.Shifts.AsNoTracking()
                           where s.ClosedAt == null || s.ClosedAt >= cashFrom
                           join o in db.Employees on s.OpenedBy equals o.Id
                           join c in db.Employees on s.ClosedBy equals (Guid?)c.Id into cs
                           from c in cs.DefaultIfEmpty()
                           orderby s.OpenedAt descending
                           select new StaffShiftLine(s.Id, s.OpenedBy, o.DisplayName, s.OpenedAt, s.ClosedAt,
                               c == null ? null : c.DisplayName, s.CountedCash, s.CashDifference)).ToListAsync();
        var closed = lines.Where(s => s.ClosedAt != null).ToList();
        var cash = new StaffCashSummary(closed.Count, closed.Sum(s => s.CountedCash ?? 0), closed.Count(s => (s.CashDifference ?? 0) == 0),
            closed.Where(s => s.CashDifference < 0).Sum(s => -s.CashDifference!.Value), closed.Where(s => s.CashDifference > 0).Sum(s => s.CashDifference!.Value));
        return new StaffOverview(now, club.TimeZone, stats,
            lines.Where(s => s.ClosedAt == null || s.ClosedAt >= lineFrom).ToList(),
            StaffOverview.Order(closed.Where(s => s.CashDifference is { } d && d != 0)), cash);
    }

    private static async Task<Role> LoadActiveRoleAsync(QoraHubDbContext db, Guid roleId) =>
        await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.ArchivedAt == null)
        ?? throw new DomainException(ErrorCodes.NotFound, "Role not found");

    /// <summary>At least one active Owner must remain besides <paramref name="exceptEmployeeId"/>.</summary>
    private static async Task EnsureAnotherActiveOwnerAsync(QoraHubDbContext db, Guid exceptEmployeeId)
    {
        var others = await db.Employees.CountAsync(e =>
            e.Id != exceptEmployeeId && e.Role.IsOwner && e.ArchivedAt == null && !e.IsBlocked);
        if (others == 0) throw new DomainException(ErrorCodes.LastOwner);
    }
}
