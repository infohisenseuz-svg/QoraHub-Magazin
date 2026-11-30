using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

public sealed record RoleDto(Guid Id, string Name, bool IsOwner, bool IsSystem, IReadOnlyList<string> Permissions, int EmployeeCount);

/// <summary>
/// Roles = named permission sets. Viewing needs staff.view; any change is Owner-only
/// (prevents a non-owner from granting permissions he does not have).
/// The Owner role is a system role and cannot be edited.
/// </summary>
public sealed class RoleService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, TimeProvider time)
{
    public async Task<IReadOnlyList<RoleDto>> ListAsync()
    {
        await actors.RequireAsync(Permissions.StaffView);
        await using var db = await dbf.CreateDbContextAsync();
        var roles = await db.Roles.AsNoTracking().Include(r => r.Permissions)
            .Where(r => r.ArchivedAt == null)
            .OrderByDescending(r => r.IsOwner).ThenBy(r => r.Name)
            .ToListAsync();
        var counts = await db.Employees.Where(e => e.ArchivedAt == null)
            .GroupBy(e => e.RoleId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        return roles.Select(r => new RoleDto(r.Id, r.Name, r.IsOwner, r.IsSystem,
            r.IsOwner ? Permissions.All : r.Permissions.Select(p => p.Permission).OrderBy(p => p).ToList(),
            counts.GetValueOrDefault(r.Id))).ToList();
    }

    public async Task<Guid> CreateAsync(string name, IEnumerable<string> permissions)
    {
        var actor = await actors.RequireOwnerAsync();
        name = ValidateName(name);
        var perms = ValidatePermissions(permissions);

        await using var db = await dbf.CreateDbContextAsync();
        var role = new Role { Id = Ids.New(time), ClubId = actor.ClubId, Name = name };
        role.Permissions = perms.Select(p => new RolePermission { RoleId = role.Id, Permission = p }).ToList();
        db.Roles.Add(role);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "role.created", "Role", role.Id, newValue: new { name, Permissions = perms });
        await SaveAsync(db);
        return role.Id;
    }

    public async Task UpdateAsync(Guid roleId, string name, IEnumerable<string> permissions)
    {
        var actor = await actors.RequireOwnerAsync();
        name = ValidateName(name);
        var perms = ValidatePermissions(permissions);

        await using var db = await dbf.CreateDbContextAsync();
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == roleId && r.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.NotFound);
        if (role.IsSystem) throw new DomainException(ErrorCodes.SystemRoleReadOnly);

        var old = new { role.Name, Permissions = role.Permissions.Select(p => p.Permission).OrderBy(p => p).ToList() };
        role.Name = name;
        role.Permissions.RemoveAll(p => !perms.Contains(p.Permission));
        foreach (var p in perms.Where(p => role.Permissions.All(x => x.Permission != p)))
            role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = p });

        audit.Add(db, actor.ClubId, actor.EmployeeId, "role.updated", "Role", role.Id, old, new { name, Permissions = perms });
        await SaveAsync(db);
    }

    public async Task ArchiveAsync(Guid roleId)
    {
        var actor = await actors.RequireOwnerAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.NotFound);
        if (role.IsSystem) throw new DomainException(ErrorCodes.SystemRoleReadOnly);
        if (await db.Employees.AnyAsync(e => e.RoleId == roleId && e.ArchivedAt == null))
            throw new DomainException(ErrorCodes.RoleInUse);

        role.ArchivedAt = time.GetUtcNow();
        audit.Add(db, actor.ClubId, actor.EmployeeId, "role.archived", "Role", role.Id);
        await SaveAsync(db);
    }

    private static string ValidateName(string? name)
    {
        name = (name ?? "").Trim();
        if (name.Length is 0 or > 50) throw new DomainException(ErrorCodes.ValidationFailed);
        return name;
    }

    private static List<string> ValidatePermissions(IEnumerable<string> permissions)
    {
        var list = permissions.Distinct().OrderBy(p => p).ToList();
        if (list.FirstOrDefault(p => !Permissions.IsKnown(p)) is { } unknown)
            throw new DomainException(ErrorCodes.UnknownPermission, unknown);
        return list;
    }

    private static async Task SaveAsync(QoraHubDbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsUniqueViolation(ex))
        {
            throw new DomainException(ErrorCodes.RoleNameTaken);
        }
        catch (Exception ex) when (DbErrors.IsConcurrency(ex))
        {
            throw new DomainException(ErrorCodes.ConcurrencyConflict);
        }
    }
}
