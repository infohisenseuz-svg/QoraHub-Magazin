using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Clubs;

/// <param name="Digest">«sha256:…» from GitHub, null when GitHub gave none.</param>
public sealed record UpdateInfo(string Current, string Latest, bool IsNewer, string? Notes, string AssetName, string AssetUrl, long Size, string? Digest);

/// <summary>Settings → «Обновление»: the newest installer from the project's GitHub Releases (built by .github/workflows/build.yml).
/// «Обновить» downloads it, checks its SHA-256, unpacks it and runs its install-magazin.ps1 as a Windows scheduled task
/// (SYSTEM): the script stops this service, copies the files, starts the service again; the database migrates on start with
/// a backup first. Only the owner/settings.manage, only with no open shift, only on the shop PC (Windows).</summary>
public sealed class UpdateService(IConfiguration config, ActorService actors, AuditService audit, IDbContextFactory<QoraHubDbContext> dbf,
    IHttpClientFactory http, ILogger<UpdateService> log)
{
    public const string HttpName = "updates";
    public const string TaskName = "QoraHubMagazinUpdate";
    private static readonly SemaphoreSlim Busy = new(1, 1);

    public static string CurrentVersion => typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    private string Repo => config["Magazin:UpdateRepo"] ?? throw new InvalidOperationException("Magazin:UpdateRepo is not set");
    private string Api => (config["Magazin:UpdateApi"] ?? "https://api.github.com").TrimEnd('/');
    private string Folder => Path.Combine(ServerPaths.DataDirectory(config), "updates");
    public string LogFile => Path.Combine(Folder, "update.log");

    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        await actors.RequireAsync(Permissions.SettingsManage);
        using var client = http.CreateClient(HttpName);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{Api}/repos/{Repo}/releases/latest");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var res = await client.SendAsync(req, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // no release yet
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var latest = tag.TrimStart('v', 'V');
        var asset = root.GetProperty("assets").EnumerateArray()
            .FirstOrDefault(a => (a.GetProperty("name").GetString() ?? "") is var n && n.StartsWith("QoraHubMagazin-", StringComparison.Ordinal) && n.EndsWith(".zip", StringComparison.Ordinal));
        if (asset.ValueKind != JsonValueKind.Object) return null;
        var digest = asset.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
        return new UpdateInfo(CurrentVersion, latest, IsNewer(latest, CurrentVersion),
            root.TryGetProperty("body", out var b) ? b.GetString() : null,
            asset.GetProperty("name").GetString()!, asset.GetProperty("browser_download_url").GetString()!, asset.GetProperty("size").GetInt64(), digest);
    }

    public static bool IsNewer(string latest, string current) =>
        Version.TryParse(latest, out var l) && Version.TryParse(current, out var c) && l > c;

    /// <summary>Downloads, checks and unpacks the newest installer; returns the folder with install-magazin.ps1.</summary>
    public async Task<string> PrepareAsync(UpdateInfo info, CancellationToken ct = default)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        if (!info.IsNewer) throw new DomainException(ErrorCodes.ValidationFailed);
        if (!info.AssetUrl.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase)
            && !info.AssetUrl.StartsWith(Api + "/", StringComparison.OrdinalIgnoreCase))
            throw new DomainException(ErrorCodes.PackageInvalid);
        await using (var db = await dbf.CreateDbContextAsync(ct))
            if (await db.Shifts.AnyAsync(s => s.ClosedAt == null, ct)) throw new DomainException(ErrorCodes.UpdateShiftOpen);
        if (DiskSpace.TooFullToUpdate(config, Folder) is { } why) { log.LogWarning("Update refused: {Why}", why); throw new DomainException(ErrorCodes.ServerUpdateNoSpace); }
        if (!await Busy.WaitAsync(0, ct)) throw new DomainException(ErrorCodes.ServerUpdateBusy);
        try
        {
            Directory.CreateDirectory(Folder);
            var zip = Path.Combine(Folder, info.AssetName);
            var part = zip + ".part";
            using (var client = http.CreateClient(HttpName))
            using (var res = await client.GetAsync(info.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                res.EnsureSuccessStatusCode();
                await using var file = File.Create(part);
                await res.Content.CopyToAsync(file, ct);
            }
            var size = new FileInfo(part).Length;
            string hash;
            await using (var f = File.OpenRead(part)) hash = "sha256:" + Convert.ToHexStringLower(await SHA256.HashDataAsync(f, ct));
            if (size != info.Size || (info.Digest is not null && !string.Equals(info.Digest, hash, StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(part);
                log.LogWarning("Update package rejected: size {Size}/{Expected}, hash {Hash}/{Digest}", size, info.Size, hash, info.Digest);
                throw new DomainException(ErrorCodes.PackageInvalid);
            }
            File.Move(part, zip, overwrite: true);

            var target = Path.Combine(Folder, info.Latest);
            if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
            try { ZipFile.ExtractToDirectory(zip, target); }
            catch (InvalidDataException) { throw new DomainException(ErrorCodes.PackageInvalid); }
            var script = Directory.GetFiles(target, "install-magazin.ps1", SearchOption.AllDirectories).FirstOrDefault()
                         ?? throw new DomainException(ErrorCodes.PackageInvalid);
            var dir = Path.GetDirectoryName(script)!;
            if (!File.Exists(Path.Combine(dir, "app", "QoraHub.Magazin.exe")) && !File.Exists(Path.Combine(dir, "app", "QoraHub.Magazin.dll")))
                throw new DomainException(ErrorCodes.PackageInvalid);
            await using var db = await dbf.CreateDbContextAsync(ct);
            audit.Add(db, actor.ClubId, actor.EmployeeId, "server.update_prepared", "Club", actor.ClubId,
                oldValue: new { version = CurrentVersion }, newValue: new { version = info.Latest, hash });
            await db.SaveChangesAsync(ct);
            return dir;
        }
        finally { Busy.Release(); }
    }

    /// <summary>Starts the installer of the prepared folder in a separate Windows task: this service will be stopped by it.</summary>
    public async Task LaunchAsync(string folder, string version)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        if (!OperatingSystem.IsWindows() || !Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService())
            throw new DomainException(ErrorCodes.ServerUpdateNotHere);
        var script = Path.Combine(folder, "install-magazin.ps1");
        var port = config.GetValue("Magazin:AdminPort", 5090);
        var runner = Path.Combine(Folder, "run-update.cmd");
        await File.WriteAllTextAsync(runner,
            "@echo off\r\n"
            + $"echo %date% %time% update to {version} > \"{LogFile}\"\r\n"
            + $"powershell -NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Quiet -Port {port} >> \"{LogFile}\" 2>&1\r\n"
            + $"echo exit %errorlevel% >> \"{LogFile}\"\r\n"
            + $"schtasks /Delete /TN {TaskName} /F >nul 2>&1\r\n");
        Run("schtasks", "/Create", "/TN", TaskName, "/RU", "SYSTEM", "/RL", "HIGHEST", "/SC", "ONCE", "/ST", "00:00", "/F", "/TR", $"\"{runner}\"");
        await using (var db = await dbf.CreateDbContextAsync())
        {
            audit.Add(db, actor.ClubId, actor.EmployeeId, "server.update_started", "Club", actor.ClubId, newValue: new { version });
            await db.SaveChangesAsync();
        }
        log.LogWarning("Server update to {Version} started by {Employee}", version, actor.DisplayName);
        Run("schtasks", "/Run", "/TN", TaskName);
    }

    /// <summary>What the last update wrote (shown in Settings), or null.</summary>
    public string? LastLog()
    {
        try { return File.Exists(LogFile) ? File.ReadAllText(LogFile) : null; }
        catch (IOException) { return null; }
    }

    private void Run(string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException(file + " did not start");
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit(30_000);
        if (p.ExitCode != 0)
        {
            log.LogError("{File} {Args} failed ({Code}): {Error}", file, string.Join(' ', args), p.ExitCode, err);
            throw new DomainException(ErrorCodes.ServerUpdateNotHere);
        }
    }
}
