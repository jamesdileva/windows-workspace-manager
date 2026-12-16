using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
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

    public void SetStatus(string text) => StatusText.Text = text;

    public void ShowWindow() => Activate();

    public void HideWindow() => AppWindow.Hide();

    public void RefreshPinnedList(IReadOnlyList<string> items)
    {
        PinnedList.ItemsSource = items;
    }

    private void OnPinClicked(object sender, RoutedEventArgs e) => PinForegroundRequested?.Invoke();

    private void OnGhostClicked(object sender, RoutedEventArgs e) => GhostForegroundRequested?.Invoke();

    private void OnExitClicked(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
}
