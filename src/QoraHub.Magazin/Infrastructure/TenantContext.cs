namespace QoraHub.Magazin.Infrastructure;

/// <summary>
/// Club of the current authenticated actor (scoped). Fail-closed: when not set,
/// the EF global filter matches <see cref="Guid.Empty"/> and returns nothing.
/// ClubId is never taken from request input — only from the authenticated actor.
/// </summary>
public sealed class TenantContext
{
    public Guid? ClubId { get; private set; }

    public void Set(Guid clubId)
    {
        if (ClubId is { } existing && existing != clubId)
            throw new InvalidOperationException("Tenant already set to another club in this scope.");
        ClubId = clubId;
    }
}
