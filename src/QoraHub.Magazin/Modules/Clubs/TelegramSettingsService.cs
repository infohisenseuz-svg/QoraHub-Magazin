using System.Text.Json;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Clubs;

/// <summary>Settings → Telegram: the owner's bot, the chats, the nightly copy of the database.</summary>
public sealed class TelegramSettingsService(
    IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, TimeProvider time, IConfiguration config,
    IDataProtectionProvider protection, TelegramApi telegram, Infrastructure.Backups.BackupService backups, TelegramBackup telegramBackup)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IDataProtector TelegramProtector(IDataProtectionProvider p) => p.CreateProtector("QoraHubMagazin.Telegram.v1");

    public async Task<TelegramSettings> GetAsync()
    {
        await actors.RequireAsync(Permissions.SettingsManage);
        await using var db = await dbf.CreateDbContextAsync();
        return ClubSettingsService.Parse((await db.Clubs.AsNoTracking().SingleAsync()).SettingsJson).Telegram;
    }

    /// <param name="token">null = keep the saved token; "" = remove it.</param>
    /// <param name="topics">null = keep; a change forgets the topics made before (they are made again).</param>
    public async Task UpdateAsync(string? token, IReadOnlyList<string> chatIds, IReadOnlyList<string> muted, bool? topics = null)
    {
        var ids = chatIds.Select(c => c.Trim()).Where(c => c.Length > 0).Distinct().ToList();
        if (ids.Count > 10 || ids.Any(c => !long.TryParse(c, out _))) throw new DomainException(ErrorCodes.ValidationFailed);
        token = token?.Trim();
        if (!string.IsNullOrEmpty(token) && (token.Length > 100 || !token.Contains(':'))) throw new DomainException(ErrorCodes.ValidationFailed);
        var protector = TelegramProtector(protection);
        await ChangeAsync("club.telegram_changed", s => s with
        {
            Telegram = s.Telegram with
            {
                TokenProtected = token is null ? s.Telegram.TokenProtected : token.Length == 0 ? null : protector.Protect(token),
                ChatIds = ids, Muted = muted.Where(NoticeKinds.All.Contains).Distinct().ToList(),
                Topics = topics ?? s.Telegram.Topics,
                TopicIds = topics is { } t && t != s.Telegram.Topics || !ids.SequenceEqual(s.Telegram.ChatIds) || token is { Length: > 0 }
                    ? new Dictionary<string, int>() : s.Telegram.TopicIds,
            },
        }, auditValue: new { chats = ids.Count, muted, tokenChanged = token is not null, topics });
    }

    /// <summary>«Создать темы заново» — after topics were deleted in the group or the bot got the right later.</summary>
    public Task ResetTopicsAsync() =>
        ChangeAsync("club.telegram_topics_reset", s => s with { Telegram = s.Telegram with { TopicIds = new Dictionary<string, int>() } });

    /// <summary>«Проверить»: a test message with the saved token to every saved chat. False → telegram_failed.</summary>
    public async Task TestAsync()
    {
        await actors.RequireAsync(Permissions.SettingsManage);
        await using var db = await dbf.CreateDbContextAsync();
        var club = await db.Clubs.AsNoTracking().SingleAsync();
        var t = ClubSettingsService.Parse(club.SettingsJson).Telegram;
        if (!t.Enabled) throw new DomainException(ErrorCodes.TelegramFailed);
        string token;
        try { token = TelegramProtector(protection).Unprotect(t.TokenProtected!); }
        catch (System.Security.Cryptography.CryptographicException) { throw new DomainException(ErrorCodes.TelegramFailed); }
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        if (!await TelegramSender.TestAsync(telegram, token, t.ChatIds, club.Name, cts.Token)) throw new DomainException(ErrorCodes.TelegramFailed);
    }

    /// <summary>The chat for the nightly database copy ("" = off). Only the owner.</summary>
    public async Task UpdateBackupChatAsync(string? chatId)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        if (!actor.IsOwner) throw new DomainException(ErrorCodes.Forbidden);
        chatId = string.IsNullOrWhiteSpace(chatId) ? null : chatId.Trim();
        if (chatId is not null && !long.TryParse(chatId, out _)) throw new DomainException(ErrorCodes.ValidationFailed);
        await ChangeAsync("club.telegram_backup_changed", s => s with { Telegram = s.Telegram with { BackupChatId = chatId } },
            auditValue: new { on = chatId is not null });
    }

    /// <summary>«Отправить копию сейчас»: a fresh copy, sent at once.</summary>
    public async Task SendBackupNowAsync()
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        if (!actor.IsOwner) throw new DomainException(ErrorCodes.Forbidden);
        var copy = await backups.RunAsync(config.GetConnectionString("Magazin")!, "manual");
        if (!copy.Ok) throw new DomainException(ErrorCodes.BackupFailed);
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        var sent = await telegramBackup.SendAsync(copy.File!, cts.Token);
        if (sent is not { Ok: true }) throw new DomainException(ErrorCodes.TelegramFailed);
    }

    private async Task ChangeAsync(string action, Func<ClubSettings, ClubSettings> change, object? auditValue = null)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.Clubs.SingleAsync();
        var updated = change(ClubSettingsService.Parse(c.SettingsJson));
        c.SettingsJson = JsonSerializer.Serialize(updated, Json);
        audit.Add(db, actor.ClubId, actor.EmployeeId, action, "Club", c.Id, newValue: auditValue ?? (object)new { at = time.GetUtcNow() });
        await db.SaveChangesAsync();
    }
}
