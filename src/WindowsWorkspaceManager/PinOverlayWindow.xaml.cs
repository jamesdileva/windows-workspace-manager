using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Windows;
using WinRT.Interop;

namespace WindowsWorkspaceManager;

/// <summary>
/// Win10 pin-indicator fallback: a borderless, click-through frame glued to a
/// pinned window's visual bounds. Created on demand (only when
/// <c>DWMWA_BORDER_COLOR</c> fails) and closed when the pin is removed.
/// </summary>
public sealed partial class PinOverlayWindow : Window
{
    private const int SW_SHOWNOACTIVATE = 4;
    private readonly nint _hwnd;

    public PinOverlayWindow(WindowRect visualBounds)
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

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowStyleHelper.MakeClickThroughOverlay(_hwnd);
        MoveTo(visualBounds);
        _ = ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void MoveTo(WindowRect visualBounds) => WindowStyleHelper.SetWindowVisualBounds(_hwnd, visualBounds);

    // Shell-owned window helpers (feature Win32 lives in Core).
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);
}
