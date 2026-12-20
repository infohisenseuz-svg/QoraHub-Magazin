using System.Text.RegularExpressions;

namespace QoraHub.Contracts;

/// <summary>
/// R-CLOUD-ERRORS (0.37): one kind of serious error (log level Error / Fatal) of a club's server or PC. Message = the log's
/// template and the exception's type and first line, numbers of 5+ digits masked — no phones, names or amounts. Of the
/// filled-in values only {Error} and {Version} are put in (1.15.3, first line, as the exception's), the others stay names.
/// Count = how many times since the last report.
/// </summary>
public sealed record ErrorReport(string Source, string Category, string Message, int Count, DateTimeOffset FirstAt, DateTimeOffset LastAt);

/// <summary>
/// R-CLOUD-ERRORS: the serious errors of this program since they were last sent (the PC → its server → QoraHub Cloud), the
/// same error counted, not repeated. Kept in memory only; at most <see cref="MaxKinds"/> kinds wait (the oldest go).
/// </summary>
public sealed partial class ErrorJournal(TimeProvider time)
{
    public const int MaxKinds = 100;
    public const int MaxMessage = 400;
    public const int MaxCategory = 120;
    public const int MaxSource = 40;

    private sealed class Entry(string source, string category, string message, DateTimeOffset at)
    {
        public readonly string Source = source, Category = category, Message = message;
        public int Count, Sent;
        public DateTimeOffset FirstAt = at, LastAt = at;
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>Errors of these categories repeat an error logged by the code that called them (a failed SQL command…).</summary>
    private static readonly string[] Echoes = ["Microsoft.EntityFrameworkCore."];

    /// <summary>
    /// R-CLOUD-ERRORS (1.15.3): the only values of a log line that go into the report. Both hold an error's text or a version
    /// (never a phone, a name or a sum); before, the cloud showed «Shell crashed: {Error}» and «Update {Version} failed».
    /// </summary>
    public static readonly string[] SafeValues = ["Error", "Version"];

    public const int MaxValue = 300;

    /// <summary>One logged error. <paramref name="template"/> is the log's message template ("Backup failed: {Message}");
    /// <paramref name="values"/> = the line's values (only <see cref="SafeValues"/> are used).</summary>
    public void Add(string source, string? category, string template, Exception? exception, IReadOnlyDictionary<string, string?>? values = null)
    {
        category ??= "";
        if (Echoes.Any(e => category.StartsWith(e, StringComparison.Ordinal))) return;
        var message = template.Trim();
        if (values is not null)
            foreach (var name in SafeValues)
                if (values.TryGetValue(name, out var v) && v is not null && message.Contains("{" + name + "}", StringComparison.Ordinal))
                    message = message.Replace("{" + name + "}", Cut(FirstLine(v), MaxValue), StringComparison.Ordinal);
        if (exception is not null)
        {
            var inner = exception;
            while (inner is AggregateException { InnerException: { } i }) inner = i;
            message += $" — {inner.GetType().Name}: {FirstLine(inner.Message)}";
        }
        Merge(new ErrorReport(source, category, Mask(message), 1, time.GetUtcNow(), time.GetUtcNow()));
    }

    /// <summary>A report of another program (a PC's errors at its server; Source = that PC's name).</summary>
    public void Merge(ErrorReport r)
    {
        var (source, category, message) = (Cut(r.Source, MaxSource), Cut(r.Category, MaxCategory), Cut(Mask(r.Message), MaxMessage));
        var key = source + "\n" + category + "\n" + message;
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var e))
            {
                if (_entries.Count >= MaxKinds)
                {
                    var oldest = _entries.MinBy(x => x.Value.LastAt).Key;
                    _entries.Remove(oldest);
                }
                _entries[key] = e = new Entry(source, category, message, r.FirstAt);
            }
            e.Count += Math.Max(1, r.Count);
            if (r.LastAt > e.LastAt) e.LastAt = r.LastAt;
        }
    }

    /// <summary>What has not been sent yet (counts since the last report), newest first.</summary>
    public IReadOnlyList<ErrorReport> Pending(int max = 50)
    {
        lock (_gate)
            return _entries.Values.Where(e => e.Count > e.Sent).OrderByDescending(e => e.LastAt).Take(max)
                .Select(e => new ErrorReport(e.Source, e.Category, e.Message, e.Count - e.Sent, e.FirstAt, e.LastAt)).ToList();
    }

    /// <summary>These went through: they are not sent again (a new occurrence is).</summary>
    public void MarkSent(IEnumerable<ErrorReport> sent)
    {
        lock (_gate)
            foreach (var r in sent)
                if (_entries.TryGetValue(r.Source + "\n" + r.Category + "\n" + r.Message, out var e)) e.Sent += r.Count;
    }

    private static string FirstLine(string s) => s.Split('\n', 2)[0].Trim();

    /// <summary>Numbers of 5+ digits (phones, amounts, card numbers) become "#".</summary>
    public static string Mask(string s) => LongNumber().Replace(s, "#");

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    [GeneratedRegex(@"\d{5,}")]
    private static partial Regex LongNumber();
}
