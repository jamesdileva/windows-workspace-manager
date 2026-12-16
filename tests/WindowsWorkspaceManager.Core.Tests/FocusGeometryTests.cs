using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Monitors;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Tests;

public class FocusGeometryTests
{
    private static MonitorInfo Monitor(string name, int x, int y, int w, int h)
        => new(name, new WindowRect(x, y, x + w, y + h), new WindowRect(x, y + 40, x + w, y + h), false);

    [Fact]
    public void VirtualScreenBounds_UnionsSideBySideMonitors()
    {
        var bounds = new[]
        {
            new WindowRect(0, 0, 1920, 1080),
            new WindowRect(1920, 0, 3840, 1080),
            new WindowRect(-1280, 200, 0, 920),
        };

        Assert.Equal(new WindowRect(-1280, 0, 3840, 1080), FocusGeometry.VirtualScreenBounds(bounds));
    }

    [Fact]
    public void VirtualScreenBounds_Empty_IsEmptyRect()
    {
        Assert.Equal(new WindowRect(0, 0, 0, 0), FocusGeometry.VirtualScreenBounds(Array.Empty<WindowRect>()));
    }

    [Fact]
    public void MonitorsToDim_SingleMonitor_ReturnsNone()
    {
        var monitors = new[] { Monitor(@"\\.\DISPLAY1", 0, 0, 1920, 1080) };
        Assert.Empty(FocusGeometry.MonitorsToDim(monitors, @"\\.\DISPLAY1"));
    }

    [Fact]
    public void MonitorsToDim_ReturnsAllExceptActive()
    {
        var monitors = new[]
        {
            Monitor(@"\\.\DISPLAY1", 0, 0, 1920, 1080),
            Monitor(@"\\.\DISPLAY2", 1920, 0, 3840, 1080),
            Monitor(@"\\.\DISPLAY3", -1280, 0, 0, 1024),
        };

        var dim = FocusGeometry.MonitorsToDim(monitors, @"\\.\DISPLAY2");

        Assert.Equal(new[] { @"\\.\DISPLAY1", @"\\.\DISPLAY3" }, dim.Select(m => m.DeviceName).ToArray());
    }

    [Fact]
    public void MonitorsToDim_UnknownActive_ReturnsAll()
    {
        var monitors = new[] { Monitor(@"\\.\DISPLAY1", 0, 0, 1920, 1080) };
        Assert.Single(FocusGeometry.MonitorsToDim(monitors, null));
    }

    [Theory]
    [InlineData(0, 128, 4, new byte[] { 32, 64, 96, 128 })]
    [InlineData(128, 0, 4, new byte[] { 96, 64, 32, 0 })]
    [InlineData(255, 255, 8, new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 })]
    [InlineData(10, 200, 0, new byte[] { 200 })]
    public void FadeAlphaSteps_Interpolates(byte from, byte to, int steps, byte[] expected)
    {
        Assert.Equal(expected, FocusGeometry.FadeAlphaSteps(from, to, steps));
    }
}
