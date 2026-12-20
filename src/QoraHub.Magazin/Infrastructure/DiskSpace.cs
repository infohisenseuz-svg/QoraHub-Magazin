namespace QoraHub.Magazin.Infrastructure;

/// <summary>
/// R-DISK-LOW (1.6.1, owner 2026-11-21): free space on the disk(s) of the club server — the program folder, the data folder and the
/// backup folder. A full disk on the administrator's PC broke a server update half way and the club was left without a server.
/// Below <see cref="WarnBytes"/> the admin panel and Telegram warn; below <see cref="UpdateMinBytes"/> the server does not update.
/// Both limits are settings (Magazin:DiskWarnGb, Magazin:UpdateMinFreeGb).
/// </summary>
public static class DiskSpace
{
    public const double DefaultWarnGb = 10;
    public const double DefaultUpdateMinGb = 5;
    private const double Gb = 1024d * 1024 * 1024;

    /// <summary>The fullest disk: its name (e.g. «C:\») and the free bytes.</summary>
    public sealed record Free(string Drive, long Bytes)
    {
        public double FreeGb => Math.Round(Bytes / Gb, 1);
        /// <summary>«C:» on Windows, «/» elsewhere — how the owner knows the disk.</summary>
        public string Name => Drive.TrimEnd('\\', '/') is { Length: > 0 } d ? d : Drive;
    }

    public static long WarnBytes(IConfiguration config) => Bytes(config, "Magazin:DiskWarnGb", DefaultWarnGb);
    public static long UpdateMinBytes(IConfiguration config) => Bytes(config, "Magazin:UpdateMinFreeGb", DefaultUpdateMinGb);
    public static double WarnGb(IConfiguration config) => Math.Round(WarnBytes(config) / Gb, 1);

    private static long Bytes(IConfiguration config, string key, double fallback) =>
        (long)(Math.Max(0, config.GetValue(key, fallback)) * Gb);

    /// <summary>The disk with the least free space among the server's folders (and <paramref name="more"/>); null when none can be read.</summary>
    public static Free? Lowest(IConfiguration config, params string?[] more)
    {
        Free? low = null;
        foreach (var path in new[] { AppContext.BaseDirectory, ServerPaths.DataDirectory(config), config["Magazin:BackupDirectory"] }.Concat(more))
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            try
            {
                var root = Path.GetPathRoot(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(root)) continue;
                var drive = new DriveInfo(root);
                if (!drive.IsReady) continue;
                if (low is null || drive.AvailableFreeSpace < low.Bytes) low = new Free(drive.Name, drive.AvailableFreeSpace);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { /* not readable: skip */ }
        }
        return low;
    }

    /// <summary>The fullest disk when it is below the warning limit, else null.</summary>
    public static Free? Low(IConfiguration config) => Lowest(config) is { } f && f.Bytes < WarnBytes(config) ? f : null;

    /// <summary>Why a server update must not start now (the text goes to the update log and the alert), or null when there is room.</summary>
    public static string? TooFullToUpdate(IConfiguration config, params string?[] more) =>
        Lowest(config, more) is { } f && f.Bytes < UpdateMinBytes(config)
            ? $"not enough disk space: {f.Name} has {f.FreeGb} GB free, at least {Math.Round(UpdateMinBytes(config) / Gb, 1)} GB needed"
            : null;
}
