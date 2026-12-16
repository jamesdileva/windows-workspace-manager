using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsWorkspaceManager.Tray;

/// <summary>
/// System-tray icon + context menu (WinForms <see cref="NotifyIcon"/> hosted
/// inside the WinUI process — WinUI owns the message loop, this only renders
/// the shell icon/menu). Icon comes from the exe's associated icon so the
/// single-file build needs no loose asset files.
/// </summary>
public sealed class TrayIconHost : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _focusItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly List<ToolStripMenuItem> _workspaceItems = new();
    private ToolStripSeparator? _workspaceSeparator;
    private bool _disposed;

    public TrayIconHost()
    {
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Settings", null, (_, _) => SettingsRequested?.Invoke());
        _menu.Items.Add("Help & Hotkeys", null, (_, _) => HelpRequested?.Invoke());
        _menu.Items.Add("Pin foreground window\tCtrl+Alt+T", null, (_, _) => PinForegroundRequested?.Invoke());
        _menu.Items.Add("Ghost foreground window\tCtrl+Alt+G", null, (_, _) => GhostForegroundRequested?.Invoke());
        _focusItem = new ToolStripMenuItem("Focus Mode\tCtrl+Alt+F", null, (_, _) => FocusToggleRequested?.Invoke())
        {
            CheckOnClick = false,
        };
        _menu.Items.Add(_focusItem);
        _menu.Items.Add(new ToolStripSeparator());
        _exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitRequested?.Invoke());
        _menu.Items.Add(_exitItem);

        _icon = new NotifyIcon
        {
            Text = "Windows Workspace Manager",
            Icon = LoadAppIcon(),
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
    }

    public event Action? SettingsRequested;

    public event Action? HelpRequested;

    public event Action? PinForegroundRequested;

    public event Action? GhostForegroundRequested;

    public event Action? FocusToggleRequested;

    public event Action? ExitRequested;

    /// <summary>Arg: workspace index (list order = hotkey slot order).</summary>
    public event Action<int>? WorkspaceRestoreRequested;

    public void SetFocusChecked(bool enabled) => _focusItem.Checked = enabled;

    /// <summary>Rebuild the "Restore: …" tray section (above Exit) from current profiles.</summary>
    public void SetWorkspaces(IReadOnlyList<string> names)
    {
        foreach (var item in _workspaceItems)
        {
            _menu.Items.Remove(item);
            item.Dispose();
        }
        _workspaceItems.Clear();
        if (_workspaceSeparator is not null)
        {
            _menu.Items.Remove(_workspaceSeparator);
            _workspaceSeparator.Dispose();
            _workspaceSeparator = null;
        }
        if (names.Count == 0) return;

        var insertAt = _menu.Items.IndexOf(_exitItem);
        _workspaceSeparator = new ToolStripSeparator();
        _menu.Items.Insert(insertAt++, _workspaceSeparator);
        for (var i = 0; i < names.Count; i++)
        {
            var index = i;
            var slot = i < 9 ? $"\tCtrl+Alt+{i + 1}" : string.Empty;
            var item = new ToolStripMenuItem($"Restore: {names[i]}{slot}", null, (_, _) => WorkspaceRestoreRequested?.Invoke(index));
            _workspaceItems.Add(item);
            _menu.Items.Insert(insertAt++, item);
        }
    }

    public void ShowBalloon(string title, string message)
    {
        try
        {
            _icon.BalloonTipTitle = title;
            _icon.BalloonTipText = message;
            _icon.ShowBalloonTip(3000);
        }
        catch
        {
            // Balloon tips are cosmetic; never let them crash the daemon.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var processPath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            var icon = processPath is not null ? Icon.ExtractAssociatedIcon(processPath) : null;
            if (icon is not null) return icon;
        }
        catch
        {
            // fall through to the generic icon
        }
        return SystemIcons.Application;
    }
}
