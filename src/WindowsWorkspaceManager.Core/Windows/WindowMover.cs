using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>
/// Places a window at *visual* bounds (docs/architecture/03 rules 1–2):
/// invisible-border compensation on every placement, and the double
/// <c>SetWindowPos</c> dance when the target monitor differs from the
/// window's current monitor (move first so Windows applies the new DPI
/// scaling, then lock the exact rect). <c>NOACTIVATE|NOZORDER</c> keep
/// placement from stealing focus repeatedly during a restore.
/// </summary>
public static class WindowMover
{
    public static bool TryPlaceWindowAtVisualBounds(nint handle, WindowRect visualBounds, string? targetMonitorId)
    {
        if (!WindowQueries.IsWindow(handle)) return false;

        var compensation = BorderCompensation.Zero;
        if (WindowQueries.TryGetWindowRect(handle, out var windowRect)
            && WindowQueries.TryGetExtendedFrameBounds(handle, out var extendedFrame))
        {
            compensation = BorderCompensation.Compute(windowRect, extendedFrame);
        }

        var adjusted = compensation.AdjustForSetWindowPos(visualBounds);
        var hwnd = WindowQueries.ToHwnd(handle);
        var flags = SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER;

        var isCrossMonitor = !string.IsNullOrEmpty(targetMonitorId)
            && !string.Equals(
                Monitors.MonitorQueries.GetMonitorDeviceNameForWindow(handle),
                targetMonitorId,
                StringComparison.OrdinalIgnoreCase);

        if (isCrossMonitor)
        {
            // First: move onto the target monitor (DPI rescales mid-move).
            _ = PInvoke.SetWindowPos(hwnd, default(HWND), adjusted.Left, adjusted.Top, adjusted.Width, adjusted.Height, flags);
        }
        // Second (or only): lock the exact rect.
        return PInvoke.SetWindowPos(hwnd, default(HWND), adjusted.Left, adjusted.Top, adjusted.Width, adjusted.Height, flags).Value != 0;
    }
}
