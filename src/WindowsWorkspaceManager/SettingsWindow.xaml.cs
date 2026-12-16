using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Focus;
using WinRT.Interop;

namespace WindowsWorkspaceManager;

/// <summary>
/// Settings stub (Sprint 1) + the daemon's hidden host window: it exists from
/// launch (never shown until requested) so <c>RegisterHotKey</c> has an HWND
/// to post <c>WM_HOTKEY</c> to. Closing it hides to tray; the tray Exit path
/// sets <see cref="AllowClose"/> and closes for real.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        // 660 (was 520): Sprint 6 added the Help button row; at 520 the
        // star-sized Pinned/Tabs row collapsed and clipped (found via
        // README screenshot audit). 700 since Sprint 7 added the
        // Start-with-Windows row for the same reason.
        AppWindow.Resize(new Windows.Graphics.SizeInt32(680, 700));

        Handle = WindowNative.GetWindowHandle(this);

        AppWindow.Closing += (_, e) =>
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                AppWindow.Hide();
            }
        };
    }

    /// <summary>Native HWND of this window (hotkey host). Valid after construction.</summary>
    public nint Handle { get; }

    /// <summary>Set by the app only on the real Exit path.</summary>
    public bool AllowClose { get; set; }

    public event Action? PinForegroundRequested;

    public event Action? GhostForegroundRequested;

    public event Action? ExitRequested;

    public event Action? FocusToggleRequested;

    public event Action? FocusScopeRequested;

    /// <summary>Arg: dim opacity percent (20–80).</summary>
    public event Action<double>? OpacityChangedRequested;

    /// <summary>Args: workspace name (may be empty), close-unlisted checkbox.</summary>
    public event Action<string, bool>? CaptureRequested;

    /// <summary>Arg: selected workspace index (or -1).</summary>
    public event Action<int>? RestoreRequested;

    /// <summary>Arg: selected workspace index (or -1).</summary>
    public event Action<int>? DeleteWorkspaceRequested;

    /// <summary>Arg: reuse-running-windows toggle.</summary>
    public event Action<bool>? ReuseWindowsChanged;

    public event Action? HelpRequested;

    public event Action? RollRequested;

    public event Action? GroupRequested;

    public event Action? UngroupRequested;

    public void RefreshWorkspaces(IReadOnlyList<string> names)
    {
        WorkspaceCombo.ItemsSource = names;
        if (names.Count > 0) WorkspaceCombo.SelectedIndex = 0;
    }

    public void SetReuseWindows(bool enabled) => ReuseToggle.IsOn = enabled;

    /// <summary>Arg: start-with-Windows toggle.</summary>
    public event Action<bool>? StartWithWindowsChanged;

    private bool _suppressStartupToggle;

    public void SetStartWithWindows(bool enabled)
    {
        _suppressStartupToggle = true;
        try { StartupToggle.IsOn = enabled; }
        finally { _suppressStartupToggle = false; }
    }

    public void SetStatus(string text) => StatusText.Text = text;

    /// <summary>Reflect Focus Mode state in buttons/slider (called by the controller's StateChanged).</summary>
    private double _opacityPercent = 50;

    public void SetFocusUi(bool enabled, FocusScope scope, byte opacityAlpha)
    {
        FocusButton.Content = enabled ? "Focus Mode: ON (Ctrl+Alt+F)" : "Focus Mode: OFF (Ctrl+Alt+F)";
        ScopeButton.Content = scope == FocusScope.Spotlight ? "Dim scope: Spotlight" : "Dim scope: Per-monitor";
        _opacityPercent = Math.Round(opacityAlpha * 100.0 / 255.0);
        OpacityText.Text = $"{_opacityPercent:0}%";
    }

    public void ShowWindow() => Activate();

    public void HideWindow() => AppWindow.Hide();

    public void RefreshPinnedList(IReadOnlyList<string> items)
    {
        PinnedList.ItemsSource = items;
        PinnedEmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPinClicked(object sender, RoutedEventArgs e) => PinForegroundRequested?.Invoke();

    private void OnGhostClicked(object sender, RoutedEventArgs e) => GhostForegroundRequested?.Invoke();

    private void OnExitClicked(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();

    private void OnFocusClicked(object sender, RoutedEventArgs e) => FocusToggleRequested?.Invoke();

    private void OnScopeClicked(object sender, RoutedEventArgs e) => FocusScopeRequested?.Invoke();

    private void OnOpacityMinusClicked(object sender, RoutedEventArgs e)
        => OpacityChangedRequested?.Invoke(Math.Max(20, _opacityPercent - 10));

    private void OnOpacityPlusClicked(object sender, RoutedEventArgs e)
        => OpacityChangedRequested?.Invoke(Math.Min(80, _opacityPercent + 10));

    private void OnCaptureClicked(object sender, RoutedEventArgs e)
        => CaptureRequested?.Invoke(WorkspaceNameBox.Text?.Trim() ?? string.Empty, CloseUnlistedCheck.IsChecked == true);

    private void OnRestoreClicked(object sender, RoutedEventArgs e)
        => RestoreRequested?.Invoke(WorkspaceCombo.SelectedIndex);

    private void OnDeleteWorkspaceClicked(object sender, RoutedEventArgs e)
        => DeleteWorkspaceRequested?.Invoke(WorkspaceCombo.SelectedIndex);

    private void OnReuseToggled(object sender, RoutedEventArgs e)
        => ReuseWindowsChanged?.Invoke(ReuseToggle.IsOn);

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressStartupToggle) return;
        StartWithWindowsChanged?.Invoke(StartupToggle.IsOn);
    }

    private void OnHelpClicked(object sender, RoutedEventArgs e) => HelpRequested?.Invoke();

    private void OnRollClicked(object sender, RoutedEventArgs e) => RollRequested?.Invoke();

    private void OnGroupClicked(object sender, RoutedEventArgs e) => GroupRequested?.Invoke();

    private void OnUngroupClicked(object sender, RoutedEventArgs e) => UngroupRequested?.Invoke();
}
