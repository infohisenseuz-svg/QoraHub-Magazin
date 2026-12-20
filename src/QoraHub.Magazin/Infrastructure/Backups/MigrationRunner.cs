using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QoraHub.Magazin.Modules.Clubs;

namespace QoraHub.Magazin.Infrastructure.Backups;

/// <summary>Waits for PostgreSQL, takes a backup before a migration of a live database, then migrates.</summary>
public static class MigrationRunner
{
    public static readonly TimeSpan DatabaseWait = TimeSpan.FromMinutes(3);

    public static async Task MigrateAsync(IServiceProvider services, string connectionString, IConfiguration config, Serilog.ILogger log)
    {
        await using var scope = services.CreateAsyncScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync();
        await WaitForDatabaseAsync(connectionString, log);
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            if ((await db.Database.GetAppliedMigrationsAsync()).Any())
            {
                var copy = await scope.ServiceProvider.GetRequiredService<BackupService>().RunAsync(connectionString, "pre-migration");
                if (!copy.Ok && !config.GetValue<bool>("Magazin:AllowMigrationWithoutBackup"))
                    throw new InvalidOperationException("Backup before migration failed: " + copy.Error
                        + ". Fix pg_dump (Magazin:PgDumpPath) or set Magazin:AllowMigrationWithoutBackup=true.");
            }
            log.Information("Applying migrations: {Migrations}", string.Join(", ", pending));
            await db.Database.MigrateAsync();
        }
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await ClubSettingsService.EnsureDefaultsAsync(db, time);
    }

    private static async Task WaitForDatabaseAsync(string connectionString, Serilog.ILogger log)
    {
        var cs = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Timeout = 5, Pooling = false }.ConnectionString;
        var until = DateTime.UtcNow + DatabaseWait;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var c = new NpgsqlConnection(cs);
                await c.OpenAsync();
                if (attempt > 1) log.Information("Database is ready (attempt {Attempt})", attempt);
                return;
            }
            catch (PostgresException ex) when (ex.SqlState != "57P03")
            {
                return; // the server answers; a real error (password, rights) shows up in MigrateAsync
            }
            catch (Exception ex) when (ex is NpgsqlException or SocketException or IOException or TimeoutException)
            {
                if (DateTime.UtcNow >= until) return;
                log.Warning("Database not ready yet (attempt {Attempt}): {Message}", attempt, ex.Message);
            }
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
