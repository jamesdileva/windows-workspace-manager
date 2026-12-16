using Windows.Win32;
using System.Buffers.Binary;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Pinning;

/// <summary>How a pinned window is visually marked.</summary>
public enum PinVisualMode
{
    /// <summary>Win11 native border tint(<c>DWMWA_BORDER_COLOR</c>) — zero-lag path.</summary>
    NativeBorder,

    /// <summary>Border-colour API unavailable (Win10 / failure): UI shows a click-through overlay instead.</summary>
    OverlayFallback,
}

/// <summary>
/// Window pinning (always-on-top) + native border highlight.
/// Invariants: own-process windows are never pinnable; a failed
/// <c>SetWindowPos</c> (e.g. UIPI on an elevated target) returns
/// <c>false</c> and leaves state unchanged so the caller can warn once.
/// </summary>
public sealed class PinService
{
    private const int WS_EX_TOPMOST = 0x00000008;
    private static readonly HWND HWND_TOPMOST = new((nint)(-1));
    private static readonly HWND HWND_NOTOPMOST = new((nint)(-2));

    // DWMWA_COLOR_DEFAULT: restore the OS default border colour on unpin.
    private const uint ColorDefault = 0xFFFFFFFF;
    // Amber highlight as COLORREF (0x00BBGGRR): RGB(255,176,0) -> 0x0000B0FF.
    private const uint ColorPinHighlight = 0x0000B0FF;

    private readonly HashSet<nint> _pinned = new();

    /// <summary>(handle, mode) raised after every successful pin — mode tells the UI whether to use the native tint or the fallback overlay.</summary>
    public event Action<nint, PinVisualMode>? VisualModeChanged;

    /// <summary>Raised whenever the pinned set changes (pin/unpin/destroy/cleanup).</summary>
    public event Action? PinnedWindowsChanged;

    public IReadOnlyCollection<nint> PinnedWindows => _pinned.ToArray();

    public bool IsPinned(nint handle) => _pinned.Contains(handle);

    public bool Toggle(nint handle) => IsPinned(handle) ? Unpin(handle) : Pin(handle);

    public bool Pin(nint handle)
    {
        if (!CanPin(handle)) return false;
        var hwnd = new HWND(handle);
        var flags = SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
        if (PInvoke.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, flags).Value == 0)
            return false; // e.g. ACCESS_DENIED from UIPI on an elevated target

        _pinned.Add(handle);
        var mode = TrySetBorderColor(handle, ColorPinHighlight) ? PinVisualMode.NativeBorder : PinVisualMode.OverlayFallback;
        VisualModeChanged?.Invoke(handle, mode);
        PinnedWindowsChanged?.Invoke();
        return true;
    }

    public bool Unpin(nint handle)
    {
        if (!_pinned.Contains(handle)) return false;
        _pinned.Remove(handle);
        if (WindowQueries.IsWindow(handle))
        {
            // Best-effort visuals first, then drop out of the topmost band.
            _ = TrySetBorderColor(handle, ColorDefault);
            var flags = SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
            _ = PInvoke.SetWindowPos(new HWND(handle), HWND_NOTOPMOST, 0, 0, 0, 0, flags);
        }
        PinnedWindowsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Drop pinned handles whose windows no longer exist. Safety net for
    /// transient shell windows whose DESTROY event is missed (e.g. taskbar
    /// flyouts); called before the UI lists pinned windows.
    /// </summary>
    public void PruneDead()
    {
        var dead = _pinned.Where(h => !WindowQueries.IsWindow(h)).ToArray();
        if (dead.Length == 0) return;
        foreach (var handle in dead) _pinned.Remove(handle);
        PinnedWindowsChanged?.Invoke();
    }

    /// <summary>Forget a destroyed window (no Win32 calls — the HWND is gone). Returns true if it was pinned.</summary>
    public bool Forget(nint handle)
    {
        var removed = _pinned.Remove(handle);
        if (removed) PinnedWindowsChanged?.Invoke();
        return removed;
    }

    /// <summary>
    /// Topmost-war guard (R6): if a pinned window lost <c>WS_EX_TOPMOST</c>,
    /// re-assert it. Event-driven (called from tracker events), never a loop.
    /// </summary>
    public void ReassertTopmostIfNeeded(nint handle)
    {
        if (!_pinned.Contains(handle) || !WindowQueries.IsWindow(handle)) return;
        var exStyle = PInvoke.GetWindowLongPtr(new HWND(handle), WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if ((exStyle & WS_EX_TOPMOST) != 0) return;
        var flags = SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
        _ = PInvoke.SetWindowPos(new HWND(handle), HWND_TOPMOST, 0, 0, 0, 0, flags);
    }

    /// <summary>Unpin everything (app exit): borders and Z-order restored for every pinned window.</summary>
    public void UnpinAll()
    {
        foreach (var handle in _pinned.ToArray()) Unpin(handle);
    }

    private bool CanPin(nint handle)
    {
        if (handle == 0 || _pinned.Contains(handle)) return false;
        if (!WindowQueries.IsWindow(handle)) return false;
        if (WindowQueries.GetProcessId(handle) == (uint)Environment.ProcessId) return false; // never pin ourselves
        // Never pin shell surfaces (desktop, taskbar, Start/Search, flyouts):
        // they are not user documents and topmost-ing them is never desired
        // (audit finding: a taskbar flyout was pinned in Sprint 1 testing).
        var info = WindowQueries.GetWindowInfo(handle);
        if (info is not null && Focus.ForegroundClassifier.IsExcluded(info.ClassName, info.Title, isOwnProcess: false))
            return false;
        return true;
    }

    private static bool TrySetBorderColor(nint handle, uint colorRef)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, colorRef);
        var hr = PInvoke.DwmSetWindowAttribute(new HWND(handle), DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, buffer);
        return hr.Value >= 0;
    }
}
