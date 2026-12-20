namespace QoraHub.Magazin.Infrastructure.Backups;

/// <summary>What the server knows about its own health: backups, disk, clock. Singleton, in memory.</summary>
public sealed class SystemHealth
{
    public static readonly TimeSpan BackupMaxAge = TimeSpan.FromHours(26);
    public static readonly TimeSpan BackupStartGrace = TimeSpan.FromMinutes(15);

    public BackupResult? LastBackup { get; set; }
    public DateTimeOffset? LastSuccessfulBackupAt { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastReconciliationAt { get; set; }
    public BackupResult? LastOffsite { get; set; }
    public BackupResult? LastCloudCopy { get; set; }
    public int BalanceMismatches { get; set; }
    public DiskSpace.Free? DiskLow { get; set; }
    public double DiskWarnGb { get; set; } = 10.0;
    public string? UpdateWaitsForDisk { get; set; }
    public BackupResult? LastRestoreCheck { get; set; }
    public TimeSpan? ClockOff { get; set; }

    public bool IsBackupMissing(DateTimeOffset now) =>
        LastSuccessfulBackupAt is { } at ? now - at > BackupMaxAge : now - StartedAt > BackupStartGrace;

    public void RememberFromDisk(BackupResult copy)
    {
        LastBackup = copy;
        if (!copy.Ok) return;
        if (LastSuccessfulBackupAt is null || copy.At > LastSuccessfulBackupAt) LastSuccessfulBackupAt = copy.At;
    }
}
