using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Config;
using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Hotkeys;
using WindowsWorkspaceManager.Core.Pinning;
using WindowsWorkspaceManager.Core.Startup;
using WindowsWorkspaceManager.Core.Windows;
using WindowsWorkspaceManager.Core.Workspaces;
using WindowsWorkspaceManager.Focus;
using WindowsWorkspaceManager.RollUp;
using WindowsWorkspaceManager.Tabs;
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
    private const int HotkeyIdRestoreBase = 10; // 10..18 = Ctrl+Alt+1..9
    private const int HotkeyIdCapture = 19;
    private const int HotkeyIdGroupWithPrevious = 20;
    private const int HotkeyIdUngroupForeground = 21;
    private const int HotkeyIdToggleRollUp = 22;

    private Mutex? _mutex;
    private SettingsWindow? _settings;
    private TrayIconHost? _tray;
    private HotkeyMessageHook? _hotkeyHook;
    private HotkeyService? _hotkeys;
    private WindowTracker? _tracker;
    private FocusController? _focus;
    private WorkspaceService? _workspaces;
    private TabGroupController? _tabs;
    private RollUpController? _rollup;
    private HelpWindow? _help;

    private AppSettings _appSettings = new();
    private List<WorkspaceProfile> _profiles = new();
    private string _settingsPath = string.Empty;
    private string _profilesPath = string.Empty;

    private readonly PinService _pins = new();
    private readonly GhostService _ghosts = new();
    private readonly Dictionary<nint, PinVisualMode> _visualModes = new();
    private readonly Dictionary<nint, PinOverlayWindow> _overlays = new();
    private nint _lastExternalForeground;
    private nint _previousExternalForeground;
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
        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WindowsWorkspaceManager");
        var isFirstRun = !Directory.Exists(dataDir);

        FileLogger.Initialize();
        FileLogger.Info($"Windows Workspace Manager starting (pid {Environment.ProcessId}).");
        _settingsPath = Path.Combine(dataDir, "settings.json");
        _profilesPath = Path.Combine(dataDir, "profiles.json");
        _appSettings = SettingsStore.Load(_settingsPath, message => FileLogger.Warn(message));
        _profiles = ProfileStore.Load(_profilesPath, message => FileLogger.Warn(message));
        FileLogger.Info($"Loaded {_profiles.Count} workspace profile(s); settings scope={_appSettings.FocusScope} opacity={_appSettings.FocusOpacityPercent}% reuse={_appSettings.ReuseExistingWindows}.");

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
        _tray.HelpRequested += ShowHelp;
        _tray.PinForegroundRequested += () => TogglePin(WindowQueries.GetForegroundWindowHandle());
        _tray.GhostForegroundRequested += () => ToggleGhost(WindowQueries.GetForegroundWindowHandle());
        _tray.FocusToggleRequested += () => _focus?.Toggle();
        _tray.ExitRequested += ExitApp;

        _settings.HelpRequested += ShowHelp;
        _settings.PinForegroundRequested += () => TogglePin(_lastExternalForeground);
        _settings.GhostForegroundRequested += () => ToggleGhost(_lastExternalForeground);
        _settings.FocusToggleRequested += () => _focus?.Toggle();
        _settings.FocusScopeRequested += () => _focus?.SetScope(_focus.Scope == FocusScope.Spotlight ? FocusScope.PerMonitor : FocusScope.Spotlight);
        _settings.OpacityChangedRequested += pct => _focus?.SetOpacityPercent(pct);
        _settings.CaptureRequested += (name, closeUnlisted) => CaptureWorkspace(name, closeUnlisted);
        _settings.RestoreRequested += index => _ = RestoreProfileByIndexAsync(index);
        _settings.DeleteWorkspaceRequested += index => DeleteWorkspace(index);
        _settings.RollRequested += () => ToggleRollUp(_lastExternalForeground);
        _settings.GroupRequested += () => _tabs?.GroupWindows(_lastExternalForeground, _previousExternalForeground);
        _settings.UngroupRequested += () => _tabs?.Ungroup(_lastExternalForeground);
        _settings.StartWithWindowsChanged += enabled => SetStartWithWindows(enabled);
        _settings.ReuseWindowsChanged += enabled =>
        {
            _appSettings = _appSettings with { ReuseExistingWindows = enabled };
            SaveSettings();
            FileLogger.Info($"Reuse-existing-windows = {enabled}.");
        };
        _settings.ExitRequested += ExitApp;
        _tray.WorkspaceRestoreRequested += index => _ = RestoreProfileByIndexAsync(index);

        _hotkeyHook = new HotkeyMessageHook(hostHandle);
        _hotkeyHook.HotkeyPressed += id =>
        {
            if (id == HotkeyIdTogglePin) TogglePin(WindowQueries.GetForegroundWindowHandle());
            else if (id == HotkeyIdToggleGhost) ToggleGhost(WindowQueries.GetForegroundWindowHandle());
            else if (id == HotkeyIdToggleFocus) _focus?.Toggle();
            else if (id == HotkeyIdCapture) CaptureWorkspace(string.Empty, closeUnlistedWindows: false);
            else if (id >= HotkeyIdRestoreBase && id < HotkeyIdRestoreBase + 9)
                _ = RestoreProfileByIndexAsync(id - HotkeyIdRestoreBase);
            else if (id == HotkeyIdGroupWithPrevious)
                _tabs?.GroupWindows(WindowQueries.GetForegroundWindowHandle(), _previousExternalForeground);
            else if (id == HotkeyIdUngroupForeground)
                _tabs?.Ungroup(WindowQueries.GetForegroundWindowHandle());
            else if (id == HotkeyIdToggleRollUp)
                ToggleRollUp(WindowQueries.GetForegroundWindowHandle());
        };
        _hotkeyHook.Install();

        _hotkeys = new HotkeyService(hostHandle);
        RegisterHotkeyOrWarn("Ctrl+Alt+T", HotkeyIdTogglePin);
        RegisterHotkeyOrWarn("Ctrl+Alt+G", HotkeyIdToggleGhost);
        RegisterHotkeyOrWarn("Ctrl+Alt+F", HotkeyIdToggleFocus);
        for (var slot = 0; slot < 9; slot++)
            RegisterHotkeyOrWarn($"Ctrl+Alt+{slot + 1}", HotkeyIdRestoreBase + slot);
        RegisterHotkeyOrWarn("Ctrl+Alt+Shift+S", HotkeyIdCapture);
        RegisterHotkeyOrWarn("Ctrl+Alt+Shift+T", HotkeyIdGroupWithPrevious);
        RegisterHotkeyOrWarn("Ctrl+Alt+Shift+G", HotkeyIdUngroupForeground);
        RegisterHotkeyOrWarn("Ctrl+Alt+R", HotkeyIdToggleRollUp);

        _tabs = new TabGroupController(message => FileLogger.Info(message));
        _rollup = new RollUpController();

        _focus = new FocusController(message => FileLogger.Info(message));
        _focus.StateChanged += message =>
        {
            FileLogger.Info(message);
            _appSettings = _appSettings with
            {
                FocusScope = _focus.Scope,
                FocusOpacityPercent = Math.Round(_focus.OpacityAlpha * 100.0 / 255.0),
            };
            SaveSettings();
            _settings.SetStatus(message);
            _settings.SetFocusUi(_focus.Enabled, _focus.Scope, _focus.OpacityAlpha);
            _tray.SetFocusChecked(_focus.Enabled);
        };
        // Apply persisted focus preferences (StateChanged persists them back normalised).
        _focus.SetScope(_appSettings.FocusScope);
        _focus.SetOpacityPercent(_appSettings.FocusOpacityPercent);

        _pins.VisualModeChanged += OnVisualModeChanged;
        _pins.PinnedWindowsChanged += RefreshSettingsList;
        _tracker = new WindowTracker();
        _tracker.ForegroundChanged += hwnd =>
        {
            _pins.ReassertTopmostIfNeeded(hwnd);
            if (WindowQueries.GetProcessId(hwnd) != (uint)Environment.ProcessId
                && TabGroupController.IsGroupable(hwnd))
            {
                if (hwnd != _lastExternalForeground) _previousExternalForeground = _lastExternalForeground;
                _lastExternalForeground = hwnd;
            }
            _focus?.OnForegroundChanged(hwnd);
            _tabs?.OnForegroundChanged(hwnd);
        };
        _tracker.WindowDestroyed += hwnd =>
        {
            _ghosts.Restore(hwnd); // forgets ghost state for dead windows too
            _pins.Forget(hwnd);
            _visualModes.Remove(hwnd);
            CloseOverlay(hwnd);
            _focus?.OnWindowDestroyed(hwnd);
            _tabs?.OnWindowDestroyed(hwnd);
            _rollup?.Forget(hwnd);
        };
        _tracker.WindowLocationChanged += hwnd =>
        {
            if (_visualModes.TryGetValue(hwnd, out var mode) && mode == PinVisualMode.OverlayFallback
                && _overlays.TryGetValue(hwnd, out var overlay)
                && WindowQueries.TryGetExtendedFrameBounds(hwnd, out var bounds))
            {
                overlay.MoveTo(bounds);
            }
            _tabs?.OnLocationChanged(hwnd);
            _rollup?.Sync(hwnd);
        };
        _tracker.Start();
        _workspaces = new WorkspaceService(_tracker, _pins, _ghosts, message => FileLogger.Info(message));
        RefreshWorkspacesUi();
        _settings.SetReuseWindows(_appSettings.ReuseExistingWindows);
        _settings.SetStartWithWindows(_appSettings.StartWithWindows);
        ReconcileStartupRegistration();
        RefreshSettingsList();
        _settings.SetStatus("Running in the tray. Focus a window and press Ctrl+Alt+T to pin it.");
        FileLogger.Info("Daemon ready (tray, hotkeys, tracker).");
        if (isFirstRun)
        {
            _tray?.ShowBalloon(
                "Windows Workspace Manager",
                "Running in the tray. Ctrl+Alt+T pin · Ctrl+Alt+G ghost · Ctrl+Alt+F focus · Ctrl+Alt+1..9 workspaces. Double-click the tray icon for Settings.");
        }

        // First-run welcome (once): auto-open Help; reopenable any time via
        // the Settings ⓘ button or tray menu (owner-directed repeatability).
        if (isFirstRun || !_appSettings.HasSeenWelcome)
        {
            ShowHelp();
            if (!_appSettings.HasSeenWelcome)
            {
                _appSettings = _appSettings with { HasSeenWelcome = true };
                SaveSettings();
            }
        }
    }

    private void ShowHelp()
    {
        if (_help is not null)
        {
            _help.Activate();
            return;
        }
        _help = new HelpWindow();
        _help.Closed += (_, _) => _help = null;
        _help.Activate();
        FileLogger.Info("Help window opened.");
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

    private void ToggleRollUp(nint handle)
    {
        if (handle == 0 || !WindowQueries.IsWindow(handle) || _rollup is null)
        {
            FileLogger.Info("Roll-up toggle ignored: no foreground window.");
            return;
        }

        var wasRolled = _rollup.IsRolled(handle);
        var ok = _rollup.Toggle(handle);
        var title = WindowQueries.GetWindowInfo(handle)?.Title ?? "window";
        if (ok)
        {
            var message = wasRolled ? $"Unrolled: {title}" : $"Rolled up: {title} (hover it to peek)";
            FileLogger.Info(message);
            _settings?.SetStatus(message);
        }
        else
        {
            FileLogger.Warn($"Roll-up toggle failed for 0x{handle:X} (minimized or unsupported window?).");
            _settings?.SetStatus("Couldn't roll/unroll that window (minimized windows can't be rolled).");
        }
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

    // ---- Workspaces (Sprint 3) ----------------------------------------------

    // ---- Start with Windows (Sprint 7) ---------------------------------------

    private void SetStartWithWindows(bool enabled)
    {
        var exePath = Environment.ProcessPath;
        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                _settings?.SetStatus("Couldn't enable start-at-sign-in: executable path unavailable.");
                _settings?.SetStartWithWindows(false);
                return;
            }
            var result = StartupRegistration.Register(exePath);
            if (result.Success)
            {
                _appSettings = _appSettings with { StartWithWindows = true };
                SaveSettings();
                _settings?.SetStatus($"Will start at sign-in: {exePath}");
                FileLogger.Info(result.Message);
            }
            else
            {
                _settings?.SetStatus($"Couldn't enable start-at-sign-in: {result.Message}");
                _settings?.SetStartWithWindows(false);
                FileLogger.Warn(result.Message);
            }
        }
        else
        {
            var result = StartupRegistration.Unregister();
            if (result.Success)
            {
                _appSettings = _appSettings with { StartWithWindows = false };
                SaveSettings();
                _settings?.SetStatus("Start at sign-in: OFF.");
                FileLogger.Info(result.Message);
            }
            else
            {
                _settings?.SetStatus($"Couldn't disable start-at-sign-in: {result.Message}");
                _settings?.SetStartWithWindows(true);
                FileLogger.Warn(result.Message);
            }
        }
    }

    /// <summary>
    /// If start-at-sign-in is on, verify the logon task still points at this
    /// exe; a moved portable exe re-registers instead of pointing nowhere.
    /// </summary>
    private void ReconcileStartupRegistration()
    {
        if (!_appSettings.StartWithWindows) return;
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath)) return;
        if (StartupRegistration.IsRegisteredFor(exePath))
        {
            FileLogger.Info($"Startup registration verified for {exePath}.");
            return;
        }
        var result = StartupRegistration.Register(exePath);
        FileLogger.Info(result.Success
            ? $"Startup registration refreshed (exe moved?): {result.Message}"
            : $"Startup registration reconcile failed: {result.Message}");
    }

    private void SaveSettings()
    {
        try { SettingsStore.Save(_settingsPath, _appSettings); }
        catch (Exception ex) { FileLogger.Warn($"Could not save settings: {ex.Message}"); }
    }

    private void SaveProfiles()
    {
        try { ProfileStore.Save(_profilesPath, _profiles); }
        catch (Exception ex) { FileLogger.Warn($"Could not save profiles: {ex.Message}"); }
    }

    private void RefreshWorkspacesUi()
    {
        // List order binds hotkey slots 1..9 (first nine profiles).
        for (var i = 0; i < _profiles.Count; i++)
        {
            var label = i < 9 ? $"Ctrl+Alt+{i + 1}" : null;
            if (_profiles[i].Hotkey != label)
                _profiles[i] = _profiles[i] with { Hotkey = label };
        }
        var names = _profiles.Select(p => p.WorkspaceName).ToArray();
        _settings?.RefreshWorkspaces(names);
        _tray?.SetWorkspaces(names);
    }

    private void CaptureWorkspace(string name, bool closeUnlistedWindows)
    {
        if (_workspaces is null) return;
        var trimmed = string.IsNullOrWhiteSpace(name)
            ? $"Captured {DateTime.Now:HH:mm:ss}"
            : name.Trim();
        var profile = _workspaces.Capture(trimmed, closeUnlistedWindows);

        // Re-capturing under an existing name replaces that profile.
        _profiles.RemoveAll(p => string.Equals(p.WorkspaceName, trimmed, StringComparison.OrdinalIgnoreCase));
        _profiles.Add(profile);
        RefreshWorkspacesUi();
        SaveProfiles();
        var message = $"Captured workspace '{trimmed}' ({profile.Windows.Count} windows).";
        FileLogger.Info(message);
        _settings?.SetStatus(message);
    }

    private void DeleteWorkspace(int index)
    {
        if (index < 0 || index >= _profiles.Count)
        {
            _settings?.SetStatus("No workspace selected to delete.");
            return;
        }
        var name = _profiles[index].WorkspaceName;
        _profiles.RemoveAt(index);
        RefreshWorkspacesUi();
        SaveProfiles();
        var message = $"Deleted workspace '{name}'.";
        FileLogger.Info(message);
        _settings?.SetStatus(message);
    }

    private bool _restoreInProgress;

    private async Task RestoreProfileByIndexAsync(int index)
    {
        if (_workspaces is null) return;
        if (_restoreInProgress)
        {
            FileLogger.Info("Workspace restore ignored: another restore is already in progress.");
            _settings?.SetStatus("Workspace restore already in progress…");
            return;
        }
        _restoreInProgress = true;
        if (index < 0 || index >= _profiles.Count)
        {
            var message = $"No workspace in slot {index + 1} — capture one first (Ctrl+Alt+Shift+S).";
            FileLogger.Info(message);
            _settings?.SetStatus(message);
            return;
        }

        var profile = _profiles[index];
        _settings?.SetStatus($"Restoring '{profile.WorkspaceName}'…");
        FileLogger.Info($"Restore started: '{profile.WorkspaceName}' ({profile.Windows.Count} windows, reuse={_appSettings.ReuseExistingWindows}).");
        try
        {
            var summary = await _workspaces.RestoreAsync(profile, _appSettings.ReuseExistingWindows);
            var message = summary.Describe(profile.WorkspaceName);
            _settings?.SetStatus(message);
            if (summary.Failed > 0)
                _tray?.ShowBalloon("Workspace restore", message);
        }
        catch (Exception ex)
        {
            FileLogger.Error($"Workspace restore '{profile.WorkspaceName}' failed", ex);
            _settings?.SetStatus($"Restore failed: {ex.Message}");
        }
        finally
        {
            _restoreInProgress = false;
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

        try { SaveSettings(); } catch { }
        try { _tracker?.Dispose(); } catch { /* best-effort cleanup */ }
        try { _focus?.Dispose(); } catch { }
        try { _tabs?.Dispose(); } catch { }
        try { _rollup?.Dispose(); } catch { }
        try { _hotkeyHook?.Dispose(); } catch { }
        try { _hotkeys?.Dispose(); } catch { }
        try { _ghosts.RestoreAll(); } catch { }
        try { _pins.UnpinAll(); } catch { }
        foreach (var handle in _overlays.Keys.ToArray()) CloseOverlay(handle);
        try { _tray?.Dispose(); } catch { }

        try { _help?.Close(); } catch { }
        _help = null;

        if (_settings is not null)
        {
            _settings.AllowClose = true;
            try { _settings.Close(); } catch { }
        }

        FileLogger.Info("Exit complete.");
        Exit();
    }
}
