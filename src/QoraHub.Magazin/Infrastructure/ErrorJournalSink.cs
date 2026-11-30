using QoraHub.Contracts;
using Serilog.Core;
using Serilog.Events;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>R-CLOUD-ERRORS (0.37): the server's own Error / Fatal log lines go to the <see cref="ErrorJournal"/> (sent with the cloud sync).</summary>
public sealed class ErrorJournalSink(ErrorJournal journal, string source) : ILogEventSink
{
    public void Emit(LogEvent e)
    {
        if (e.Level < LogEventLevel.Error) return;
        var category = e.Properties.TryGetValue("SourceContext", out var v) && v is ScalarValue { Value: string s } ? s : null;
        journal.Add(source, category, e.MessageTemplate.Text, e.Exception, QoraHub.Contracts.ErrorJournal.SafeValues.Where(e.Properties.ContainsKey)
            .ToDictionary(n => n, n => e.Properties[n] is Serilog.Events.ScalarValue { Value: var x } ? x?.ToString() : e.Properties[n].ToString()));
    }
}
