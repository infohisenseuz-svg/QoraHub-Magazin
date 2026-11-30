using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

public sealed record LoginCandidate(Guid Id, string DisplayName, string RoleName);

public sealed record LoginResult(Guid EmployeeId, Guid ClubId, string DisplayName, Guid SecurityStamp, bool MustChangePin);

/// <summary>PIN login on the Admin PC (R-STAFF-1..4).</summary>
public sealed class StaffAuthService(IDbContextFactory<QoraHubDbContext> dbf, TimeProvider time, AuditService audit, TenantContext tenant)
{
    /// <summary>Employees shown on the login screen of this club (not archived, not blocked).</summary>
    public async Task<IReadOnlyList<LoginCandidate>> GetCandidatesAsync(Guid clubId)
    {
        tenant.Set(clubId);
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Employees.AsNoTracking()
            .Where(e => e.ArchivedAt == null && !e.IsBlocked)
            .OrderByDescending(e => e.Role.IsOwner).ThenBy(e => e.DisplayName)
            .Select(e => new LoginCandidate(e.Id, e.DisplayName, e.Role.Name))
            .ToListAsync();
    }

    /// <summary>
    /// R-STAFF-1 (0.52): the login window has only «имя или телефон» and the PIN — no list of the staff.
    /// A phone (+998…) is looked up first, then the name (case and spaces ignored) among active employees.
    /// Unknown login and a wrong PIN give the same answer.
    /// </summary>
    /// <param name="fromAfar">R-LOGIN-AFAR (1.18.1): the login form was sent from another device (the phone port, the Cloud) — wrong passwords
    /// from there lock only the sign-ins from afar, never the administrator at the admin PC.</param>
    public async Task<LoginResult> LoginAsync(Guid clubId, string? login, string? pin, bool fromAfar = false)
    {
        tenant.Set(clubId);
        var text = (login ?? "").Trim();
        if (text.Length is 0 or > 100) throw new DomainException(ErrorCodes.InvalidLogin);
        List<Guid> ids;
        await using (var db = await dbf.CreateDbContextAsync())
        {
            var active = db.Employees.AsNoTracking().Where(e => e.ArchivedAt == null);
            ids = Clients.PhoneNumber.TryNormalize(text, out var phone)
                ? await active.Where(e => e.Phone == phone).Select(e => e.Id).ToListAsync()
                : [];
            if (ids.Count == 0)
            {
                var name = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
                ids = (await active.Select(e => new { e.Id, e.DisplayName }).ToListAsync())
                    .Where(e => string.Join(' ', e.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant() == name)
                    .Select(e => e.Id).ToList();
            }
        }
        if (ids.Count > 1) throw new DomainException(ErrorCodes.LoginAmbiguous);
        if (ids.Count == 0)
        {
            PinPolicy.Hash(pin ?? "000000"); // the same time as a real check: the answer does not tell whether the name exists
            throw new DomainException(ErrorCodes.InvalidLogin);
        }
        try { return await LoginAsync(ids[0], pin, fromAfar); }
        catch (DomainException e) when (e.Code == ErrorCodes.InvalidPin) { throw new DomainException(ErrorCodes.InvalidLogin); }
    }

    /// <summary>R-LOGIN-AFAR (1.18.1): wrong passwords from afar per employee (in memory): 5 → no sign-in from afar for 15 minutes.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, (int Failures, DateTimeOffset? Until)> AfarAttempts = new();
    private static readonly TimeSpan AfarLockFor = TimeSpan.FromMinutes(15);

    public async Task<LoginResult> LoginAsync(Guid employeeId, string? pin, bool fromAfar = false)
    {
        if (fromAfar) return await AfarLoginAsync(employeeId, pin);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await TryLoginAsync(employeeId, pin);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                // Parallel login attempts for the same employee: re-read and re-evaluate.
            }
        }
    }

    private async Task<LoginResult> TryLoginAsync(Guid employeeId, string? pin)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == employeeId && e.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.InvalidPin);

        if (emp.IsBlocked) throw new DomainException(ErrorCodes.EmployeeBlocked);

        var now = time.GetUtcNow();
        await CheckPinAsync(db, emp, pin, now, audit, "staff.login_failed");

        emp.FailedPinCount = 0;
        emp.LockedUntil = null;
        return await FinishAsync(db, emp, "staff.login", null);
    }

    private async Task<LoginResult> AfarLoginAsync(Guid employeeId, string? pin)
    {
        var now = time.GetUtcNow();
        if (AfarAttempts.TryGetValue(employeeId, out var a) && a.Until is { } until && until > now)
            throw new DomainException(ErrorCodes.EmployeeLocked) { Args = [MinutesLeft(until - now)] };
        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == employeeId && e.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.InvalidPin);
        if (emp.IsBlocked) throw new DomainException(ErrorCodes.EmployeeBlocked);
        if (emp.LockedUntil is { } local && local > now) throw new DomainException(ErrorCodes.EmployeeLocked) { Args = [MinutesLeft(local - now)] };
        if (!PinPolicy.Verify(emp.PinHash, pin))
        {
            var failures = (a.Until is { } past && past <= now ? 0 : a.Failures) + 1;
            var locked = failures >= Employee.MaxFailedPins;
            AfarAttempts[employeeId] = locked ? (0, now + AfarLockFor) : (failures, null);
            audit.Add(db, emp.ClubId, emp.Id, "staff.login_failed", "Employee", emp.Id, newValue: new { afar = true });
            if (locked) audit.Add(db, emp.ClubId, emp.Id, "staff.locked", "Employee", emp.Id, newValue: new { afar = true, until = now + AfarLockFor });
            await db.SaveChangesAsync();
            throw locked ? new DomainException(ErrorCodes.EmployeeLocked) { Args = [MinutesLeft(AfarLockFor)] } : new DomainException(ErrorCodes.InvalidPin);
        }
        AfarAttempts.TryRemove(employeeId, out _);
        return await FinishAsync(db, emp, "staff.login", new { afar = true });
    }

    /// <summary>
    /// R-REMOTE-5 (0.51): the panel through QoraHub Cloud — the Cloud has checked the account's password and its binding to this employee.
    /// No PIN; the same shift rule as the PIN login (R-SHIFT-8). Null = no such active employee.
    /// </summary>
    public async Task<LoginResult?> RemoteLoginAsync(Guid employeeId, string account, string? ip)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == employeeId && e.ArchivedAt == null && !e.IsBlocked);
        return emp is null ? null : await FinishAsync(db, emp, "staff.remote_login", new { account, ip });
    }

    private async Task<LoginResult> FinishAsync(QoraHubDbContext db, Employee emp, string action, object? details)
    {
        // R-SHIFT-8 (0.29): another employee's shift is open → only the owner may come in.
        tenant.Set(emp.ClubId);
        var isOwner = await db.Roles.IgnoreQueryFilters().Where(r => r.Id == emp.RoleId).Select(r => r.IsOwner).FirstAsync();
        if (!isOwner && await db.Shifts.Where(s => s.ClosedAt == null && s.OpenedBy != emp.Id
                                                   && !db.Employees.Any(o => o.Id == s.OpenedBy && o.Role.IsOwner))
                .Select(s => new { s.OpenedAt, Name = db.Employees.Where(e => e.Id == s.OpenedBy).Select(e => e.DisplayName).FirstOrDefault() })
                .FirstOrDefaultAsync() is { } held)
        {
            audit.Add(db, emp.ClubId, emp.Id, "staff.login_refused_shift", "Employee", emp.Id, newValue: new { held.Name, held.OpenedAt });
            await db.SaveChangesAsync();
            var zone = Clubs.ClubClock.Zone(await db.Clubs.Select(c => c.TimeZone).FirstAsync());
            throw new DomainException(ErrorCodes.ShiftHeldByOther)
            {
                Args = [held.Name ?? "?", TimeZoneInfo.ConvertTime(held.OpenedAt, zone).ToString("dd.MM HH:mm")],
            };
        }
        audit.Add(db, emp.ClubId, emp.Id, action, "Employee", emp.Id, newValue: details);
        await db.SaveChangesAsync();
        return new LoginResult(emp.Id, emp.ClubId, emp.DisplayName, emp.SecurityStamp, emp.MustChangePin);
    }

    /// <summary>
    /// Checks the employee's PIN with the login lockout (R-STAFF: 5 wrong PINs → pause).
    /// A wrong PIN is counted, audited as <paramref name="failEvent"/> and saved before the error is thrown.
    /// Used by the login and by «Открыть смену» (R-SHIFT-9).
    /// </summary>
    internal static async Task CheckPinAsync(QoraHubDbContext db, Employee emp, string? pin, DateTimeOffset now,
        AuditService audit, string failEvent)
    {
        if (emp.LockedUntil is { } until && until > now)
            throw new DomainException(ErrorCodes.EmployeeLocked) { Args = [MinutesLeft(until - now)] };
        if (PinPolicy.Verify(emp.PinHash, pin)) return;

        emp.FailedPinCount++;
        audit.Add(db, emp.ClubId, emp.Id, failEvent, "Employee", emp.Id);
        var locked = emp.FailedPinCount >= Employee.MaxFailedPins;
        if (locked)
        {
            emp.FailedPinCount = 0;
            emp.LockedUntil = now + Employee.LockDuration;
            audit.Add(db, emp.ClubId, emp.Id, "staff.locked", "Employee", emp.Id, newValue: new { emp.LockedUntil });
        }
        await db.SaveChangesAsync();
        throw locked
            ? new DomainException(ErrorCodes.EmployeeLocked) { Args = [MinutesLeft(Employee.LockDuration)] }
            : new DomainException(ErrorCodes.InvalidPin);
    }

    /// <summary>
    /// Change own PIN. Used for the forced change after a temporary PIN (R-STAFF-2).
    /// The new PIN may equal the temporary one. Returns the new security stamp.
    /// </summary>
    public async Task<Guid> ChangeOwnPinAsync(ActorIdentity identity, string? currentPin, string? newPin, string? confirmation)
    {
        PinPolicy.EnsureFormat(newPin);
        PinPolicy.EnsureConfirmation(newPin!, confirmation);

        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == identity.EmployeeId);
        if (emp is null || !emp.IsActive || emp.SecurityStamp != identity.SecurityStamp)
            throw new DomainException(ErrorCodes.Unauthenticated);
        if (!PinPolicy.Verify(emp.PinHash, currentPin))
            throw new DomainException(ErrorCodes.InvalidPin);

        emp.PinHash = PinPolicy.Hash(newPin!);
        emp.MustChangePin = false;
        emp.SecurityStamp = Guid.NewGuid();
        audit.Add(db, emp.ClubId, emp.Id, "staff.pin_changed", "Employee", emp.Id);
        await db.SaveChangesAsync();
        return emp.SecurityStamp;
    }

    private static int MinutesLeft(TimeSpan span) => Math.Max(1, (int)Math.Ceiling(span.TotalMinutes));
}
