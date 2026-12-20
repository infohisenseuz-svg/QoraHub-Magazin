using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Infrastructure.Backups;
using QoraHub.Magazin.Modules.Clubs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules;

/// <summary>
/// R-BACKUP-TG: the nightly database copy also goes to one Telegram chat as a file — if the Admin PC's disk dies,
/// the club's clients and balances survive. Not encrypted (the owner's decision 2026-09-27): only one chat gets it.
/// R-TG-TOPICS (0.37): when that chat is the club's group with topics, the file goes to «Резервные копии».
/// </summary>
public sealed class TelegramBackup(IDbContextFactory<QoraHubDbContext> dbf, TelegramApi api, IDataProtectionProvider protection,
    SystemHealth health, INoticeSink notices, TimeProvider time, ILogger<TelegramBackup> log, TelegramTopics? topics = null)
{
    /// <summary>Telegram bots may send files up to 50 MB; a little margin for the form.</summary>
    public const long MaxBytes = 49L * 1024 * 1024;

    /// <summary>Sends <paramref name="file"/>; null when the copy is not set up (no token or no chat).</summary>
    public async Task<BackupResult?> SendAsync(string file, CancellationToken ct)
    {
        await using var db = await dbf.CreateDbContextAsync(ct);
        var club = await db.Clubs.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (club is null) return null;
        var tg = ClubSettingsService.Parse(club.SettingsJson).Telegram;
        if (tg.TokenProtected is null || string.IsNullOrEmpty(tg.BackupChatId)) return null;

        var now = time.GetUtcNow();
        BackupResult result;
        try
        {
            var token = TelegramSettingsService.TelegramProtector(protection).Unprotect(tg.TokenProtected);
            var size = new FileInfo(file).Length;
            if (size > MaxBytes) throw new InvalidOperationException($"файл {size / 1024 / 1024} МБ — больше 50 МБ, Telegram такой не принимает");
            var caption = $"{club.Name}: резервная копия базы QoraHub {now.ToOffset(ClubClock.Zone(club.TimeZone).GetUtcOffset(now)):dd.MM.yyyy HH:mm}. "
                          + "Храните этот чат закрытым: в копии телефоны и балансы клиентов.";
            var sent = false;
            var topic = topics is null ? null : await topics.ResolveAsync(tg, token, tg.BackupChatId, NoticeTopics.Backups, ct);
            for (var attempt = 0; attempt < 3 && !sent; attempt++)
            {
                try
                {
                    sent = topic is { } t ? await api.SendFileToTopicAsync(token, tg.BackupChatId, t, file, caption, ct)
                        : await api.SendFileAsync(token, tg.BackupChatId, file, caption, ct);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested && attempt < 2) { }
                if (!sent && attempt < 2) await Task.Delay(TimeSpan.FromSeconds(5 * (attempt + 1)), time, ct);
            }
            if (!sent) throw new InvalidOperationException("Telegram не принял файл (проверьте токен и Chat ID для копии, напишите боту /start)");
            result = new BackupResult(true, now, file, null, "telegram");
            log.LogInformation("Backup sent to Telegram: {File}", file);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) // audit 2026-10-03: an HTTP timeout (TaskCanceledException) is a failure too
        {
            result = new BackupResult(false, now, file, ex is TaskCanceledException ? "Telegram не ответил вовремя (медленный интернет)" : ex.Message, "telegram");
            log.LogError("Backup not sent to Telegram: {Message}", ex.Message);
            notices.Publish(new Notice(NoticeKinds.Backup, $"❌ Копия базы не отправлена в Telegram: {result.Error}", "backup:telegram"));
        }
        health.LastOffsite = result;
        return result;
    }
}
