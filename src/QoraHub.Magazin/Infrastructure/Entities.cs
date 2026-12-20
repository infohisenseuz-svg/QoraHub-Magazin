namespace QoraHub.Magazin.Infrastructure;

/// <summary>Marker for club-owned rows. EF applies the tenant filter to every such entity.</summary>
public interface IClubOwned
{
    Guid ClubId { get; }
}

/// <summary>Idempotency record (R-IDEM-1). Written in the same transaction as the operation.</summary>
public sealed class ProcessedOperation
{
    public Guid OperationId { get; set; }
    public Guid ClubId { get; set; }
    public string Kind { get; set; } = "";
    public string ResultJson { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Audit 2026-10-03: SHA-256 of what was asked (amount, client, tariff…); a repeat with other inputs is refused.</summary>
    public string? RequestHash { get; set; }
}

/// <summary>Immutable audit record (DOMAIN_RULES §13). UPDATE/DELETE blocked by DB trigger.</summary>
public sealed class AuditEntry : IClubOwned
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string ActorType { get; set; } = "";
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string? OldJson { get; set; }
    public string? NewJson { get; set; }
    public string? Ip { get; set; }
    public Guid? DeviceId { get; set; }
    public string? TraceId { get; set; }
}
