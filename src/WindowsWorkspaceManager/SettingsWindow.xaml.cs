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
        AppWindow.Resize(new Windows.Graphics.SizeInt32(680, 520));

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
}
