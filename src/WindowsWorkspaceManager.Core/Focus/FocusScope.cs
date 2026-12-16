namespace WindowsWorkspaceManager.Core.Focus;

/// <summary>How Focus Mode dims the desktop (docs/architecture/05).</summary>
public enum FocusScope
{
    /// <summary>One virtual-screen overlay directly behind the active window's root owner.</summary>
    Spotlight,

    /// <summary>One overlay per inactive monitor; the active monitor stays fully lit.</summary>
    PerMonitor,
}
