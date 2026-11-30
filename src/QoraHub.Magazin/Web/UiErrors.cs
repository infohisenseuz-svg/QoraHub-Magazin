using QoraHub.Contracts;
using QoraHub.Magazin.Infrastructure;
using Microsoft.Extensions.Localization;

namespace QoraHub.Magazin.Web;

/// <summary>Turns exceptions into a localized, human-readable message. Technical details go to the log.</summary>
public static class UiErrors
{
    public static string Message(IStringLocalizer l, Exception ex, ILogger? log = null)
    {
        if (ex is DomainException de)
        {
            var text = l["Error." + de.Code, de.Args];
            return text.ResourceNotFound ? l["Error." + ErrorCodes.ValidationFailed] : text;
        }
        // R-UI-QUIET (1.18.1): a page refreshing by its timer while its browser tab is being closed finds its services already gone —
        // nothing broke, nobody sees it; it must not reach the cloud remarks as an «unexpected error»
        if (ex is ObjectDisposedException)
            log?.LogDebug(ex, "UI work stopped: the page is closing");
        else log?.LogError(ex, "Unexpected UI error");
        return l["Error." + ErrorCodes.Internal, System.Diagnostics.Activity.Current?.TraceId.ToString() ?? "-"];
    }
}
