using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.Windows;
using WinRT.Interop;

namespace WindowsWorkspaceManager;

/// <summary>
/// One Focus-Mode dim layer. Starts fully transparent (alpha 0) and hidden
/// until <see cref="ShowNoActivate"/>; alpha is driven by
/// <see cref="WindowStyleHelper.TrySetLayeredAlpha"/> from the controller's
/// fade. <paramref name="alwaysOnTop"/> is for per-monitor overlays (must sit
/// above windows on inactive monitors); the spotlight overlay must NOT be
/// topmost — its Z-order is managed explicitly behind the active window.
/// </summary>
public sealed partial class DimOverlayWindow : Window
{
    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_HIDE = 0;

    public DimOverlayWindow(bool alwaysOnTop)
    {
        InitializeComponent();

        var presenter = AppWindow.Presenter as OverlappedPresenter;
        if (presenter is not null)
        {
            presenter.IsAlwaysOnTop = alwaysOnTop;
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }

        Handle = WindowNative.GetWindowHandle(this);
        WindowStyleHelper.MakeClickThroughOverlay(Handle);
        WindowStyleHelper.TrySetLayeredAlpha(Handle, 0);
        Alpha = 0;
    }

    public nint Handle { get; }

    public byte Alpha { get; private set; }

    public bool TrySetAlpha(byte alpha)
    {
        if (!WindowStyleHelper.TrySetLayeredAlpha(Handle, alpha)) return false;
        Alpha = alpha;
        return true;
    }

    public void ShowNoActivate() => ShowWindow(Handle, SW_SHOWNOACTIVATE);

    public void Hide() => ShowWindow(Handle, SW_HIDE);

    public void MoveTo(WindowRect visualBounds) => WindowStyleHelper.SetWindowVisualBounds(Handle, visualBounds);

    // Shell-owned window helper (feature Win32 lives in Core).
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);
}
