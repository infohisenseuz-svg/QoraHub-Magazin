using System.Data;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Clubs;

/// <summary>
/// First-run wizard: creates the club, the three role templates and the first Owner.
/// One club per local server (multi-club lives in Cloud, Phase 10).
/// </summary>
public sealed class SetupService(IDbContextFactory<QoraHubDbContext> dbf, TimeProvider time, AuditService audit, SetupState state)
{

    public async Task<bool> IsSetupRequiredAsync()
    {
        if (state.Done) return false;
        await using var db = await dbf.CreateDbContextAsync();
        state.Done = await db.Clubs.IgnoreQueryFilters().AnyAsync();
        return !state.Done;
    }

    /// <summary>The single club served by this server, or null before setup.</summary>
    public async Task<ClubInfo?> GetLocalClubAsync()
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Clubs.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(c => c.CreatedAt)
            .Select(c => new ClubInfo(c.Id, c.Name, c.TimeZone))
            .FirstOrDefaultAsync();
    }

    public async Task<Guid> CreateClubAsync(string clubName, string ownerName, string pin, string pinConfirmation, string? ownerPhone = null)
    {
        var phone = string.IsNullOrWhiteSpace(ownerPhone) ? null : Clients.PhoneNumber.Normalize(ownerPhone);
        clubName = (clubName ?? "").Trim();
        ownerName = (ownerName ?? "").Trim();
        if (clubName.Length is 0 or > 100 || ownerName.Length is 0 or > 100)
            throw new DomainException(ErrorCodes.ValidationFailed);
        PinPolicy.EnsureFormat(pin);
        PinPolicy.EnsureConfirmation(pin, pinConfirmation);

        await using var db = await dbf.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        if (await db.Clubs.IgnoreQueryFilters().AnyAsync())
            throw new DomainException(ErrorCodes.ClubAlreadyExists);

        var now = time.GetUtcNow();
        var club = new Club { Id = Ids.New(time), Name = clubName, CreatedAt = now };
        db.Clubs.Add(club);

        var ownerRole = NewRole(club.Id, "Владелец", isOwner: true, isSystem: true, []);
        db.Roles.AddRange(
            ownerRole,
            NewRole(club.Id, "Менеджер", false, false, Permissions.ManagerTemplate),
            NewRole(club.Id, "Продавец", false, false, Permissions.SellerTemplate));

        var owner = new Employee
        {
            Id = Ids.New(time),
            ClubId = club.Id,
            DisplayName = ownerName,
            Phone = phone,
            RoleId = ownerRole.Id,
            PinHash = PinPolicy.Hash(pin),
            MustChangePin = false, // Owner chose the PIN himself.
            SecurityStamp = Guid.NewGuid(),
            CreatedAt = now,
        };
        db.Employees.Add(owner);
        db.ExpenseCategories.AddRange(ClubSettingsService.DefaultExpenseCategories.Select(n =>
            new Finance.ExpenseCategory { Id = Ids.New(time), ClubId = club.Id, Name = n }));

        audit.Add(db, club.Id, null, "club.created", "Club", club.Id, newValue: new { club.Name });
        audit.Add(db, club.Id, null, "staff.created", "Employee", owner.Id, newValue: new { owner.DisplayName, Role = ownerRole.Name });

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        state.Done = true;
        return owner.Id;
    }

    private Role NewRole(Guid clubId, string name, bool isOwner, bool isSystem, IEnumerable<string> permissions)
    {
        var id = Ids.New(time);
        return new Role
        {
            Id = id,
            ClubId = clubId,
            Name = name,
            IsOwner = isOwner,
            IsSystem = isSystem,
            Permissions = permissions.Select(p => new RolePermission { RoleId = id, Permission = p }).ToList(),
        };
    }
}

public sealed record ClubInfo(Guid Id, string Name, string TimeZone);

/// <summary>Process-wide cache: once a club exists, setup is never required again.</summary>
public sealed class SetupState
{
    private volatile bool _done;
    public bool Done { get => _done; set => _done = value; }
}
