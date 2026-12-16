using System.Text.RegularExpressions;

namespace WindowsWorkspaceManager.Core.Workspaces;

/// <summary>Minimal window identity used by <see cref="WindowMatcher"/>.</summary>
public sealed record WindowCandidate(nint Handle, string Title, string ProcessImagePath);

/// <summary>
/// Matches a captured <see cref="WindowLayoutEntry"/> to a live window.
/// Identity is process path + title — never the launcher PID (docs/03 rule 4:
/// Electron delegates to a running instance; UWP lives in
/// ApplicationFrameHost.exe). Pure scoring logic (unit-tested).
/// Scores: full path 100 · exe file-name 60 · UWP title evidence 80 ·
/// exact title 50 · title regex 40. Threshold 60 (a bare title match alone
/// never places a window).
/// </summary>
public static class WindowMatcher
{
    private const int MatchThreshold = 60;

    public static WindowCandidate? Match(
        WindowLayoutEntry entry,
        IReadOnlyList<WindowCandidate> candidates,
        IReadOnlySet<nint> usedHandles,
        bool requireTitleEvidence = false)
    {
        WindowCandidate? best = null;
        var bestScore = 0;
        foreach (var candidate in candidates)
        {
            if (usedHandles.Contains(candidate.Handle)) continue;
            var (score, titleMatched) = ScoreWithTitleEvidence(entry, candidate);
            if (requireTitleEvidence && !titleMatched) continue;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return bestScore >= MatchThreshold ? best : null;
    }

    public static int Score(WindowLayoutEntry entry, WindowCandidate candidate)
        => ScoreWithTitleEvidence(entry, candidate).Score;

    internal static (int Score, bool TitleMatched) ScoreWithTitleEvidence(WindowLayoutEntry entry, WindowCandidate candidate)
    {
        // Additive evidence: path identity + title identity stack, so the
        // best-matching window wins (path+title outranks path-only).
        var score = 0;
        var candidateIsFrameHost = LaunchHints.IsApplicationFrameHost(candidate.ProcessImagePath);
        var entryIsFrameHost = entry.IsUwpHosted || LaunchHints.IsApplicationFrameHost(entry.ExecutablePath);

        if (!candidateIsFrameHost && !entryIsFrameHost)
        {
            if (!string.IsNullOrEmpty(entry.ExecutablePath)
                && string.Equals(entry.ExecutablePath, candidate.ProcessImagePath, StringComparison.OrdinalIgnoreCase))
            {
                score += 100;
            }
            else if (string.Equals(
                         LaunchHints.FileNameOf(entry.ExecutablePath),
                         LaunchHints.FileNameOf(candidate.ProcessImagePath),
                         StringComparison.OrdinalIgnoreCase)
                     && LaunchHints.FileNameOf(entry.ExecutablePath).Length > 0)
            {
                score += 60;
            }
        }
        else if (entryIsFrameHost && candidateIsFrameHost)
        {
            // UWP: frame host exe is meaningless; title is the identity.
            if (TitleMatches(entry, candidate)) score += 80;
        }

        var titleMatched = false;
        if (!string.IsNullOrEmpty(entry.Title)
            && string.Equals(entry.Title, candidate.Title, StringComparison.OrdinalIgnoreCase))
        {
            score += 50;
            titleMatched = true;
        }
        else if (TitleRegexMatches(entry, candidate.Title))
        {
            score += 40;
            titleMatched = true;
        }

        return (score, titleMatched);
    }

    private static bool TitleMatches(WindowLayoutEntry entry, WindowCandidate candidate)
        => (!string.IsNullOrEmpty(entry.Title)
                && string.Equals(entry.Title, candidate.Title, StringComparison.OrdinalIgnoreCase))
           || TitleRegexMatches(entry, candidate.Title);

    private static bool TitleRegexMatches(WindowLayoutEntry entry, string title)
    {
        if (string.IsNullOrEmpty(entry.TitleMatchRegex) || string.IsNullOrEmpty(title)) return false;
        try
        {
            return new Regex(entry.TitleMatchRegex, RegexOptions.None, TimeSpan.FromMilliseconds(250)).IsMatch(title);
        }
        catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
        {
            return false; // a broken/stale pattern must never crash restore
        }
    }
}
