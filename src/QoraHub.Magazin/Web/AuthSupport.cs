using System.Security.Claims;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Web;

public static class QoraHubClaims
{
    public const string EmployeeId = "gh:emp";
    public const string SecurityStamp = "gh:stamp";
    public const string ClubId = "gh:club";
    public const string MustChangePin = "gh:mcp";

    public static ClaimsPrincipal Create(LoginResult login) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.Name, login.DisplayName),
        new Claim(EmployeeId, login.EmployeeId.ToString()),
        new Claim(SecurityStamp, login.SecurityStamp.ToString()),
        new Claim(ClubId, login.ClubId.ToString()),
        new Claim(MustChangePin, login.MustChangePin ? "1" : "0"),
    ], CookieAuthenticationDefaults.AuthenticationScheme));

    public static ActorIdentity? ToIdentity(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true
        && Guid.TryParse(user.FindFirstValue(EmployeeId), out var emp)
        && Guid.TryParse(user.FindFirstValue(SecurityStamp), out var stamp)
            ? new ActorIdentity(emp, stamp)
            : null;

    public static Task SignInAsync(HttpContext http, LoginResult login)
    {
        var principal = Create(login);
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties { IsPersistent = false });
    }
}

/// <summary>Current identity from Blazor auth state (works in static SSR and interactive circuits).</summary>
public sealed class AuthStateIdentityAccessor(AuthenticationStateProvider provider) : IActorIdentityAccessor
{
    public async Task<ActorIdentity?> GetAsync() =>
        QoraHubClaims.ToIdentity((await provider.GetAuthenticationStateAsync()).User);
}

/// <summary>
/// Re-checks the employee every minute in open admin tabs: blocked/archived/PIN-reset
/// employees lose the UI even without a page reload (R-STAFF-4).
/// Services also re-check on every call via <see cref="ActorService"/>.
/// </summary>
public sealed class RevalidatingAuthStateProvider(ILoggerFactory loggerFactory, IServiceScopeFactory scopes)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        if (QoraHubClaims.ToIdentity(state.User) is not { } identity) return false;
        await using var scope = scopes.CreateAsyncScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync(ct);
        return await db.Employees.IgnoreQueryFilters().AnyAsync(e =>
            e.Id == identity.EmployeeId && e.SecurityStamp == identity.SecurityStamp && e.ArchivedAt == null && !e.IsBlocked, ct);
    }
}
