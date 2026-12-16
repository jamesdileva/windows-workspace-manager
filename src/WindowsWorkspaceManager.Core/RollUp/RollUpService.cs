using WindowsWorkspaceManager.Core.Monitors;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.RollUp;

/// <summary>
/// Window shade (roll-up) + hover peek state. Rolling resizes a window to
/// DPI-scaled title-bar height via the border-compensated mover, remembering
/// its full rect; dragging a rolled window keeps the remembered rect in sync
/// (position/width follow, height stays rolled). Apps may clamp the target
/// to their minimum height (synchronously, or asynchronously like Firefox/
/// Gecko settling after placement) — any settled height below the original
/// still counts as rolled; only manual growth *past* the original height is
/// treated as an explicit unroll. Peek temporarily expands to the remembered
/// rect while hovered. All placement goes through <see cref="WindowMover"/>
/// (flush, DPI-safe, NOACTIVATE).
/// </summary>
public sealed class RollUpService
{
    private sealed class RolledState
    {
        public required WindowRect Original { get; set; }

        public required int RolledHeight { get; set; }
    }

    private readonly Dictionary<nint, RolledState> _rolled = new();
    private readonly HashSet<nint> _peeked = new();

    public int RolledCount => _rolled.Count;

    public bool IsRolled(nint handle) => _rolled.ContainsKey(handle);

    public bool IsPeeked(nint handle) => _peeked.Contains(handle);

    /// <summary>Toggle roll-up. Returns true when the toggle operation succeeded.</summary>
    public bool Toggle(nint handle) => IsRolled(handle) ? Unroll(handle) : Roll(handle);

    public bool Roll(nint handle)
    {
        if (!CanRoll(handle)) return false;

        if (WindowQueries.IsZoomed(handle))
        {
            WindowStyleHelper.RestoreWindow(handle);
        }

        if (!TryGetVisualBounds(handle, out var bounds)) return false;
        var rolledHeight = TitleBarHeightForDpi(WindowQueries.GetDpiForWindow(handle));
        if (bounds.Height <= rolledHeight + 4) return false; // already title-bar sized

        var state = new RolledState { Original = bounds, RolledHeight = rolledHeight };
        _rolled[handle] = state;
        var rolledRect = new WindowRect(bounds.Left, bounds.Top, bounds.Right, bounds.Top + rolledHeight);
        if (!Place(handle, rolledRect))
        {
            _rolled.Remove(handle);
            return false;
        }
        // Many apps (Explorer, Electron/VS Code) enforce a minimum height
        // well above the title-bar target and clamp the resize. Remember
        // the ACTUAL rolled height, or Sync would read the clamp as a
        // manual resize and forget the state — making unroll impossible.
        // (Firefox/Gecko settles asynchronously after this read; Sync then
        // learns the settled height — see SyncFromLocationChange.)
        if (TryGetVisualBounds(handle, out var afterRoll))
            state.RolledHeight = afterRoll.Height;
        return true;
    }

    public bool Unroll(nint handle)
    {
        if (!_rolled.Remove(handle, out var state)) return false;
        _peeked.Remove(handle);
        return Place(handle, state.Original);
    }

    /// <summary>Temporarily expand a rolled window to its remembered rect (peek).</summary>
    public bool TryPeekExpand(nint handle)
    {
        if (!_rolled.TryGetValue(handle, out var state) || _peeked.Contains(handle)) return false;
        // Flag peeked BEFORE placing: the location-change event for this
        // placement can be dispatched before Place returns, and Sync must
        // not read the full-height peek as a manual unroll.
        _peeked.Add(handle);
        if (!Place(handle, state.Original))
        {
            _peeked.Remove(handle);
            return false;
        }
        return true;
    }

    /// <summary>Collapse a peeked window back to title-bar height at its current position.</summary>
    public bool TryPeekCollapse(nint handle)
    {
        if (!_rolled.TryGetValue(handle, out var state) || !_peeked.Remove(handle)) return false;
        if (!TryGetVisualBounds(handle, out var current)) return true; // gone: state already cleaned by Forget paths
        var rolledRect = new WindowRect(current.Left, current.Top, current.Right, current.Top + state.RolledHeight);
        return Place(handle, rolledRect);
    }

    /// <summary>
    /// Keep remembered rects truthful when the user drags/resizes a rolled
    /// (or peeked) window. A manual resize away from rolled height unrolls.
    /// </summary>
    public void SyncFromLocationChange(nint handle)
    {
        if (!_rolled.TryGetValue(handle, out var state)) return;
        if (!TryGetVisualBounds(handle, out var current)) return;

        var isPeeked = _peeked.Contains(handle);
        if (isPeeked || !IsManualUnroll(current.Height, state.Original.Height))
        {
            // Still rolled: an app may settle at a clamped/async height
            // below the original after placement (Firefox: 653 -> 121 a
            // beat after the resize). Learn that settled height; never
            // let it overwrite the remembered original (losing it is what
            // shrank unrolled windows).
            if (!isPeeked) state.RolledHeight = current.Height;
            state.Original = SyncedOriginalRect(state.Original, current);
            return;
        }

        _rolled.Remove(handle); // manually grown past original = explicit unroll
    }

    public void Forget(nint handle)
    {
        _rolled.Remove(handle);
        _peeked.Remove(handle);
    }

    /// <summary>Expand every rolled window back to its remembered rect (app exit).</summary>
    public void RestoreAll()
    {
        foreach (var handle in _rolled.Keys.ToArray()) Unroll(handle);
        _peeked.Clear();
    }

    /// <summary>First rolled/peeked window whose visual bounds contain the point, or 0.</summary>
    public nint GetRolledHandleAt(int x, int y)
    {
        foreach (var handle in _rolled.Keys)
        {
            if (WindowQueries.IsWindow(handle)
                && TryGetVisualBounds(handle, out var bounds)
                && ContainsPoint(bounds, x, y))
            {
                return handle;
            }
        }
        return 0;
    }

    // ---- pure helpers (unit-tested) ----------------------------------------

    /// <summary>Title-bar height in px for a window DPI (32px @96dpi + borders, clamped 24–80).</summary>
    public static int TitleBarHeightForDpi(uint dpi)
    {
        if (dpi == 0) dpi = 96;
        return Math.Clamp((int)Math.Round(32.0 * dpi / 96.0) + 2, 24, 80);
    }

    /// <summary>
    /// Remembered rect after the rolled window moved: position and width
    /// follow the current rect, height is preserved from the original
    /// (shifting Top without Bottom would shrink the window on unroll).
    /// </summary>
    public static WindowRect SyncedOriginalRect(WindowRect original, WindowRect current)
        => new(current.Left, current.Top, current.Right, current.Top + original.Height);

    /// <summary>
    /// True when a location change means the user manually grew a rolled
    /// window past its remembered original height (forget its state; the
    /// next toggle rolls from the new size). Every height at or below the
    /// original keeps the state: the requested title-bar height, a
    /// min-height clamp (Explorer/VS Code), an async settle below the
    /// original (Firefox/Gecko), a peek expansion at the original height,
    /// or a manual resize to an intermediate height (the toggle then
    /// restores the original). Location-change events carry no origin, so
    /// "below original" must be treated as still-rolled — mistaking an
    /// app's own settle for a manual resize loses the original rect.
    /// </summary>
    public static bool IsManualUnroll(int currentHeight, int originalHeight)
        => currentHeight > originalHeight;

    public static bool ContainsPoint(WindowRect rect, int x, int y)
        => x >= rect.Left && x < rect.Right && y >= rect.Top && y < rect.Bottom;

    // ---- internals -----------------------------------------------------------

    private static bool CanRoll(nint handle)
    {
        if (handle == 0 || !WindowQueries.IsWindow(handle)) return false;
        if (!WindowQueries.IsWindowVisibleSafe(handle)) return false;
        if (WindowQueries.IsIconic(handle)) return false;
        if (WindowQueries.GetProcessId(handle) == (uint)Environment.ProcessId) return false;
        return true;
    }

    private static bool TryGetVisualBounds(nint handle, out WindowRect bounds)
        => WindowQueries.TryGetExtendedFrameBounds(handle, out bounds)
           || WindowQueries.TryGetWindowRect(handle, out bounds);

    private static bool Place(nint handle, WindowRect visualRect)
        => WindowMover.TryPlaceWindowAtVisualBounds(
            handle, visualRect, MonitorQueries.GetMonitorDeviceNameForWindow(handle));
}
