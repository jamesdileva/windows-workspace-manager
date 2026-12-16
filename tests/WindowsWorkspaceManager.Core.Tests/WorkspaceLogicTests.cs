using WindowsWorkspaceManager.Core.Workspaces;

namespace WindowsWorkspaceManager.Core.Tests;

public class WorkspaceLogicTests
{
    private static WindowLayoutEntry Entry(
        string exe = @"C:\Apps\notepad.exe",
        string title = "Untitled - Notepad",
        string? regex = null,
        bool uwp = false)
        => new()
        {
            AppName = Path.GetFileName(exe),
            ExecutablePath = exe,
            Title = title,
            TitleMatchRegex = regex ?? ".*" + System.Text.RegularExpressions.Regex.Escape(title) + ".*",
            MonitorId = @"\\.\DISPLAY1",
            Bounds = new WindowBoundsDto(0, 0, 800, 600),
            IsUwpHosted = uwp,
        };

    private static WindowCandidate Cand(nint handle, string path, string title)
        => new(handle, title, path);

    [Fact]
    public void Match_ExactPathAndTitle_Wins()
    {
        var entry = Entry();
        var candidates = new[]
        {
            Cand(1, @"C:\Apps\notepad.exe", "Other - Notepad"),
            Cand(2, @"C:\Apps\notepad.exe", "Untitled - Notepad"),
        };

        var match = WindowMatcher.Match(entry, candidates, new HashSet<nint>());

        Assert.NotNull(match);
        Assert.Equal(2, match.Handle); // path+title(150) beats path-only(100)
    }

    [Fact]
    public void Match_UsedHandlesAreSkipped()
    {
        var entry = Entry();
        var candidates = new[]
        {
            Cand(1, @"C:\Apps\notepad.exe", "Untitled - Notepad"),
            Cand(2, @"C:\Apps\notepad.exe", "Untitled - Notepad"),
        };

        var match = WindowMatcher.Match(entry, candidates, new HashSet<nint> { 1 });

        Assert.NotNull(match);
        Assert.Equal(2, match.Handle);
    }

    [Fact]
    public void Match_TitleOnly_IsBelowThreshold()
    {
        var entry = Entry();
        var candidates = new[] { Cand(1, @"C:\Other\wordpad.exe", "Untitled - Notepad") };

        Assert.Null(WindowMatcher.Match(entry, candidates, new HashSet<nint>()));
    }

    [Fact]
    public void Match_FileNameFallback_WhenPathMoved()
    {
        var entry = Entry(exe: @"C:\Old\notepad.exe");
        var candidates = new[] { Cand(1, @"C:\New\notepad.exe", "Renamed Doc - Notepad") };

        var match = WindowMatcher.Match(entry, candidates, new HashSet<nint>());

        Assert.NotNull(match); // file-name score 60 meets threshold
    }

    [Fact]
    public void Match_UwpFrameHost_MatchesByTitle()
    {
        var entry = Entry(exe: "calculator://", title: "Calculator", uwp: true);
        var candidates = new[]
        {
            Cand(1, @"C:\Windows\System32\ApplicationFrameHost.exe", "Settings"),
            Cand(2, @"C:\Windows\System32\ApplicationFrameHost.exe", "Calculator"),
        };

        var match = WindowMatcher.Match(entry, candidates, new HashSet<nint>());

        Assert.NotNull(match);
        Assert.Equal(2, match.Handle);
    }

    [Fact]
    public void Match_UwpEntry_NeverMatchesNormalAppByTitleAlone()
    {
        var entry = Entry(exe: "calculator://", title: "Calculator", uwp: true);
        var candidates = new[] { Cand(1, @"C:\Apps\CalculatorClone.exe", "Calculator") };

        // Normal app candidate: path scores 0 (names differ), exact title 50 < 60.
        Assert.Null(WindowMatcher.Match(entry, candidates, new HashSet<nint>()));
    }

    [Fact]
    public void Match_TitleEvidenceMode_RejectsPathOnlyDifferentTitle()
    {
        // Two same-exe windows with distinct titles: the closed window's
        // entry must not steal the surviving window in phase-A matching.
        var entry = Entry(title: "front.txt - Notepad");
        var candidates = new[] { Cand(1, @"C:\Apps\notepad.exe", "back.txt - Notepad") };

        Assert.Null(WindowMatcher.Match(entry, candidates, new HashSet<nint>(), requireTitleEvidence: true));
        Assert.NotNull(WindowMatcher.Match(entry, candidates, new HashSet<nint>())); // path-only fallback still available
    }

    [Fact]
    public void Match_InvalidRegex_DoesNotThrow()
    {
        var entry = Entry(regex: "([invalid");
        var candidates = new[] { Cand(1, @"C:\Apps\notepad.exe", "Untitled - Notepad") };

        var match = WindowMatcher.Match(entry, candidates, new HashSet<nint>());

        Assert.NotNull(match); // path score carries it; regex failure is swallowed
    }

    [Theory]
    [InlineData(@"C:\Apps\Code.exe", "--new-window")]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe", "--new-window")]
    [InlineData(@"C:\Apps\notepad.exe", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void LaunchHints_ArgumentsForExecutable(string? path, string expected)
    {
        Assert.Equal(expected, LaunchHints.ArgumentsForExecutable(path));
    }

    [Theory]
    [InlineData("Calculator", "calculator://")]
    [InlineData("Settings", "ms-settings:")]
    [InlineData("Windows Terminal", "wt.exe")]
    [InlineData("Some Random App", null)]
    [InlineData("", null)]
    public void LaunchHints_LaunchTargetForUwpTitle(string title, string? expected)
    {
        Assert.Equal(expected, LaunchHints.LaunchTargetForUwpTitle(title));
    }
}
