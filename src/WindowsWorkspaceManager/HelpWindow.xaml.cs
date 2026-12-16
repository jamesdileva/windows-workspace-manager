using Microsoft.UI.Xaml;

namespace WindowsWorkspaceManager;

/// <summary>
/// Help &amp; Hotkeys popup (Sprint 6): quick start, full hotkey table,
/// per-feature explanations, tips and troubleshooting. Shown automatically
/// once on first run, and reopenable any time from Settings or the tray —
/// closing it destroys it; the next open creates a fresh one.
/// </summary>
public sealed partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 640));
    }
}
