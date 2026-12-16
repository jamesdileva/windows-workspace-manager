using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Tabs;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Tabs;

/// <summary>
/// Virtual tab groups (ADR-0003): membership by HWND, inactive members
/// hidden with ShowWindow(SW_HIDE) — never SetParent. The floating bar is
/// glued above the active member and follows its moves via tracker events.
/// Drag grouping: while Ctrl/Alt is held, window moves arm a 250ms debounce;
/// when movement stops with the modifier released, the dragged window groups
/// with the best-overlapping other window. The timer only ever runs right
/// after real move events (no idle polling).
/// </summary>
public sealed class TabGroupController : IDisposable
{
    private const int TabBarHeight = 34;

    private readonly Action<string> _log;
    private readonly HashSet<TabGroup> _groups = new();
    private readonly Dictionary<nint, TabGroup> _byMember = new();
    private readonly DispatcherTimer _dropDebounce;

    private TabBarWindow? _bar;
    private nint _dragHandle;
    private WindowRect _dragRect;

    public TabGroupController(Action<string> log)
    {
        _log = log;
        _dropDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _dropDebounce.Tick += (_, _) =>
        {
            _dropDebounce.Stop();
            EvaluateDrop();
        };
    }

    // ---- grouping ----------------------------------------------------------

    /// <summary>Group two windows (merging their groups if needed), activating <paramref name="active"/>.</summary>
    public bool GroupWindows(nint active, nint other)
    {
        if (active == 0 || other == 0 || active == other)
        {
            _log($"GroupWindows ignored (same/zero handle: 0x{active:X}, 0x{other:X}).");
            return false;
        }
        if (!IsGroupable(active) || !IsGroupable(other))
        {
            _log($"GroupWindows ignored (not groupable: 0x{active:X}, 0x{other:X}).");
            return false;
        }

        TabGroup group;
        var activeGroup = GroupOf(active);
        var otherGroup = GroupOf(other);
        if (activeGroup is not null && activeGroup == otherGroup)
        {
            ActivateMember(activeGroup, active);
            return true;
        }

        if (activeGroup is not null)
        {
            group = activeGroup;
            Register(other, group);
        }
        else if (otherGroup is not null)
        {
            group = otherGroup;
            Register(active, group);
        }
        else
        {
            group = new TabGroup(other);
            Register(other, group);
            Register(active, group);
            _groups.Add(group);
        }

        if (activeGroup is not null && otherGroup is not null && activeGroup != otherGroup)
        {
            foreach (var member in otherGroup.Members.ToArray())
            {
                if (member != active) Register(member, activeGroup);
            }
            _groups.Remove(otherGroup);
            group = activeGroup;
        }

        var title = WindowQueries.GetWindowInfo(active)?.Title;
        _log($"Grouped '{title}' with {group.Count - 1} other window(s).");
        ActivateMember(group, active);
        return true;
    }

    /// <summary>Remove one window from its group (showing it); dissolves groups of &lt;2.</summary>
    public bool Ungroup(nint handle)
    {
        var group = GroupOf(handle);
        if (group is null) return false;

        group.Remove(handle);
        _byMember.Remove(handle);
        if (WindowQueries.IsWindow(handle)) WindowStyleHelper.ShowWindowActivated(handle);

        if (group.Count < 2)
        {
            Dissolve(group, showRemaining: true);
        }
        else if (group.ActiveHandle == handle)
        {
            ActivateMember(group, group.Members[0]);
        }
        else
        {
            RefreshBar(group);
        }

        _log($"Ungrouped window 0x{handle:X}.");
        return true;
    }

    // ---- tracker callbacks ---------------------------------------------------

    public void OnForegroundChanged(nint hwnd)
    {
        // Our own windows (tab bar, settings, overlays) becoming foreground
        // must not hide the bar — only external focus changes drive it.
        if (WindowQueries.GetProcessId(hwnd) == (uint)Environment.ProcessId) return;

        var group = GroupOf(hwnd);
        if (group is null)
        {
            HideBar();
            return;
        }
        if (group.ActiveHandle == hwnd)
            RefreshBar(group);
        else
            ActivateMember(group, hwnd);
    }

    public void OnLocationChanged(nint hwnd)
    {
        // Drag tracking (modifier held, or already tracking this window).
        // Foreground-only: animated background windows (e.g. desktop pets)
        // move constantly and must never become the drag candidate.
        var isOwn = WindowQueries.GetProcessId(hwnd) == (uint)Environment.ProcessId;
        if (!isOwn && WindowQueries.IsWindow(hwnd)
            && hwnd == WindowQueries.GetForegroundWindowHandle()
            && (_dragHandle == hwnd || InputState.IsControlOrAltDown()))
        {
            if (WindowQueries.TryGetExtendedFrameBounds(hwnd, out var rect)
                || WindowQueries.TryGetWindowRect(hwnd, out rect))
            {
                _dragHandle = hwnd;
                _dragRect = rect;
                _dropDebounce.Stop();
                _dropDebounce.Start();
            }
        }

        // Bar follows the active member.
        var group = GroupOf(hwnd);
        if (group is not null && group.ActiveHandle == hwnd && _bar is not null)
            PositionBar(hwnd);
    }

    public void OnWindowDestroyed(nint hwnd)
    {
        var group = GroupOf(hwnd);
        if (group is null) return;

        var wasActive = group.ActiveHandle == hwnd;
        group.Remove(hwnd);
        _byMember.Remove(hwnd);
        if (_dragHandle == hwnd) _dragHandle = 0;

        if (group.Count < 2)
        {
            Dissolve(group, showRemaining: true);
        }
        else if (wasActive)
        {
            ActivateMember(group, group.Members[0]);
        }
        else
        {
            RefreshBar(group);
        }
    }

    public void Dispose()
    {
        _dropDebounce.Stop();
        foreach (var group in _groups.ToArray()) Dissolve(group, showRemaining: true);
        try { _bar?.Close(); } catch { }
        _bar = null;
    }

    // ---- internals -------------------------------------------------------------

    /// <summary>
    /// A window that can join a tab group: real, visible, titled, and not a
    /// transient system window (IME/tooltip/shadow helpers land in z-order
    /// chains and foreground events but are never user documents).
    /// </summary>
    internal static bool IsGroupable(nint handle)
    {
        if (!WindowQueries.IsWindow(handle) || !WindowQueries.IsWindowVisibleSafe(handle)) return false;
        var info = WindowQueries.GetWindowInfo(handle);
        if (info is null || string.IsNullOrEmpty(info.Title)) return false;
        return info.ClassName.ToLowerInvariant() switch
        {
            "ime" or "msctfime ui" or "tooltips_class32" => false,
            _ => !info.ClassName.Contains("DropShadow", StringComparison.OrdinalIgnoreCase),
        };
    }

    private TabGroup? GroupOf(nint handle)
        => _byMember.TryGetValue(handle, out var group) ? group : null;

    private void Register(nint handle, TabGroup group)
    {
        group.Add(handle);
        _byMember[handle] = group;
    }

    private void Dissolve(TabGroup group, bool showRemaining)
    {
        foreach (var member in group.Members.ToArray())
        {
            _byMember.Remove(member);
            if (showRemaining && WindowQueries.IsWindow(member))
                WindowStyleHelper.ShowWindowActivated(member);
        }
        _groups.Remove(group);
        if (_groups.Count == 0) HideBar();
    }

    private void ActivateMember(TabGroup group, nint handle)
    {
        foreach (var member in group.Members)
        {
            if (member == handle || !WindowQueries.IsWindow(member)) continue;
            WindowStyleHelper.HideWindow(member);
        }
        group.ActiveHandle = handle;
        if (WindowQueries.IsWindow(handle)) WindowStyleHelper.ShowWindowActivated(handle);
        RefreshBar(group);
    }

    private void RefreshBar(TabGroup group)
    {
        var items = group.Members
            .Where(WindowQueries.IsWindow)
            .Select(h => new TabBarItem(
                h,
                WindowQueries.GetWindowInfo(h)?.Title ?? "Window",
                h == group.ActiveHandle))
            .ToArray();
        if (items.Length < 2)
        {
            HideBar();
            return;
        }

        _bar ??= new TabBarWindow();
        _bar.TabSelected -= OnTabSelected;
        _bar.TabCloseRequested -= OnTabCloseRequested;
        _bar.TabSelected += OnTabSelected;
        _bar.TabCloseRequested += OnTabCloseRequested;
        _bar.RefreshTabs(items);
        PositionBar(group.ActiveHandle);
        _bar.ShowBar();
    }

    private void OnTabSelected(nint handle)
    {
        var group = GroupOf(handle);
        if (group is not null) ActivateMember(group, handle);
    }

    private void OnTabCloseRequested(nint handle) => Ungroup(handle);

    private void PositionBar(nint activeHandle)
    {
        if (_bar is null) return;
        if (!WindowQueries.TryGetExtendedFrameBounds(activeHandle, out var bounds))
        {
            if (!WindowQueries.TryGetWindowRect(activeHandle, out bounds)) return;
        }
        var top = bounds.Top >= TabBarHeight ? bounds.Top - TabBarHeight : bounds.Top;
        var width = Math.Max(bounds.Width, 220);
        _bar.MoveTo(new WindowRect(bounds.Left, top, bounds.Left + width, top + TabBarHeight));
    }

    private void HideBar() => _bar?.HideBar();

    private void EvaluateDrop()
    {
        var dragged = _dragHandle;
        _dragHandle = 0;
        if (dragged == 0 || InputState.IsControlOrAltDown())
        {
            _log($"Drag evaluate skipped (handle=0x{dragged:X}, modifierDown={InputState.IsControlOrAltDown()}).");
            return;
        }
        if (!WindowQueries.IsWindow(dragged)) return;
        _log($"Drag evaluate for 0x{dragged:X} at {_dragRect}.");

        // Topmost candidate in z-order wins (enumeration order): that is the
        // window the user visually dropped onto. Largest-overlap would pick
        // windows hidden behind the real target.
        WindowInfo? best = null;
        foreach (var candidate in WindowEnumerator.EnumerateTopLevelWindows())
        {
            if (candidate.Handle == dragged || !IsGroupable(candidate.Handle)) continue;
            if (!WindowQueries.TryGetExtendedFrameBounds(candidate.Handle, out var targetRect)
                && !WindowQueries.TryGetWindowRect(candidate.Handle, out targetRect)) continue;
            if (!DropOverlap.ShouldGroupOnDrop(_dragRect, targetRect)) continue;
            best = candidate;
            break;
        }

        if (best is not null)
        {
            _log($"Drag-group: dropped onto '{best.Title}'.");
            GroupWindows(dragged, best.Handle);
        }
        else
        {
            _log("Drag evaluate: no groupable overlap target found.");
        }
    }
}
