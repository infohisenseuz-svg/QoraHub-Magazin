using Microsoft.EntityFrameworkCore;
using QoraHub.Magazin.Modules;
using QoraHub.Magazin.Modules.Clubs;

namespace QoraHub.Magazin.Infrastructure.Backups;

/// <summary>Once a minute: disk space check, the daily backup (with Telegram copy and trial restore), old service rows.</summary>
public sealed class MaintenanceJob(IServiceScopeFactory scopes, IConfiguration config, SystemHealth health, TimeProvider time,
    ILogger<MaintenanceJob> log) : BackgroundService
{
    public static readonly TimeSpan BackupRetry = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan KeepProcessedOperations = TimeSpan.FromDays(60);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var connectionString = config.GetConnectionString("Magazin")!;
        DateOnly? lastBackupDay = null;
        var lastBackupTry = DateTimeOffset.MinValue;
        var lastPrune = DateTimeOffset.MinValue;
        await Task.Delay(TimeSpan.FromSeconds(30), time, ct);

        if (health.LastBackup is null)
        {
            try
            {
                await using var first = scopes.CreateAsyncScope();
                var onDisk = await first.ServiceProvider.GetRequiredService<BackupService>().LatestDailyOnDiskAsync(connectionString, ct);
                if (onDisk is not null) health.RememberFromDisk(onDisk);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogDebug("Latest backup not read: {Message}", ex.Message);
            }
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
        {
            var free = DiskSpace.Low(config);
            if (free is not null && health.DiskLow is null)
                log.LogWarning("Low disk space on the shop server: {Drive} has {Free} GB free", free.Name, free.FreeGb);
            health.DiskLow = free;
            health.DiskWarnGb = DiskSpace.WarnGb(config);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync(ct);
                var club = await db.Clubs.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.CreatedAt).FirstOrDefaultAsync(ct);
                var now = time.GetUtcNow();
                if (club is not null)
                {
                    var day = ClubClock.BusinessDayOf(now, club.BusinessDayCutoff, ClubClock.Zone(club.TimeZone));
                    var lastOk = health.LastBackup is { Ok: true } b ? b.At : (DateTimeOffset?)null;
                    var due = lastBackupDay != day && (lastOk is null || now - lastOk > TimeSpan.FromHours(20)) && now - lastBackupTry >= BackupRetry;
                    if (due)
                    {
                        lastBackupTry = now;
                        var backups = scope.ServiceProvider.GetRequiredService<BackupService>();
                        var result = await backups.RunAsync(connectionString, "daily", ct);
                        if (result.Ok)
                        {
                            lastBackupDay = day;
                            await scope.ServiceProvider.GetRequiredService<TelegramBackup>().SendAsync(result.File!, ct);
                            if (backups.RestoreCheckDue(time.GetUtcNow()))
                                await backups.RestoreCheckAsync(connectionString, result.File!, ct);
                        }
                    }
                }
                if (now - lastPrune > TimeSpan.FromHours(24))
                {
                    lastPrune = now;
                    var removed = await PruneAsync(db, now, ct);
                    if (removed > 0) log.LogInformation("Old service rows removed: {Count}", removed);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "Maintenance run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    public static async Task<int> PruneAsync(QoraHubDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var before = now - KeepProcessedOperations;
        return await db.ProcessedOperations.IgnoreQueryFilters().Where(o => o.CreatedAt < before).ExecuteDeleteAsync(ct);
    }
}
