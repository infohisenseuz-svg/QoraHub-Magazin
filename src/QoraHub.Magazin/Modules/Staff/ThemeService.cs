using QoraHub.Magazin.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Staff;

/// <summary>R-THEME (0.26): «тёмная / светлая» — each employee's own choice, kept with the employee (any PC, any phone).</summary>
public sealed class ThemeService(IDbContextFactory<QoraHubDbContext> dbf, ActorService actors)
{
    public const string Light = "light";
    public const string Dark = "dark";

    public async Task<string> GetAsync()
    {
        var actor = await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Employees.Where(e => e.Id == actor.EmployeeId).Select(e => e.Theme).SingleAsync() == Light ? Light : Dark;
    }

    public async Task SetAsync(string theme)
    {
        var actor = await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        // a plain column update: the employee's row version (PIN, role changes) is not touched
        await db.Employees.Where(e => e.Id == actor.EmployeeId)
            .ExecuteUpdateAsync(x => x.SetProperty(e => e.Theme, theme == Light ? Light : null));
    }
}
