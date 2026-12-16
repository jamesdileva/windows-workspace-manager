using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>
/// Window-style helpers for windows owned by the *app shell* (pin-indicator
/// fallback overlay). Feature services use their own tracked wrappers; this
/// exists so the UI layer never needs raw Win32 of its own.
/// </summary>
public static class WindowStyleHelper
{
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    /// <summary>Make a window click-through, non-activating, and invisible to Alt-Tab/taskbar.</summary>
    public static void MakeClickThroughOverlay(nint handle)
    {
        if (handle == 0) return;
        var hwnd = new HWND(handle);
        var exStyle = PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var overlay = exStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        _ = PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, overlay);
    }

    /// <summary>Set layered alpha (0=transparent … 255=opaque) after <see cref="MakeClickThroughOverlay"/>.</summary>
    public static bool TrySetLayeredAlpha(nint handle, byte alpha)
    {
        if (handle == 0) return false;
        return PInvoke.SetLayeredWindowAttributes(new HWND(handle), new COLORREF(0), alpha, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA).Value != 0;
    }

    /// <summary>
    /// Place <paramref name="handle"/> directly behind <paramref name="belowWindow"/>
    /// in Z-order without moving/resizing/activating — the spotlight sandwich
    /// (docs/architecture/03): everything under the overlay dims, the window
    /// above it (and its owned popups) stay fully lit.
    /// </summary>
    public static bool PlaceBehindWindow(nint handle, nint belowWindow)
    {
        if (handle == 0 || belowWindow == 0) return false;
        var flags = SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
        return PInvoke.SetWindowPos(new HWND(handle), new HWND(belowWindow), 0, 0, 0, 0, flags).Value != 0;
    }

    /// <summary>Hide a window without destroying it (tab-group inactive members).</summary>
    public static bool HideWindow(nint handle)
    {
        if (handle == 0) return false;
        return PInvoke.ShowWindow(new HWND(handle), SHOW_WINDOW_CMD.SW_HIDE).Value != 0;
    }

    /// <summary>Show a window and activate it (tab-group active member, ADR-0003 virtual tabs).</summary>
    public static bool ShowWindowActivated(nint handle)
    {
        if (handle == 0) return false;
        return PInvoke.ShowWindow(new HWND(handle), SHOW_WINDOW_CMD.SW_SHOW).Value != 0;
    }

    /// <summary>Restore a maximized/minimized window to its normal rect (roll-up prep).</summary>
    public static bool RestoreWindow(nint handle)
    {
        if (handle == 0) return false;
        return PInvoke.ShowWindow(new HWND(handle), SHOW_WINDOW_CMD.SW_RESTORE).Value != 0;
    }

    /// <summary>Position/size a window at visual (<c>DWMWA_EXTENDED_FRAME_BOUNDS</c>) coordinates.</summary>
    public static bool SetWindowVisualBounds(nint handle, WindowRect visualBounds)
    {
        var flags = SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW;
        return PInvoke.SetWindowPos(new HWND(handle), HWND.Null, visualBounds.Left, visualBounds.Top, visualBounds.Width, visualBounds.Height, flags).Value != 0;
    }
}
