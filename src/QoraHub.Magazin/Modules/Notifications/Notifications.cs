using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Threading.Channels;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Infrastructure.Backups;
using QoraHub.Magazin.Modules.Clubs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules;

/// <summary>What the owner can get in Telegram. Each kind can be muted in the settings.</summary>
public static class NoticeKinds
{
    public const string ShiftClosed = "shift_closed";
    public const string Refund = "refund";
    public const string Backup = "backup";
    /// <summary>Stock of a product at or below its minimum (stage 1).</summary>
    public const string LowStock = "low_stock";

    public static readonly IReadOnlyList<string> All = [ShiftClosed, Refund, Backup, LowStock];
}

/// <summary>In a Telegram group with topics (a forum) every notice goes to its topic; the bot creates the topics itself.</summary>
public static class NoticeTopics
{
    public const string Backups = "backups";
    public const string Cash = "cash";
    public const string Stock = "stock";
    public const string System = "system";

    public static readonly IReadOnlyList<string> All = [Backups, Cash, Stock, System];

    public static string Of(string kind) => kind switch
    {
        NoticeKinds.Backup => Backups,
        NoticeKinds.ShiftClosed or NoticeKinds.Refund => Cash,
        NoticeKinds.LowStock => Stock,
        _ => System,
    };

    /// <summary>The topic's name in the group (Russian: the owner and the staff read it).</summary>
    public static string Name(string topic) => topic switch
    {
        Backups => "Резервные копии",
        Cash => "Касса и смены",
        Stock => "Склад",
        _ => "Система",
    };

    /// <summary>Only a supergroup (id -100…) can have topics; a personal chat gets plain messages.</summary>
    public static bool CanHaveTopics(string chatId) => chatId.StartsWith("-100", StringComparison.Ordinal);

    public static string Key(string chatId, string topic) => chatId + ":" + topic;
}

/// <param name="DedupeKey">Same key → sent at most once per Repeat (default 1 hour).</param>
public sealed record Notice(string Kind, string Text, string? DedupeKey = null, TimeSpan? Repeat = null);

/// <summary>Services publish notices here; they are sent in the background (a slow Telegram never slows the cash desk).</summary>
public interface INoticeSink
{
    void Publish(Notice notice);
}

public sealed class NoticeQueue : INoticeSink
{
    private readonly Channel<Notice> _channel = Channel.CreateBounded<Notice>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });
    public ChannelReader<Notice> Reader => _channel.Reader;
    public void Publish(Notice notice) => _channel.Writer.TryWrite(notice);
}

/// <summary>Telegram Bot API. Tests replace it.</summary>
public class TelegramApi
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public virtual async Task<bool> SendAsync(string token, string chatId, string text, CancellationToken ct)
    {
        using var res = await Http.PostAsJsonAsync($"https://api.telegram.org/bot{token}/sendMessage",
            new { chat_id = chatId, text, disable_web_page_preview = true }, ct);
        return res.IsSuccessStatusCode;
    }

    /// <summary>A file to a chat (the nightly database copy). Bots may send files up to 50 MB.</summary>
    public virtual Task<bool> SendFileAsync(string token, string chatId, string path, string caption, CancellationToken ct) =>
        SendFileToTopicAsync(token, chatId, null, path, caption, ct);

    /// <summary>R-TG-TOPICS: a message into a topic of a group with topics.</summary>
    public virtual async Task<bool> SendToTopicAsync(string token, string chatId, int topicId, string text, CancellationToken ct)
    {
        using var res = await Http.PostAsJsonAsync($"https://api.telegram.org/bot{token}/sendMessage",
            new { chat_id = chatId, message_thread_id = topicId, text, disable_web_page_preview = true }, ct);
        return res.IsSuccessStatusCode;
    }

    public virtual async Task<bool> SendFileToTopicAsync(string token, string chatId, int? topicId, string path, string caption, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        await using var file = File.OpenRead(path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent(chatId), "chat_id" },
            { new StringContent(caption), "caption" },
            { new StreamContent(file), "document", Path.GetFileName(path) },
        };
        if (topicId is { } t) form.Add(new StringContent(t.ToString(System.Globalization.CultureInfo.InvariantCulture)), "message_thread_id");
        using var res = await http.PostAsync($"https://api.telegram.org/bot{token}/sendDocument", form, ct);
        return res.IsSuccessStatusCode;
    }

    /// <summary>R-TG-TOPICS: creates a topic; null when the chat has no topics or the bot may not manage them.</summary>
    public virtual async Task<int?> CreateTopicAsync(string token, string chatId, string name, CancellationToken ct)
    {
        using var res = await Http.PostAsJsonAsync($"https://api.telegram.org/bot{token}/createForumTopic", new { chat_id = chatId, name }, ct);
        if (!res.IsSuccessStatusCode) return null;
        var body = await res.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        return body.TryGetProperty("result", out var r) && r.TryGetProperty("message_thread_id", out var id) ? id.GetInt32() : null;
    }
}

/// <summary>
/// R-TG-TOPICS (0.37): finds (or creates once) the topic of a notice in a group with topics. Topic ids are kept in the club settings;
/// 0 = this chat has no topics (the notice goes as a plain message). «Создать темы заново» in the settings forgets them.
/// </summary>
public sealed class TelegramTopics(IServiceScopeFactory scopes, TelegramApi api, ILogger<TelegramTopics> log)
{
    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>The topic id for this chat, or null for a plain message.</summary>
    public async Task<int?> ResolveAsync(TelegramSettings tg, string token, string chatId, string topic, CancellationToken ct)
    {
        if (!tg.Topics || !NoticeTopics.CanHaveTopics(chatId)) return null;
        var key = NoticeTopics.Key(chatId, topic);
        if (tg.TopicIds.TryGetValue(key, out var known)) return known > 0 ? known : null;
        await _one.WaitAsync(ct);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync(ct);
            var club = await db.Clubs.IgnoreQueryFilters().OrderBy(c => c.CreatedAt).FirstAsync(ct);
            var settings = ClubSettingsService.Parse(club.SettingsJson);
            if (settings.Telegram.TopicIds.TryGetValue(key, out known)) return known > 0 ? known : null; // made by the previous notice
            int? id = null;
            try { id = await api.CreateTopicAsync(token, chatId, NoticeTopics.Name(topic), ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning("Telegram topic not created (tried again with the next notice): {Message}", ex.Message);
                return null;
            }
            if (id is null) log.LogWarning("Chat {Chat} has no topics or the bot may not manage them — plain messages", chatId);
            var ids = new Dictionary<string, int>(settings.Telegram.TopicIds) { [key] = id ?? 0 };
            club.SettingsJson = ClubSettingsService.Serialize(settings with { Telegram = settings.Telegram with { TopicIds = ids } });
            await db.SaveChangesAsync(ct);
            return id;
        }
        finally { _one.Release(); }
    }
}

/// <summary>
/// Sends queued notices to the club's Telegram chats. The same DedupeKey is sent at most once per <see cref="Repeat"/>
/// (a PC that stays offline is reported once an hour, not every minute).
/// </summary>
public sealed class TelegramSender(NoticeQueue queue, IServiceScopeFactory scopes, TelegramApi api, IDataProtectionProvider protection,
    TimeProvider time, ILogger<TelegramSender> log, TelegramTopics? topics = null) : BackgroundService
{
    public static readonly TimeSpan Repeat = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _sent = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var notice in queue.Reader.ReadAllAsync(ct))
        {
            try { await SendAsync(notice, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogWarning("Telegram notice not sent: {Message}", ex.Message); }
        }
    }

    public async Task<bool> SendAsync(Notice notice, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (notice.DedupeKey is { } key && _sent.TryGetValue(key, out var last) && now - last < (notice.Repeat ?? Repeat)) return false;

        await using var scope = scopes.CreateAsyncScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync(ct);
        var club = await db.Clubs.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (club is null) return false;
        var tg = ClubSettingsService.Parse(club.SettingsJson).Telegram;
        if (!tg.Enabled || tg.Muted.Contains(notice.Kind)) return false;
        var token = TelegramSettingsService.TelegramProtector(protection).Unprotect(tg.TokenProtected!);

        var ok = false;
        foreach (var chat in tg.ChatIds)
        {
            var sent = false;
            // R-TG-TOPICS: in a group with topics the club name is the group's — the text alone.
            var topic = topics is null ? null : await topics.ResolveAsync(tg, token, chat, NoticeTopics.Of(notice.Kind), ct);
            for (var attempt = 0; attempt < 3 && !sent; attempt++)
            {
                try
                {
                    sent = topic is { } t ? await api.SendToTopicAsync(token, chat, t, notice.Text, ct)
                        : await api.SendAsync(token, chat, $"{club.Name}\n{notice.Text}", ct);
                }
                catch (HttpRequestException) when (attempt < 2) { await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), time, ct); }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested && attempt < 2) { }
            }
            ok |= sent;
        }
        if (ok && notice.DedupeKey is { } k) _sent[k] = now;
        return ok;
    }

    /// <summary>Settings → «Проверить»: one message now, the result shown to the admin.</summary>
    public static async Task<bool> TestAsync(TelegramApi api, string token, IReadOnlyList<string> chats, string clubName, CancellationToken ct)
    {
        var ok = chats.Count > 0;
        foreach (var chat in chats)
        {
            try { ok &= await api.SendAsync(token, chat, $"{clubName}\nQoraHub: проверка уведомлений ✅", ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { ok = false; }
        }
        return ok;
    }
}

/// <summary>
/// Every minute: conditions that last (PC offline during a session, PC problems, backups, subscription) → notices.
/// One-off events (admin call, low mark, shift closed, refund) are published by the services themselves.
/// </summary>
public sealed class NoticeWatchJob(IServiceScopeFactory scopes, INoticeSink sink, SystemHealth health, TimeProvider time,
    ILogger<NoticeWatchJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(45), time, ct);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
        {
            try { await RunOnceAsync(ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "Notice watch failed"); }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<QoraHubDbContext>>().CreateDbContextAsync(ct);
        var club = await db.Clubs.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (club is null) return;
        var now = time.GetUtcNow();

        if (health.LastBackup is { Ok: false } failed)
            sink.Publish(new Notice(NoticeKinds.Backup, $"❌ Резервная копия не создана: {failed.Error}", "backup:failed"));
        else if (health.IsBackupMissing(now))
            sink.Publish(new Notice(NoticeKinds.Backup, "❌ Резервной копии нет больше суток.", "backup:missing"));

        // R-DISK-LOW (1.6.1, owner 2026-11-21): a full disk breaks the server update and the copies — tell the owner before it is full.
        if (health.DiskLow is { } disk)
            sink.Publish(new Notice(NoticeKinds.Backup,
                $"💾 На компьютере администратора мало места: на диске {disk.Name} свободно {disk.FreeGb} ГБ (нужно хотя бы {health.DiskWarnGb} ГБ). "
                + "Удалите лишнее, иначе не будут работать обновления программы и резервные копии."
                + (health.UpdateWaitsForDisk is { } waits ? $" Обновление программы {waits} ждёт, пока не освободится место." : ""),
                "disk:low", TimeSpan.FromHours(6)));

        // R-CLOCK-CHECK (1.16): a wrong clock ends sessions early (or gives free time) and can close the subscription.
        if (health.ClockOff is { } off)
            sink.Publish(new Notice(NoticeKinds.Backup,
                $"🕒 Часы компьютера администратора {(off < TimeSpan.Zero ? "отстают" : "спешат")} на {Math.Abs((int)Math.Round(off.TotalMinutes))} мин. "
                + "Параметры Windows → Время и язык → «Установить время автоматически» = Вкл, часовой пояс Ташкент. Иначе время в чеках и отчётах будет неверным.",
                "clock:wrong", TimeSpan.FromHours(6)));
        // R-BACKUP-CHECK (1.16): the weekly trial restore failed — the copies may not save the club.
        if (health.LastRestoreCheck is { Ok: false } trial)
            sink.Publish(new Notice(NoticeKinds.Backup,
                $"❌ Пробное восстановление резервной копии не удалось: {trial.Error}. Копии могут не помочь при поломке — напишите разработчику.",
                "backup:restore", TimeSpan.FromDays(1)));
    }
}
