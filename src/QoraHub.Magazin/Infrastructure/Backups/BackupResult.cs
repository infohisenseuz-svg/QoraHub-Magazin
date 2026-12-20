namespace QoraHub.Magazin.Infrastructure.Backups;

public sealed record BackupResult(bool Ok, DateTimeOffset At, string? File, string? Error, string Reason);
