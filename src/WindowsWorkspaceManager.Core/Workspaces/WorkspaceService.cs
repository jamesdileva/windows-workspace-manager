using System.Diagnostics;
using Windows.Win32;
using WindowsWorkspaceManager.Core.Pinning;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Workspaces;

/// <summary>Outcome of one restore (for the single summary warning/status line).</summary>
public sealed record RestoreSummary(int Placed, int Launched, int Failed, int ClosedUnlisted)
{
    public string Describe(string workspaceName)
        => $"Restored '{workspaceName}': {Placed} placed ({Launched} newly launched)"
           + (Failed > 0 ? $", {Failed} failed" : string.Empty)
           + (ClosedUnlisted > 0 ? $", {ClosedUnlisted} unlisted closed" : string.Empty)
           + ".";
}

/// <summary>
/// Capture/restore orchestration (docs/architecture/03–04). Restore is
/// event-driven: launched windows are awaited via the tracker's
/// CREATE/FOREGROUND events (8s timeout), placed with border compensation,
/// and failures (UIPI/elevated, launch timeouts) are counted and skipped —
/// one bad window never aborts the rest of the layout.
/// </summary>
public sealed class WorkspaceService
{
    private const uint WM_CLOSE = 0x0010;
    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(8);

    private readonly WindowTracker _tracker;
    private readonly PinService _pins;
    private readonly GhostService _ghosts;
    private readonly Action<string> _log;

    public WorkspaceService(WindowTracker tracker, PinService pins, GhostService ghosts, Action<string> log)
    {
        _tracker = tracker;
        _pins = pins;
        _ghosts = ghosts;
        _log = log;
    }

    public WorkspaceProfile Capture(string name, bool closeUnlistedWindows)
        => new()
        {
            WorkspaceName = name,
            CloseUnlistedWindows = closeUnlistedWindows,
            Windows = WindowEnumerator.CaptureEntries(_pins.PinnedWindows, _ghosts.GhostedWindows),
        };

    public async Task<RestoreSummary> RestoreAsync(
        WorkspaceProfile profile,
        bool reuseExistingWindows,
        CancellationToken cancellationToken = default)
    {
        var snapshot = WindowEnumerator.EnumerateTopLevelWindows();
        var snapshotHandles = snapshot.Select(w => w.Handle).ToHashSet();
        var candidates = snapshot
            .Select(w => new WindowCandidate(w.Handle, w.Title, w.ProcessImagePath))
            .ToList();
        var usedHandles = new HashSet<nint>();
        var assignments = new Dictionary<int, (nint Handle, bool Launched)>();

        // Phase A (reuse only): title-evidence matches against the snapshot.
        // This keeps distinct same-exe windows (two Notepads, several VS Code
        // windows) from stealing each other's placements.
        if (reuseExistingWindows)
        {
            for (var i = 0; i < profile.Windows.Count; i++)
            {
                var match = WindowMatcher.Match(profile.Windows[i], candidates, usedHandles, requireTitleEvidence: true);
                if (match is not null)
                {
                    assignments[i] = (match.Handle, false);
                    usedHandles.Add(match.Handle);
                }
            }
        }

        // Phase B: anything unassigned gets launched fresh; only if launching
        // fails do we fall back to a path-only match against a remaining
        // window (e.g. its title changed since capture).
        for (var i = 0; i < profile.Windows.Count; i++)
        {
            if (assignments.ContainsKey(i)) continue;
            var entry = profile.Windows[i];
            // No ConfigureAwait(false) anywhere in restore: continuations must
            // stay on the caller's UI thread, which owns Pin/Ghost state
            // (tracker callbacks mutate the same collections on that thread).
            var handle = await LaunchAndWaitAsync(entry, snapshotHandles, usedHandles, cancellationToken);
            if (handle != 0)
            {
                assignments[i] = (handle, true);
                usedHandles.Add(handle);
                continue;
            }
            if (reuseExistingWindows)
            {
                var fallback = WindowMatcher.Match(entry, candidates, usedHandles);
                if (fallback is not null)
                {
                    assignments[i] = (fallback.Handle, false);
                    usedHandles.Add(fallback.Handle);
                }
            }
        }

        var placed = 0;
        var launched = 0;
        var failed = 0;

        for (var i = 0; i < profile.Windows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = profile.Windows[i];

            nint handle;
            var wasLaunched = false;
            if (assignments.TryGetValue(i, out var assignment))
            {
                handle = assignment.Handle;
                wasLaunched = assignment.Launched;
            }
            else
            {
                handle = 0;
            }

            if (handle == 0)
            {
                failed++;
                _log($"Workspace restore: could not find/launch '{entry.AppName}' ({entry.Title}).");
                continue;
            }
            usedHandles.Add(handle);

            var placedOk = WindowMover.TryPlaceWindowAtVisualBounds(handle, entry.Bounds.ToRect(), entry.MonitorId);
            if (placedOk && entry.IsPinned && !_pins.IsPinned(handle))
            {
                placedOk = _pins.Pin(handle);
            }
            if (placedOk && entry.IsGhosted && !_ghosts.IsGhosted(handle))
            {
                _ghosts.Apply(handle, _ghosts.DefaultAlpha);
            }

            if (placedOk)
            {
                placed++;
                if (wasLaunched) launched++;
            }
            else
            {
                failed++;
                _log($"Workspace restore: placing '{entry.AppName}' (0x{handle:X}) failed — elevated window (UIPI)?");
            }
        }

        var closedUnlisted = 0;
        if (profile.CloseUnlistedWindows)
        {
            foreach (var handle in snapshotHandles)
            {
                if (usedHandles.Contains(handle) || !WindowQueries.IsWindow(handle)) continue;
                _ = PInvoke.PostMessage(WindowQueries.ToHwnd(handle), WM_CLOSE, default(WPARAM), default(LPARAM));
                closedUnlisted++;
            }
        }

        var summary = new RestoreSummary(placed, launched, failed, closedUnlisted);
        _log(summary.Describe(profile.WorkspaceName));
        return summary;
    }

    private async Task<nint> LaunchAndWaitAsync(
        WindowLayoutEntry entry,
        HashSet<nint> snapshotHandles,
        HashSet<nint> usedHandles,
        CancellationToken cancellationToken)
    {
        var target = entry.ExecutablePath;
        if (string.IsNullOrWhiteSpace(target))
        {
            _log($"Workspace restore: no launch target for '{entry.AppName}'.");
            return 0;
        }

        var isUriTarget = target.Contains("://", StringComparison.Ordinal)
                          || target.StartsWith("ms-", StringComparison.OrdinalIgnoreCase);
        var args = string.IsNullOrEmpty(entry.LaunchArgs)
            ? LaunchHints.ArgumentsForExecutable(target)
            : entry.LaunchArgs;

        Process? process;
        try
        {
            var startInfo = isUriTarget
                ? new ProcessStartInfo(target) { UseShellExecute = true }
                : new ProcessStartInfo(target, args) { UseShellExecute = true };
            process = Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            _log($"Workspace restore: launching '{target}' failed: {ex.Message}");
            return 0;
        }
        using var processGuard = process; // disposed on ALL return paths (audit F1)

        // Off-thread: WaitForInputIdle blocks up to 3s and must not freeze the UI.
        if (process is not null)
        {
            var started = process;
            await Task.Run(() =>
            {
                try { if (!started.HasExited) _ = started.WaitForInputIdle(3000); }
                catch { /* app may delegate to a running instance / exit immediately */ }
            });
        }

        // Fast path: the window may already exist (Electron delegates and the
        // launcher process exits immediately with a new window open).
        var immediate = FindNewMatch(entry, snapshotHandles, usedHandles);
        if (immediate != 0) return immediate;

        var completion = new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnWindowEvent(nint _)
        {
            var found = FindNewMatch(entry, snapshotHandles, usedHandles);
            if (found != 0) completion.TrySetResult(found);
        }

        _tracker.WindowCreated += OnWindowEvent;
        _tracker.ForegroundChanged += OnWindowEvent;
        try
        {
            // Re-check once subscribed (window may appear between checks).
            OnWindowEvent(0);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(LaunchTimeout);
            try
            {
                return await completion.Task.WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _log($"Workspace restore: launch wait timed out for '{entry.AppName}' ({entry.Title}).");
                return 0; // launch timeout: counted as failed by the caller
            }
        }
        finally
        {
            _tracker.WindowCreated -= OnWindowEvent;
            _tracker.ForegroundChanged -= OnWindowEvent;
        }
    }

    /// <summary>
    /// Match among windows created after the restore snapshot first
    /// (Electron delegation makes PID/identity fuzzy), then any unused window.
    /// </summary>
    private nint FindNewMatch(WindowLayoutEntry entry, HashSet<nint> snapshotHandles, HashSet<nint> usedHandles)
    {
        var candidates = WindowEnumerator.EnumerateTopLevelWindows()
            .Select(w => new WindowCandidate(w.Handle, w.Title, w.ProcessImagePath))
            .ToList();

        var fresh = candidates.Where(c => !snapshotHandles.Contains(c.Handle)).ToList();
        var freshMatch = WindowMatcher.Match(entry, fresh, usedHandles);
        if (freshMatch is not null) return freshMatch.Handle;

        return WindowMatcher.Match(entry, candidates, usedHandles)?.Handle ?? 0;
    }
}
