using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WindowsWorkspaceManager.Core.Windows;
using WinRT.Interop;

namespace WindowsWorkspaceManager;

/// <summary>One tab in the virtual bar.</summary>
public sealed record TabBarItem(nint Handle, string Title, bool IsActive);

/// <summary>
/// Floating tab bar window, glued above the active group member by
/// TabGroupController. Borderless, always-on-top, resizable=false; content
/// is rebuilt on every RefreshTabs (membership changes are rare).
/// </summary>
public sealed partial class TabBarWindow : Window
{
    public TabBarWindow()
    {
        InitializeComponent();

        var presenter = AppWindow.Presenter as OverlappedPresenter;
        if (presenter is not null)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }

        RootGrid.Background = new SolidColorBrush(Color.FromArgb(235, 32, 32, 32));
        Handle = WindowNative.GetWindowHandle(this);
    }

    public nint Handle { get; }

    public event Action<nint>? TabSelected;

    public event Action<nint>? TabCloseRequested;

    public void RefreshTabs(IReadOnlyList<TabBarItem> items)
    {
        TabPanel.Children.Clear();
        foreach (var item in items)
        {
            var handle = item.Handle;
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };

            var select = new Button
            {
                Content = Shorten(item.Title),
                FontWeight = item.IsActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Padding = new Thickness(8, 2, 8, 2),
            };
            select.Click += (_, _) => TabSelected?.Invoke(handle);
            panel.Children.Add(select);

            var close = new Button
            {
                Content = "✕",
                Padding = new Thickness(4, 2, 4, 2),
            };
            ToolTipService.SetToolTip(close, "Ungroup this window");
            close.Click += (_, _) => TabCloseRequested?.Invoke(handle);
            panel.Children.Add(close);

            TabPanel.Children.Add(panel);
        }
    }

    // SW_SHOWNOACTIVATE, not Window.Activate(): activating the bar would make
    // IT the foreground window, and the tracker's foreground handler would
    // immediately hide the bar again (own window is not a group member).
    public void ShowBar() => ShowWindow(Handle, 4);

    public void HideBar() => AppWindow.Hide();

    public void MoveTo(WindowRect visualBounds) => WindowStyleHelper.SetWindowVisualBounds(Handle, visualBounds);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    private static string Shorten(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= 28 ? trimmed : trimmed[..27] + "…";
    }
}
