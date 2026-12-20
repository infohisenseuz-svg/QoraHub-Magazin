using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Npgsql;
using QoraHub.Magazin.Modules.Clubs;

namespace QoraHub.Magazin.Infrastructure.Backups;

/// <summary>pg_dump copies of the shop database: daily, before a migration and on demand; check, prune, trial restore.</summary>
public sealed class BackupService(IConfiguration config, SystemHealth health, TimeProvider time, ILogger<BackupService> log)
{
    public static readonly TimeSpan DumpTimeout = TimeSpan.FromMinutes(30);
    public const int KeepOther = 10;

    public TimeSpan? RestoreCheckEvery
    {
        get
        {
            var days = config.GetValue("Magazin:RestoreCheckDays", 7);
            return days <= 0 ? null : TimeSpan.FromDays(days);
        }
    }

    private string RestoreCheckFile => Path.Combine(ServerPaths.DataDirectory(config), "restore-check.json");

    public async Task<BackupResult> RunAsync(string connectionString, string reason, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        try
        {
            var (dir, keep) = await ResolveTargetAsync(connectionString, ct);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"magazin_{now:yyyyMMdd_HHmmss}_{reason}.dump");
            var part = file + ".part";
            DeleteQuietly(part);
            var cs = new NpgsqlConnectionStringBuilder(connectionString);
            try
            {
                var (exit, error) = await RunToolAsync("pg_dump",
                    ["-h", cs.Host ?? "localhost", "-p", cs.Port.ToString(), "-U", cs.Username ?? "postgres", "-d", cs.Database ?? "",
                     "-F", "c", "-f", part, "--no-password"], cs.Password, DumpTimeout, ct);
                if (exit != 0 || !File.Exists(part) || new FileInfo(part).Length == 0)
                    throw new InvalidOperationException($"pg_dump exit {exit}: {error}");
                File.Move(part, file);
            }
            finally
            {
                DeleteQuietly(part);
            }
            var unreadable = await ReadErrorAsync(file, ct);
            if (unreadable is not null)
            {
                DeleteQuietly(file);
                throw new InvalidOperationException("the copy cannot be read: " + unreadable);
            }
            Prune(dir, keep);
            CopyKeys(dir);
            var ok = new BackupResult(true, now, file, null, reason);
            health.LastBackup = ok;
            health.LastSuccessfulBackupAt = now;
            log.LogInformation("Backup done: {File}", file);
            return ok;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Backup failed ({Reason})", reason);
            var failed = new BackupResult(false, now, null, ex.Message, reason);
            health.LastBackup = failed;
            return failed;
        }
    }

    private async Task<(string Dir, int Keep)> ResolveTargetAsync(string connectionString, CancellationToken ct)
    {
        string? fromShop = null;
        var keep = 30;
        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand("SELECT \"SettingsJson\" FROM \"Clubs\" ORDER BY \"CreatedAt\" LIMIT 1", conn);
            if (await cmd.ExecuteScalarAsync(ct) is string json)
            {
                var settings = ClubSettingsService.Parse(json);
                fromShop = settings.BackupDirectory;
                keep = Math.Clamp(settings.BackupKeepCount, 3, 365);
            }
        }
        catch (PostgresException)
        {
            // no table yet (first start): defaults below
        }
        var dir = fromShop ?? config["Magazin:BackupDirectory"]
            ?? (OperatingSystem.IsWindows() ? @"C:\QoraHubMagazinBackups" : Path.Combine(AppContext.BaseDirectory, "backups"));
        return (dir, keep);
    }

    private async Task<string?> ReadErrorAsync(string file, CancellationToken ct)
    {
        var (exit, error) = await RunToolAsync("pg_restore", ["--list", file], null, TimeSpan.FromMinutes(5), ct);
        return exit == 0 ? null : $"pg_restore --list exit {exit}: {error}";
    }

    private async Task<(int Exit, string Error)> RunToolAsync(string tool, IEnumerable<string> args, string? password, TimeSpan timeout, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(FindPgTool(config, tool)) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in args) psi.ArgumentList.Add(a);
        if (!string.IsNullOrEmpty(password)) psi.Environment["PGPASSWORD"] = password;
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return (-1, tool + " did not start");
            var stdout = p.StandardOutput.ReadToEndAsync(ct);
            var stderr = p.StandardError.ReadToEndAsync(ct);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(timeout);
            try
            {
                await p.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return (-1, $"{tool} did not finish in {timeout.TotalMinutes:0} min");
            }
            await stdout;
            var err = (await stderr).Trim();
            return (p.ExitCode, err.Split('\n')[0].Trim());
        }
        catch (Win32Exception ex)
        {
            return (-1, tool + ": " + ex.Message);
        }
    }

    public bool RestoreCheckDue(DateTimeOffset now)
    {
        if (RestoreCheckEvery is not { } every || health.DiskLow is not null) return false;
        health.LastRestoreCheck ??= LoadRestoreCheck();
        var last = health.LastRestoreCheck;
        if (last is null) return true;
        return now - last.At >= (last.Ok ? every : TimeSpan.FromDays(1)) || last.At > now;
    }

    private BackupResult? LoadRestoreCheck()
    {
        try
        {
            return File.Exists(RestoreCheckFile) ? JsonSerializer.Deserialize<BackupResult>(File.ReadAllText(RestoreCheckFile)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Restores the copy into a scratch database and checks the shop is there, then drops it.</summary>
    public async Task<BackupResult> RestoreCheckAsync(string connectionString, string file, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var cs = new NpgsqlConnectionStringBuilder(connectionString);
        var baseName = cs.Database ?? "qorahub";
        var name = (baseName.Length > 40 ? baseName[..40] : baseName) + "_restore_check";
        var admin = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false }.ConnectionString;
        BackupResult result;
        try
        {
            await ExecAsync(admin, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", ct);
            await ExecAsync(admin, $"CREATE DATABASE \"{name}\" TEMPLATE template0", ct);
            try
            {
                var (exit, error) = await RunToolAsync("pg_restore",
                    ["-h", cs.Host ?? "localhost", "-p", cs.Port.ToString(), "-U", cs.Username ?? "postgres", "-d", name,
                     "--no-owner", "--no-privileges", "--exit-on-error", "--no-password", file], cs.Password, DumpTimeout, ct);
                if (exit != 0) throw new InvalidOperationException($"pg_restore exit {exit}: {error}");
                var restored = new NpgsqlConnectionStringBuilder(connectionString) { Database = name, Pooling = false }.ConnectionString;
                await using var conn = new NpgsqlConnection(restored);
                await conn.OpenAsync(ct);
                await using var cmd = new NpgsqlCommand("SELECT count(*) FROM \"Clubs\"", conn);
                if ((long)(await cmd.ExecuteScalarAsync(ct))! < 1) throw new InvalidOperationException("the restored copy has no shop");
            }
            finally
            {
                try { await ExecAsync(admin, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", CancellationToken.None); }
                catch (NpgsqlException ex) { log.LogWarning(ex, "Test database {Name} not dropped", name); }
            }
            result = new BackupResult(true, now, file, null, "restore-check");
            log.LogInformation("Trial restore of {File} done", file);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Trial restore of {File} failed", file);
            result = new BackupResult(false, now, file, ex.Message, "restore-check");
        }
        health.LastRestoreCheck = result;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RestoreCheckFile)!);
            File.WriteAllText(RestoreCheckFile, JsonSerializer.Serialize(result));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogWarning(ex, "Trial restore result not saved");
        }
        return result;
    }

    private static async Task ExecAsync(string connectionString, string sql, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    internal static string FindPgTool(IConfiguration config, string tool)
    {
        var configured = config["Magazin:PgDumpPath"];
        if (!string.IsNullOrEmpty(configured))
        {
            if (tool == "pg_dump") return configured;
            var sibling = Path.Combine(Path.GetDirectoryName(configured) ?? "", tool + Path.GetExtension(configured));
            if (File.Exists(sibling)) return sibling;
        }
        if (OperatingSystem.IsWindows())
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
            if (Directory.Exists(root))
            {
                var best = Directory.GetDirectories(root)
                    .Select(d => (Dir: d, Ok: int.TryParse(Path.GetFileName(d).Split('.')[0], out var v), Ver: v))
                    .Where(x => x.Ok && File.Exists(Path.Combine(x.Dir, "bin", tool + ".exe")))
                    .OrderByDescending(x => x.Ver)
                    .FirstOrDefault();
                if (best.Dir is not null) return Path.Combine(best.Dir, "bin", tool + ".exe");
            }
            return tool + ".exe";
        }
        return tool;
    }

    private static void DeleteQuietly(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The data-protection keys travel with the copies: without them the Telegram token cannot be read after a restore.</summary>
    private void CopyKeys(string dir)
    {
        try
        {
            var keys = Path.Combine(ServerPaths.DataDirectory(config), "keys");
            if (!Directory.Exists(keys)) return;
            var target = Path.Combine(dir, "keys");
            Directory.CreateDirectory(target);
            foreach (var f in Directory.GetFiles(keys, "*.xml")) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogWarning(ex, "Could not copy the encryption keys next to the backups");
        }
    }

    private static IEnumerable<FileInfo> Dumps(string dir, string pattern) => new DirectoryInfo(dir).GetFiles("magazin_" + pattern);

    private void Prune(string dir, int keep)
    {
        var all = Dumps(dir, "*.dump").Where(f => f.Length > 0).ToList();
        var daily = all.Where(f => f.Name.EndsWith("_daily.dump", StringComparison.Ordinal)).OrderByDescending(f => f.Name).Skip(keep);
        var other = all.Where(f => !f.Name.EndsWith("_daily.dump", StringComparison.Ordinal)).OrderByDescending(f => f.Name).Skip(KeepOther);
        foreach (var f in daily.Concat(other))
        {
            try { f.Delete(); }
            catch (IOException ex) { log.LogWarning(ex, "Could not delete old backup {File}", f.FullName); }
        }
    }

    public async Task<BackupResult?> LatestDailyOnDiskAsync(string connectionString, CancellationToken ct)
    {
        try
        {
            var (dir, _) = await ResolveTargetAsync(connectionString, ct);
            if (!Directory.Exists(dir)) return null;
            var f = Dumps(dir, "*_daily.dump").Where(x => x.Length > 0).OrderByDescending(x => x.Name).FirstOrDefault();
            return f is null ? null : new BackupResult(true, new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero), f.FullName, null, "daily");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NpgsqlException)
        {
            log.LogDebug("Latest backup not read: {Message}", ex.Message);
            return null;
        }
    }
}
