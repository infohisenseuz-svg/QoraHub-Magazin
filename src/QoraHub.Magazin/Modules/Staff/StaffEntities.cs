using QoraHub.Magazin.Infrastructure;

namespace QoraHub.Magazin.Modules.Staff;

public sealed class Role : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Owner role: all club permissions, cannot be edited.</summary>
    public bool IsOwner { get; set; }
    /// <summary>System role: permissions are fixed (only the Owner role).</summary>
    public bool IsSystem { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public List<RolePermission> Permissions { get; set; } = [];
    public uint Version { get; set; }
}

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public string Permission { get; set; } = "";
}

public sealed class Employee : IClubOwned
{
    public const int MaxFailedPins = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);

    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public string DisplayName { get; set; } = "";
    /// <summary>R-STAFF-1 (0.52): optional phone (+998…) — the employee signs in with it or with the name; unique in the club.</summary>
    public string? Phone { get; set; }
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public string PinHash { get; set; } = "";
    /// <summary>R-STAFF-CLOUD (0.53): the qorahub.uz account of this employee (owner/admin), null when none.</summary>
    public Guid? CloudAccountId { get; set; }
    /// <summary>R-STAFF-CLOUD (0.53): the last password hash taken from the cloud — a new one replaces the password here.</summary>
    public string? CloudPasswordHash { get; set; }
    public bool MustChangePin { get; set; }
    public int FailedPinCount { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public bool IsBlocked { get; set; }
    /// <summary>R-THEME (0.26): "light" or null (dark) — each employee's own choice.</summary>
    public string? Theme { get; set; }
    /// <summary>Changes on PIN change/reset, block, archive, role change → existing logins become invalid.</summary>
    public Guid SecurityStamp { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public Guid? ArchivedBy { get; set; }
    public uint Version { get; set; }

    public bool IsActive => ArchivedAt is null && !IsBlocked;
}
