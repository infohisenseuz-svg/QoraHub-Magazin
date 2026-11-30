namespace QoraHub.Contracts;

/// <summary>
/// R-LOG-SIZE (1.16, audit 2026-11-25): a log file is cut at 100 MB and the next one starts (Serilog keeps the same number of files
/// as before), so an error repeated without end can never fill the disk of the club server, a PC or the Cloud.
/// </summary>
public static class LogLimits
{
    public const long FileBytes = 100L * 1024 * 1024;
}
