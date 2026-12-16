using WindowsWorkspaceManager.Core.Focus;

namespace WindowsWorkspaceManager.Core.Config;

/// <summary>User settings persisted to <c>settings.json</c> (schema v1, docs/architecture/04).</summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public FocusScope FocusScope { get; init; } = FocusScope.Spotlight;

    /// <summary>Focus dim strength 20–80 (%).</summary>
    public double FocusOpacityPercent { get; init; } = 50;

    /// <summary>Workspace restore: reuse running windows instead of launching fresh copies.</summary>
    public bool ReuseExistingWindows { get; init; } = true;

    /// <summary>
    /// Whether the first-run Help welcome has been shown. Additive in schema
    /// v1: settings files predating this field load as false, so upgrading
    /// users see the welcome once and can reopen Help any time thereafter.
    /// </summary>
    public bool HasSeenWelcome { get; init; }

    /// <summary>Start at Windows sign-in via the scheduled logon task (Sprint 7). Additive v1 field.</summary>
    public bool StartWithWindows { get; init; }

    /// <summary>Clamp/normalise after load (missing or out-of-range fields take safe defaults).</summary>
    public AppSettings Normalized() => this with
    {
        SchemaVersion = CurrentSchemaVersion,
        FocusOpacityPercent = Math.Clamp(FocusOpacityPercent, 20, 80),
    };
}
