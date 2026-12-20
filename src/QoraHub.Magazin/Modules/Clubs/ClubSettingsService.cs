using System.Text.Json;
using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Modules.Clubs;

/// <summary>Settings stored in Clubs.SettingsJson. Every value has a sensible default.</summary>
public sealed record ClubSettings
{
    public string? BackupDirectory { get; init; }
    public int BackupKeepCount { get; init; } = 30;
    /// <summary>The banknotes counted at «Закрыть смену», biggest first (Settings → Правила).</summary>
    public long[] CashNotes { get; init; } = [200_000, 100_000, 50_000, 20_000, 10_000, 5_000, 2_000, 1_000];
    public TelegramSettings Telegram { get; init; } = new();
    /// <summary>Stage 1: lines printed under the store name on a receipt (address, phone, «спасибо»).</summary>
    public string? ReceiptNote { get; init; }
}

/// <summary>Telegram notifications. The bot token is kept encrypted (Data Protection); chats are numeric ids.</summary>
public sealed record TelegramSettings
{
    public string? TokenProtected { get; init; }
    public IReadOnlyList<string> ChatIds { get; init; } = [];
    /// <summary>Notice kinds switched off (NoticeKinds); empty = all on.</summary>
    public IReadOnlyList<string> Muted { get; init; } = [];
    /// <summary>The chat that gets the nightly database copy as a file; null = not sent.</summary>
    public string? BackupChatId { get; init; }
    /// <summary>The chats are groups with topics — each notice goes to its topic (NoticeTopics).</summary>
    public bool Topics { get; init; }
    /// <summary>"chat:topic" → the topic id the bot created; 0 = the chat has no topics.</summary>
    public IReadOnlyDictionary<string, int> TopicIds { get; init; } = new Dictionary<string, int>();
    public bool Enabled => TokenProtected is not null && ChatIds.Count > 0;
}

public sealed record ClubSettingsDto(Guid Id, string Name, string TimeZone, TimeOnly BusinessDayCutoff, ClubSettings Settings);

public sealed record ExpenseCategoryDto(Guid Id, string Name);

public sealed class ClubSettingsService(
    IDbContextFactory<QoraHubDbContext> dbf, ActorService actors, AuditService audit, TimeProvider time,
    Infrastructure.Backups.BackupService backups, Infrastructure.Backups.SystemHealth health, IConfiguration config)
{
    public Infrastructure.Backups.BackupResult? LastBackup => health.LastBackup;

    /// <summary>Manual backup from Settings (settings.manage).</summary>
    public async Task<Infrastructure.Backups.BackupResult> BackupNowAsync()
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        var result = await backups.RunAsync(config.GetConnectionString("Magazin")!, "manual");
        await using var db = await dbf.CreateDbContextAsync();
        audit.Add(db, actor.ClubId, actor.EmployeeId, "backup.manual", "Club", actor.ClubId, newValue: new { result.Ok, result.File, result.Error });
        await db.SaveChangesAsync();
        return result;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly string[] DefaultExpenseCategories = ["Аренда", "Коммунальные услуги", "Хозяйственные", "Доставка", "Прочее"];

    public static ClubSettings Parse(string json) =>
        string.IsNullOrWhiteSpace(json) ? new() : JsonSerializer.Deserialize<ClubSettings>(json, Json) ?? new();

    public static string Serialize(ClubSettings settings) => JsonSerializer.Serialize(settings, Json);

    public async Task<ClubSettingsDto> GetAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.Clubs.AsNoTracking().SingleAsync();
        return new ClubSettingsDto(c.Id, c.Name, c.TimeZone, c.BusinessDayCutoff, Parse(c.SettingsJson));
    }

    public async Task UpdateAsync(string name, TimeOnly businessDayCutoff, string? backupDirectory)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        name = (name ?? "").Trim();
        if (name.Length is 0 or > 100) throw new DomainException(ErrorCodes.ValidationFailed);

        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.Clubs.SingleAsync();
        var old = new { c.Name, c.BusinessDayCutoff, Settings = Parse(c.SettingsJson) };
        var settings = Parse(c.SettingsJson) with { BackupDirectory = string.IsNullOrWhiteSpace(backupDirectory) ? null : backupDirectory.Trim() };
        c.Name = name;
        c.BusinessDayCutoff = businessDayCutoff;
        c.SettingsJson = JsonSerializer.Serialize(settings, Json);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "club.settings_changed", "Club", c.Id, old, new { name, businessDayCutoff, Settings = settings });
        await db.SaveChangesAsync();
    }

    /// <summary>The banknotes counted at «Закрыть смену».</summary>
    public async Task UpdateCashNotesAsync(IReadOnlyList<long> cashNotes)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        if (cashNotes.Count is 0 or > 15 || cashNotes.Any(n => n is <= 0 or > 10_000_000)) throw new DomainException(ErrorCodes.ValidationFailed);
        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.Clubs.SingleAsync();
        var old = Parse(c.SettingsJson);
        c.SettingsJson = JsonSerializer.Serialize(old with { CashNotes = cashNotes.Distinct().OrderByDescending(n => n).ToArray() }, Json);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "club.cash_notes_changed", "Club", c.Id, new { old.CashNotes }, new { cashNotes });
        await db.SaveChangesAsync();
    }

    public const int MaxReceiptNote = 300;

    /// <summary>Stage 1: the text under the store name on a printed receipt.</summary>
    public async Task UpdateReceiptNoteAsync(string? note)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > MaxReceiptNote) throw new DomainException(ErrorCodes.ValidationFailed);
        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.Clubs.SingleAsync();
        var old = Parse(c.SettingsJson);
        c.SettingsJson = JsonSerializer.Serialize(old with { ReceiptNote = note }, Json);
        audit.Add(db, actor.ClubId, actor.EmployeeId, "club.receipt_note_changed", "Club", c.Id, new { old.ReceiptNote }, new { ReceiptNote = note });
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<ExpenseCategoryDto>> ListExpenseCategoriesAsync()
    {
        await actors.RequireAsync();
        await using var db = await dbf.CreateDbContextAsync();
        return await db.ExpenseCategories.AsNoTracking().Where(x => x.ArchivedAt == null)
            .OrderBy(x => x.Name).Select(x => new ExpenseCategoryDto(x.Id, x.Name)).ToListAsync();
    }

    public async Task AddExpenseCategoryAsync(string name)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        name = (name ?? "").Trim();
        if (name.Length is 0 or > 50) throw new DomainException(ErrorCodes.ValidationFailed);
        await using var db = await dbf.CreateDbContextAsync();
        db.ExpenseCategories.Add(new ExpenseCategory { Id = Ids.New(time), ClubId = actor.ClubId, Name = name });
        try { await db.SaveChangesAsync(); }
        catch (Exception ex) when (DbErrors.MapConstraint(ex) is { } d) { throw d; }
    }

    public async Task ArchiveExpenseCategoryAsync(Guid id)
    {
        var actor = await actors.RequireAsync(Permissions.SettingsManage);
        await using var db = await dbf.CreateDbContextAsync();
        var c = await db.ExpenseCategories.FirstOrDefaultAsync(x => x.Id == id && x.ArchivedAt == null)
            ?? throw new DomainException(ErrorCodes.NotFound);
        c.ArchivedAt = time.GetUtcNow();
        audit.Add(db, actor.ClubId, actor.EmployeeId, "expense_category.archived", "ExpenseCategory", id);
        await db.SaveChangesAsync();
    }

    /// <summary>Startup: clubs created before Phase 2 get default expense categories.</summary>
    public static async Task EnsureDefaultsAsync(QoraHubDbContext db, TimeProvider time)
    {
        var clubs = await db.Clubs.IgnoreQueryFilters().Select(c => c.Id).ToListAsync();
        foreach (var clubId in clubs)
        {
            if (await db.ExpenseCategories.IgnoreQueryFilters().AnyAsync(x => x.ClubId == clubId)) continue;
            db.ExpenseCategories.AddRange(DefaultExpenseCategories.Select(n =>
                new ExpenseCategory { Id = Ids.New(time), ClubId = clubId, Name = n }));
        }
        await db.SaveChangesAsync();
    }
}
