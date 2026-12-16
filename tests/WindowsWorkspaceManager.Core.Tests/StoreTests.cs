using WindowsWorkspaceManager.Core.Config;
using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Workspaces;

namespace WindowsWorkspaceManager.Core.Tests;

public class StoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wwm-tests-" + Guid.NewGuid().ToString("N"));

    public StoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string PathFor(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Settings_RoundTrip()
    {
        var path = PathFor("settings.json");
        var settings = new AppSettings
        {
            FocusScope = FocusScope.PerMonitor,
            FocusOpacityPercent = 65,
            ReuseExistingWindows = false,
        };

        SettingsStore.Save(path, settings);
        var loaded = SettingsStore.Load(path);

        Assert.Equal(FocusScope.PerMonitor, loaded.FocusScope);
        Assert.Equal(65, loaded.FocusOpacityPercent);
        Assert.False(loaded.ReuseExistingWindows);
        Assert.Equal(1, loaded.SchemaVersion);
    }

    [Fact]
    public void Settings_MissingFile_GetsDefaults()
    {
        var loaded = SettingsStore.Load(PathFor("nope.json"));
        Assert.Equal(FocusScope.Spotlight, loaded.FocusScope);
        Assert.Equal(50, loaded.FocusOpacityPercent);
        Assert.True(loaded.ReuseExistingWindows);
    }

    [Fact]
    public void Settings_CorruptFile_FallsBackAndBacksUp()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, "{ this is not json !!!");
        var logs = new List<string>();

        var loaded = SettingsStore.Load(path, logs.Add);

        Assert.Equal(50, loaded.FocusOpacityPercent);
        Assert.True(File.Exists(path + ".bak"));
        Assert.Contains("not json", File.ReadAllText(path + ".bak"));
        Assert.NotEmpty(logs);
    }

    [Fact]
    public void Settings_NewerSchema_FallsBack()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, """{"schemaVersion":99,"focusOpacityPercent":30}""");

        var loaded = SettingsStore.Load(path);

        Assert.Equal(50, loaded.FocusOpacityPercent); // defaults, not the future file's 30
        Assert.True(File.Exists(path + ".bak"));
    }

    [Fact]
    public void Settings_HasSeenWelcome_RoundTripsAndDefaultsFalse()
    {
        var path = PathFor("settings.json");
        SettingsStore.Save(path, new AppSettings { HasSeenWelcome = true });
        Assert.True(SettingsStore.Load(path).HasSeenWelcome);

        // Pre-Sprint-6 settings file (no such field) loads as not-seen.
        File.WriteAllText(path, """{"schemaVersion":1,"focusOpacityPercent":40}""");
        var upgraded = SettingsStore.Load(path);
        Assert.False(upgraded.HasSeenWelcome);
        Assert.Equal(40, upgraded.FocusOpacityPercent);
    }

    [Fact]
    public void Settings_OutOfRangeOpacity_IsClamped()
    {
        var path = PathFor("settings.json");
        File.WriteAllText(path, """{"schemaVersion":1,"focusOpacityPercent":500}""");
        Assert.Equal(80, SettingsStore.Load(path).FocusOpacityPercent);
    }

    [Fact]
    public void Profiles_RoundTrip()
    {
        var path = PathFor("profiles.json");
        var profiles = new List<WorkspaceProfile>
        {
            new()
            {
                WorkspaceName = "Coding & Docs",
                Hotkey = "Ctrl+Alt+1",
                Windows = new List<WindowLayoutEntry>
                {
                    new()
                    {
                        AppName = "Code.exe",
                        ExecutablePath = @"C:\Apps\Code.exe",
                        LaunchArgs = "--new-window",
                        Title = "README.md - proj - Visual Studio Code",
                        TitleMatchRegex = ".*README\\.md.*",
                        MonitorId = @"\\.\DISPLAY1",
                        Bounds = new WindowBoundsDto(0, 0, 1280, 1040),
                        IsPinned = true,
                    },
                    new()
                    {
                        AppName = "ApplicationFrameHost.exe",
                        ExecutablePath = "ms-settings:",
                        Title = "Settings",
                        MonitorId = @"\\.\DISPLAY1",
                        Bounds = new WindowBoundsDto(1280, 0, 640, 1040),
                        IsUwpHosted = true,
                    },
                },
            },
            new() { WorkspaceName = "Empty One" },
        };

        ProfileStore.Save(path, profiles);
        var loaded = ProfileStore.Load(path);

        Assert.Equal(2, loaded.Count);
        Assert.Equal("Coding & Docs", loaded[0].WorkspaceName);
        Assert.Equal("Ctrl+Alt+1", loaded[0].Hotkey);
        Assert.False(loaded[0].CloseUnlistedWindows);
        var first = loaded[0].Windows[0];
        Assert.Equal(@"C:\Apps\Code.exe", first.ExecutablePath);
        Assert.True(first.IsPinned);
        Assert.Equal(new WindowBoundsDto(0, 0, 1280, 1040), first.Bounds);
        Assert.True(loaded[0].Windows[1].IsUwpHosted);
        Assert.Empty(loaded[1].Windows);
    }

    [Fact]
    public void Profiles_CorruptFile_FallsBackAndBacksUp()
    {
        var path = PathFor("profiles.json");
        File.WriteAllText(path, "[[[ broken");
        var logs = new List<string>();

        var loaded = ProfileStore.Load(path, logs.Add);

        Assert.Empty(loaded);
        Assert.True(File.Exists(path + ".bak"));
        Assert.NotEmpty(logs);
    }

    [Fact]
    public void Profiles_MissingFile_IsEmpty()
    {
        Assert.Empty(ProfileStore.Load(PathFor("profiles.json")));
    }

    [Fact]
    public void BoundsDto_RoundTripsThroughRect()
    {
        var rect = new WindowsWorkspaceManager.Core.Windows.WindowRect(-1280, 40, -100, 900);
        var dto = WindowBoundsDto.FromRect(rect);
        Assert.Equal(new WindowBoundsDto(-1280, 40, 1180, 860), dto);
        Assert.Equal(rect, dto.ToRect());
    }
}
