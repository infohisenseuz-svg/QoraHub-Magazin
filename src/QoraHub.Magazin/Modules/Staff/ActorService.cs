using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

/// <summary>Identity claims of the signed-in employee (from cookie / auth state).</summary>
public sealed record ActorIdentity(Guid EmployeeId, Guid SecurityStamp);

/// <summary>Where the current identity comes from: auth state in the app, a fixed value in tests.</summary>
public interface IActorIdentityAccessor
{
    Task<ActorIdentity?> GetAsync();
}

public sealed record Actor(Guid EmployeeId, Guid ClubId, string DisplayName, bool IsOwner, IReadOnlySet<string> Permissions)
{
    public bool Has(string permission) => IsOwner || Permissions.Contains(permission);
}

/// <summary>
/// Server-side authorization for every service call (never UI-only).
/// Loads the employee from the DB on each call, so block/archive/role changes apply immediately.
/// Sets the tenant for the scope.
/// </summary>
public sealed class ActorService(IActorIdentityAccessor accessor, IDbContextFactory<QoraHubDbContext> dbf, TenantContext tenant)
{
    /// <summary>Current actor or null. Includes actors who still must change their PIN.</summary>
    public async Task<(Actor? Actor, bool MustChangePin)> TryGetAsync()
    {
        var identity = await accessor.GetAsync();
        if (identity is null) return (null, false);

        await using var db = await dbf.CreateDbContextAsync();
        var emp = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Include(e => e.Role).ThenInclude(r => r.Permissions)
            .FirstOrDefaultAsync(e => e.Id == identity.EmployeeId);

        if (emp is null || !emp.IsActive || emp.SecurityStamp != identity.SecurityStamp)
            return (null, false);

        tenant.Set(emp.ClubId);
        // R-SHIFT-8 (0.29, owner 2026-10-05): while a shift is open, only the employee who opened it (and the owner) may use
        // the admin panel — everyone else is signed out until that shift is closed. A shift the owner opened locks nobody out.
        if (!emp.Role.IsOwner && await db.Shifts.AnyAsync(s => s.ClosedAt == null && s.OpenedBy != emp.Id
                                                            && !db.Employees.Any(o => o.Id == s.OpenedBy && o.Role.IsOwner)))
            return (null, false);
        var perms = emp.Role.IsOwner
            ? Contracts.Permissions.All.ToHashSet()
            : emp.Role.Permissions.Select(p => p.Permission).ToHashSet();
        return (new Actor(emp.Id, emp.ClubId, emp.DisplayName, emp.Role.IsOwner, perms), emp.MustChangePin);
    }

    /// <summary>Requires an authenticated actor with all the given permissions.</summary>
    public async Task<Actor> RequireAsync(params string[] permissions)
    {
        var (actor, mustChangePin) = await TryGetAsync();
        if (actor is null) throw new DomainException(ErrorCodes.Unauthenticated);
        if (mustChangePin) throw new DomainException(ErrorCodes.PinChangeRequired);
        foreach (var p in permissions)
            if (!actor.Has(p)) throw new DomainException(ErrorCodes.Forbidden, $"Missing permission {p}");
        return actor;
    }

    public async Task<Actor> RequireOwnerAsync()
    {
        var actor = await RequireAsync();
        if (!actor.IsOwner) throw new DomainException(ErrorCodes.OwnerOnly);
        return actor;
    }
}
