using QoraHub.Magazin.Modules.Shifts;

namespace QoraHub.Magazin.Components.Shared;

/// <summary>
/// R-SIMPLE-3 (0.94): a money action pressed while no shift is open asks to open the shift right there
/// (window «Откройте смену») and then goes on, instead of failing at the end with «Смена не открыта».
/// One per browser tab (circuit): the top bar, the pages and the window share it, so «shift opened» reaches all of them at once (R-SIMPLE-5).
/// </summary>
public sealed class ShiftGate(ShiftService shifts)
{
    private TaskCompletionSource<bool>? _ask;

    /// <summary>A shift was opened or closed in this tab: the top bar and the banners reload.</summary>
    public event Action? Changed;

    /// <summary>The window «Откройте смену» must be shown or hidden (raised for <see cref="ShiftGateModal"/>).</summary>
    public event Action? AskChanged;

    public bool Asking => _ask is not null;

    /// <summary>true = a shift is open (it was, or the admin opened it in the window); false = the admin closed the window.</summary>
    public async Task<bool> EnsureOpenAsync()
    {
        if (await shifts.GetOpenAsync() is not null) return true;
        if (AskChanged is null) return true; // no window on this screen: the server answers «Смена не открыта» as before
        _ask ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ask = _ask;
        AskChanged.Invoke();
        return await ask.Task;
    }

    /// <summary>Called by the shift banner after a shift is opened (in the window or on a page).</summary>
    public void NotifyOpened()
    {
        Finish(true);
        Changed?.Invoke();
    }

    /// <summary>Called after a shift is closed on «Касса».</summary>
    public void NotifyClosed() => Changed?.Invoke();

    /// <summary>R-CASH-17-9 (1.7): show the window «Открыть смену» / «Закрыть смену» (it lives in the top bar, on every page).</summary>
    public event Action? WindowRequested;

    public void ShowWindow() => WindowRequested?.Invoke();

    public void Cancel() => Finish(false);

    private void Finish(bool opened)
    {
        var ask = _ask;
        if (ask is null) return;
        _ask = null;
        AskChanged?.Invoke();
        ask.TrySetResult(opened);
    }
}
