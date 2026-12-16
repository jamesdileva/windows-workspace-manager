using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Hotkeys;
using WindowsWorkspaceManager.Core.Pinning;
using WindowsWorkspaceManager.Core.Windows;
using WindowsWorkspaceManager.Focus;
using WindowsWorkspaceManager.Tray;

namespace WindowsWorkspaceManager;

/// <summary>
/// Tray-daemon composition root (Sprint 1): owns the hidden Settings window
/// (hotkey host), tray icon, Core services, and all cleanup paths. The
/// process must never show a main window at startup and must leave every
/// pinned/ghosted window exactly as it found it on exit.
/// </summary>
public partial class App : Application
{
    private const int HotkeyIdTogglePin = 1;
    private const int HotkeyIdToggleGhost = 2;
    private const int HotkeyIdToggleFocus = 3;

    private Mutex? _mutex;
    private SettingsWindow? _settings;
    private TrayIconHost? _tray;
    private HotkeyMessageHook? _hotkeyHook;
    private HotkeyService? _hotkeys;
    private WindowTracker? _tracker;
    private FocusController? _focus;

    private readonly PinService _pins = new();
    private readonly GhostService _ghosts = new();
    private readonly Dictionary<nint, PinVisualMode> _visualModes = new();
    private readonly Dictionary<nint, PinOverlayWindow> _overlays = new();
    private nint _lastExternalForeground;
    private bool _exiting;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            FileLogger.Error("Unhandled UI exception", e.Exception);
            e.Handled = true; // a tray daemon stays alive; the log has the detail
        };
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        FileLogger.Initialize();
        FileLogger.Info($"Windows Workspace Manager starting (pid {Environment.ProcessId}).");

        _mutex = new Mutex(initiallyOwned: true, @"Local\WindowsWorkspaceManager.Singleton", out var createdNew);
        if (!createdNew)
        {
            FileLogger.Info("Another instance is already running; exiting.");
            Exit();
            return;
        }

        _settings = new SettingsWindow();
        // HWND exists after construction; Activate+Hide once guarantees it,
        // and gives RegisterHotKey a real host window on this (UI) thread.
        nint hostHandle = _settings.Handle;
        if (hostHandle == 0)
        {
            _settings.Activate();
            hostHandle = _settings.Handle;
            _settings.HideWindow();
        }
        FileLogger.Info($"Settings host HWND=0x{hostHandle:X}.");

        _tray = new TrayIconHost();
        _tray.SettingsRequested += () => _settings?.ShowWindow();
        _tray.PinForegroundRequested += () => TogglePin(WindowQueries.GetForegroundWindowHandle());
        _tray.GhostForegroundRequested += () => ToggleGhost(WindowQueries.GetForegroundWindowHandle());
        _tray.FocusToggleRequested += () => _focus?.Toggle();
        _tray.ExitRequested += ExitApp;

        _settings.PinForegroundRequested += () => TogglePin(_lastExternalForeground);
        _settings.GhostForegroundRequested += () => ToggleGhost(_lastExternalForeground);
        _settings.FocusToggleRequested += () => _focus?.Toggle();
        _settings.FocusScopeRequested += () => _focus?.SetScope(_focus.Scope == FocusScope.Spotlight ? FocusScope.PerMonitor : FocusScope.Spotlight);
        _settings.OpacityChangedRequested += pct => _focus?.SetOpacityPercent(pct);
        _settings.ExitRequested += ExitApp;

        _hotkeyHook = new HotkeyMessageHook(hostHandle);
        _hotkeyHook.HotkeyPressed += id =>
        {
            if (id == HotkeyIdTogglePin) TogglePin(WindowQueries.GetForegroundWindowHandle());
            else if (id == HotkeyIdToggleGhost) ToggleGhost(WindowQueries.GetForegroundWindowHandle());
            else if (id == HotkeyIdToggleFocus) _focus?.Toggle();
        };
        _hotkeyHook.Install();

        _hotkeys = new HotkeyService(hostHandle);
        RegisterHotkeyOrWarn("Ctrl+Alt+T", HotkeyIdTogglePin);
        RegisterHotkeyOrWarn("Ctrl+Alt+G", HotkeyIdToggleGhost);
        RegisterHotkeyOrWarn("Ctrl+Alt+F", HotkeyIdToggleFocus);

        _focus = new FocusController(message => FileLogger.Info(message));
        _focus.StateChanged += message =>
        {
            FileLogger.Info(message);
            _settings.SetStatus(message);
            _settings.SetFocusUi(_focus.Enabled, _focus.Scope, _focus.OpacityAlpha);
            _tray.SetFocusChecked(_focus.Enabled);
        };

        _pins.VisualModeChanged += OnVisualModeChanged;
        _pins.PinnedWindowsChanged += RefreshSettingsList;
        _tracker = new WindowTracker();
        _tracker.ForegroundChanged += hwnd =>
        {
            _pins.ReassertTopmostIfNeeded(hwnd);
            if (WindowQueries.GetProcessId(hwnd) != (uint)Environment.ProcessId)
                _lastExternalForeground = hwnd;
            _focus?.OnForegroundChanged(hwnd);
        };
        _tracker.WindowDestroyed += hwnd =>
        {
            _ghosts.Restore(hwnd); // forgets ghost state for dead windows too
            _pins.Forget(hwnd);
            _visualModes.Remove(hwnd);
            CloseOverlay(hwnd);
            _focus?.OnWindowDestroyed(hwnd);
        };
        _tracker.WindowLocationChanged += hwnd =>
        {
            if (_visualModes.TryGetValue(hwnd, out var mode) && mode == PinVisualMode.OverlayFallback
                && _overlays.TryGetValue(hwnd, out var overlay)
                && WindowQueries.TryGetExtendedFrameBounds(hwnd, out var bounds))
            {
                overlay.MoveTo(bounds);
            }
        };
        _tracker.Start();
        RefreshSettingsList();
        _settings.SetStatus("Running in the tray. Focus a window and press Ctrl+Alt+T to pin it.");
        FileLogger.Info("Daemon ready (tray, hotkeys, tracker).");
    }

    private void RegisterHotkeyOrWarn(string chordText, int expectedId)
    {
        var chord = HotkeyChord.Parse(chordText);
        if (_hotkeys!.TryRegister(expectedId, chord))
        {
            FileLogger.Info($"Registered hotkey {chord.Display} (id {expectedId}).");
        }
        else
        {
            FileLogger.Warn($"Could not register hotkey {chord.Display} — likely already in use by another app.");
            _settings?.SetStatus($"⚠ Hotkey {chord.Display} is already in use by another app — pin/ghost still available from the tray menu.");
            _tray?.ShowBalloon("Hotkey unavailable", $"{chord.Display} is already registered by another app.");
        }
    }

    private void TogglePin(nint handle)
    {
        if (handle == 0 || !WindowQueries.IsWindow(handle))
        {
            FileLogger.Info("Pin toggle ignored: no foreground window.");
            return;
        }

        if (_pins.IsPinned(handle))
        {
            _ghosts.Restore(handle);
            _visualModes.Remove(handle);
            CloseOverlay(handle);
            _pins.Unpin(handle);
            FileLogger.Info($"Unpinned 0x{handle:X}.");
            _settings?.SetStatus("Unpinned.");
        }
        else if (_pins.Pin(handle))
        {
            var info = WindowQueries.GetWindowInfo(handle);
            FileLogger.Info($"Pinned 0x{handle:X} '{info?.Title}' mode={_visualModes.GetValueOrDefault(handle)} ghosted={_ghosts.IsGhosted(handle)}.");
            _settings?.SetStatus($"Pinned: {info?.Title}");
        }
        else
        {
            // UIPI (elevated target), own window, or invalid HWND.
            FileLogger.Warn($"Pin failed for 0x{handle:X} (elevated window or no permission?).");
            _settings?.SetStatus("Couldn't pin that window — elevated (admin) windows can't be moved by a non-elevated app.");
            _tray?.ShowBalloon("Couldn't pin", "That window may be running as administrator.");
        }
    }

    private void ToggleGhost(nint handle)
    {
        if (handle == 0 || !WindowQueries.IsWindow(handle))
        {
            FileLogger.Info("Ghost toggle ignored: no foreground window.");
            return;
        }

        if (!_pins.IsPinned(handle) && !_pins.Pin(handle))
        {
            FileLogger.Warn($"Ghost: could not pin 0x{handle:X} first; aborting ghost.");
            _settings?.SetStatus("Couldn't ghost that window (see pin warning).");
            return;
        }

        var ghosted = _ghosts.Toggle(handle);
        var info = WindowQueries.GetWindowInfo(handle);
        FileLogger.Info($"Ghost toggle 0x{handle:X} '{info?.Title}' -> ghosted={ghosted}.");
        _settings?.SetStatus(ghosted ? $"Ghost on: {info?.Title} (clicks pass through)" : $"Ghost off: {info?.Title}");
    }

    private void OnVisualModeChanged(nint handle, PinVisualMode mode)
    {
        _visualModes[handle] = mode;
        if (mode == PinVisualMode.OverlayFallback
            && WindowQueries.TryGetExtendedFrameBounds(handle, out var bounds))
        {
            CloseOverlay(handle);
            _overlays[handle] = new PinOverlayWindow(bounds);
            FileLogger.Info($"Pin visual fallback overlay shown for 0x{handle:X} (native border tint unavailable).");
        }
        else
        {
            CloseOverlay(handle);
        }
    }

    private void CloseOverlay(nint handle)
    {
        if (_overlays.Remove(handle, out var overlay))
        {
            try { overlay.Close(); } catch { /* already gone */ }
        }
    }

    private void RefreshSettingsList()
    {
        _pins.PruneDead();
        if (_settings is null) return;
        var items = _pins.PinnedWindows
            .Select(h =>
            {
                var info = WindowQueries.GetWindowInfo(h);
                var ghost = _ghosts.IsGhosted(h) ? " · ghost" : string.Empty;
                return info is null ? $"0x{h:X}" : $"{info.Title} — {Path.GetFileName(info.ProcessImagePath)}{ghost}";
            })
            .ToArray();
        _settings.RefreshPinnedList(items);
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        FileLogger.Info("Exit requested — restoring all windows and shutting down.");

        try { _tracker?.Dispose(); } catch { /* best-effort cleanup */ }
        try { _focus?.Dispose(); } catch { }
        try { _hotkeyHook?.Dispose(); } catch { }
        try { _hotkeys?.Dispose(); } catch { }
        try { _ghosts.RestoreAll(); } catch { }
        try { _pins.UnpinAll(); } catch { }
        foreach (var handle in _overlays.Keys.ToArray()) CloseOverlay(handle);
        try { _tray?.Dispose(); } catch { }

        if (_settings is not null)
        {
            _settings.AllowClose = true;
            try { _settings.Close(); } catch { }
        }

        FileLogger.Info("Exit complete.");
        Exit();
    }
}
