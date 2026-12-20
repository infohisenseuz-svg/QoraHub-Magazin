using System.Diagnostics;
using System.Text.Json;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>
/// Adds audit rows to the caller's DbContext so they commit in the same SaveChanges
/// as the audited change. Never pass secrets (PINs, hashes, tokens) in old/new values.
/// </summary>
public sealed class AuditService(TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Add(QoraHubDbContext db, Guid clubId, Guid? actorEmployeeId, string action,
        string entityType, Guid? entityId, object? oldValue = null, object? newValue = null)
    {
        db.AuditLog.Add(new AuditEntry
        {
            Id = Ids.New(time),
            ClubId = clubId,
            OccurredAt = time.GetUtcNow(),
            ActorType = actorEmployeeId is null ? "System" : "Employee",
            ActorId = actorEmployeeId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldJson = oldValue is null ? null : JsonSerializer.Serialize(oldValue, Json),
            NewJson = newValue is null ? null : JsonSerializer.Serialize(newValue, Json),
            TraceId = Activity.Current?.TraceId.ToString(),
        });
    }
}

public static class Ids
{
    /// <summary>UUID v7 (time-ordered) — R-ID-1.</summary>
    public static Guid New(TimeProvider time) => Guid.CreateVersion7(time.GetUtcNow());
}
