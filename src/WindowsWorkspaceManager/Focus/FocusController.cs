using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Monitors;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Focus;

/// <summary>
/// Focus Mode state machine + overlay orchestration (decisions in Core,
/// windows here). All entry points arrive on the UI thread (tracker events,
/// hotkeys, tray/settings), so fades resume on the UI thread via Task.Delay.
/// A monotonically increasing generation invalidates stale fades when the
/// foreground changes rapidly.
/// </summary>
public sealed class FocusController : IDisposable
{
    private const int FadeSteps = 8;
    private const int FadeStepMs = 15; // ~120ms total

    private readonly Action<string> _log;
    private readonly Dictionary<string, DimOverlay> _monitorOverlays = new();
    private DimOverlay? _spotlight;
    private int _generation;
    private nint _lastForeground;
    private nint _activeRoot;
    private bool _suspended;

    public FocusController(Action<string> log)
    {
        _log = log;
    }

    public bool Enabled { get; private set; }

    public FocusScope Scope { get; private set; } = FocusScope.Spotlight;

    /// <summary>Overlay alpha 0-255 (≈51–204 for the 20–80% slider range).</summary>
    public byte OpacityAlpha { get; private set; } = 128;

    /// <summary>Raised on toggle/scope/opacity changes with a human status line.</summary>
    public event Action<string>? StateChanged;

    public void Toggle() => SetEnabled(!Enabled);

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        if (!enabled)
        {
            _generation++;
            FadeAllTo(0, _generation);
        }
        else
        {
            _log($"Focus Mode ON ({DescribeScope()}).");
            ReapplyLast();
        }
        StateChanged?.Invoke(Describe());
    }

    public void SetScope(FocusScope scope)
    {
        if (Scope == scope) return;
        Scope = scope;
        _log($"Focus scope set to {DescribeScope()}.");
        if (Enabled) ReapplyLast();
        StateChanged?.Invoke(Describe());
    }

    public void SetOpacityPercent(double percent)
    {
        var clamped = Math.Clamp(percent, 20, 80);
        OpacityAlpha = (byte)Math.Round(clamped * 255.0 / 100.0);
        if (Enabled) ReapplyLast();
        StateChanged?.Invoke(Describe());
    }

    public void OnForegroundChanged(nint hwnd)
    {
        _lastForeground = hwnd;
        if (!Enabled) return;

        var info = WindowQueries.GetWindowInfo(hwnd);
        if (info is null)
        {
            Suspend();
            return;
        }

        var isOwn = info.ProcessId == (uint)Environment.ProcessId;
        if (ForegroundClassifier.IsExcluded(info.ClassName, info.Title, isOwn))
        {
            if (!_suspended) _log($"Focus dimming suspended for shell/own window '{info.ClassName}'.");
            Suspend();
            return;
        }
        _suspended = false;

        var root = WindowQueries.GetRootOwner(hwnd);
        _activeRoot = root;
        var generation = ++_generation;
        if (Scope == FocusScope.Spotlight)
            ApplySpotlight(root, generation);
        else
            ApplyPerMonitor(hwnd, generation);
    }

    public void OnWindowDestroyed(nint hwnd)
    {
        if (hwnd == _lastForeground || hwnd == _activeRoot)
        {
            _generation++;
            HideAllInstant();
        }
    }

    public void Dispose()
    {
        _generation++;
        if (_spotlight is not null)
        {
            CloseOverlay(_spotlight);
            _spotlight = null;
        }
        foreach (var overlay in _monitorOverlays.Values.ToArray()) CloseOverlay(overlay);
        _monitorOverlays.Clear();
    }

    // ---- scope application -------------------------------------------------

    private void ApplySpotlight(nint rootOwner, int generation)
    {
        var overlay = EnsureSpotlight();
        var monitors = MonitorQueries.All();
        var virtualScreen = FocusGeometry.VirtualScreenBounds(monitors.Select(m => m.Bounds));
        if (virtualScreen.Width <= 0 || virtualScreen.Height <= 0) return;

        if (overlay.Bounds != virtualScreen)
        {
            overlay.Bounds = virtualScreen;
            overlay.Window.MoveTo(virtualScreen);
        }
        overlay.Window.ShowNoActivate();
        // Z-order sandwich: directly behind the active root owner, so the
        // active window and all its owned popups/menus stay above the dim.
        WindowStyleHelper.PlaceBehindWindow(overlay.Window.Handle, rootOwner);
        _ = FadeAsync(overlay, OpacityAlpha, generation);

        foreach (var monitorOverlay in _monitorOverlays.Values)
            _ = FadeAsync(monitorOverlay, 0, generation);
    }

    private void ApplyPerMonitor(nint foregroundHwnd, int generation)
    {
        var monitors = MonitorQueries.All();
        if (monitors.Count == 0) return;

        // Close overlays for monitors that no longer exist.
        foreach (var stale in _monitorOverlays.Keys.Except(monitors.Select(m => m.DeviceName)).ToArray())
        {
            CloseOverlay(_monitorOverlays[stale]);
            _monitorOverlays.Remove(stale);
        }

        var activeDevice = MonitorQueries.GetMonitorDeviceNameForWindow(foregroundHwnd);
        var toDim = FocusGeometry.MonitorsToDim(monitors, activeDevice)
            .Select(m => m.DeviceName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var monitor in monitors)
        {
            var overlay = GetOrCreateMonitorOverlay(monitor);
            if (toDim.Contains(monitor.DeviceName))
            {
                if (overlay.Bounds != monitor.Bounds)
                {
                    overlay.Bounds = monitor.Bounds;
                    overlay.Window.MoveTo(monitor.Bounds);
                }
                overlay.Window.ShowNoActivate();
                _ = FadeAsync(overlay, OpacityAlpha, generation);
            }
            else
            {
                _ = FadeAsync(overlay, 0, generation);
            }
        }

        if (_spotlight is not null) _ = FadeAsync(_spotlight, 0, generation);
    }

    // ---- overlays ----------------------------------------------------------

    private sealed class DimOverlay
    {
        public DimOverlay(DimOverlayWindow window) => Window = window;

        public DimOverlayWindow Window { get; }

        public byte Alpha => Window.Alpha;

        public WindowRect Bounds { get; set; }
    }

    private DimOverlay EnsureSpotlight()
        => _spotlight ??= new DimOverlay(new DimOverlayWindow(alwaysOnTop: false));

    private DimOverlay GetOrCreateMonitorOverlay(MonitorInfo monitor)
    {
        if (!_monitorOverlays.TryGetValue(monitor.DeviceName, out var overlay))
        {
            overlay = new DimOverlay(new DimOverlayWindow(alwaysOnTop: true));
            _monitorOverlays[monitor.DeviceName] = overlay;
        }
        return overlay;
    }

    private static void CloseOverlay(DimOverlay overlay)
    {
        try { overlay.Window.Hide(); } catch { }
        try { overlay.Window.Close(); } catch { }
    }

    private async Task FadeAsync(DimOverlay overlay, byte target, int generation)
    {
        try
        {
            foreach (var alpha in FocusGeometry.FadeAlphaSteps(overlay.Alpha, target, FadeSteps))
            {
                if (generation != _generation) return;
                overlay.Window.TrySetAlpha(alpha);
                await Task.Delay(FadeStepMs);
            }
            if (target == 0 && generation == _generation) overlay.Window.Hide();
        }
        catch (Exception ex)
        {
            _log($"Focus fade failed: {ex.Message}");
        }
    }

    private void FadeAllTo(byte target, int generation)
    {
        if (_spotlight is not null) _ = FadeAsync(_spotlight, target, generation);
        foreach (var overlay in _monitorOverlays.Values) _ = FadeAsync(overlay, target, generation);
    }

    private void Suspend()
    {
        _suspended = true;
        _generation++;
        FadeAllTo(0, _generation);
    }

    private void HideAllInstant()
    {
        if (_spotlight is not null) { _spotlight.Window.TrySetAlpha(0); _spotlight.Window.Hide(); }
        foreach (var overlay in _monitorOverlays.Values)
        {
            overlay.Window.TrySetAlpha(0);
            overlay.Window.Hide();
        }
    }

    private void ReapplyLast()
    {
        if (_lastForeground != 0) OnForegroundChanged(_lastForeground);
    }

    private string DescribeScope() => Scope == FocusScope.Spotlight ? "Spotlight" : "Per-monitor";

    private string Describe()
        => Enabled
            ? $"Focus Mode on — {DescribeScope()}, dim {OpacityAlpha * 100 / 255}% (Ctrl+Alt+F toggles)"
            : "Focus Mode off (Ctrl+Alt+F)";
}
