using WindowsWorkspaceManager.Core.Focus;

namespace WindowsWorkspaceManager.Core.Tests;

public class ForegroundClassifierTests
{
    [Theory]
    // class, title, ownProcess -> excluded (suspend dimming)
    [InlineData("Shell_TrayWnd", "", false, true)]
    [InlineData("Shell_SecondaryTrayWnd", "", false, true)]
    [InlineData("Progman", "Program Manager", false, true)]
    [InlineData("WorkerW", "", false, true)]
    [InlineData("TaskbarExtendedUIFlyout", "TaskbarExtendedUIFlyout", false, true)]
    [InlineData("XamlExplorerHostIslandWindow", "", false, true)]
    [InlineData("Windows.UI.Core.CoreWindow", "", false, true)] // Start host (untitled)
    [InlineData("Windows.UI.Core.CoreWindow", "Search", false, true)] // Search host (titled, SearchHost.exe)
    [InlineData("AnyClass", "Any Title", true, true)] // our own windows
    // NOT excluded
    [InlineData("ApplicationFrameWindow", "Calculator", false, false)] // UWP app frame (real Calculator shape)
    [InlineData("Notepad", "Untitled - Notepad", false, false)]
    [InlineData("Chrome_WidgetWin_1", "GitHub - Google Chrome", false, false)]
    [InlineData("CabinetWClass", "Windows - File Explorer", false, false)]
    [InlineData(null, null, false, false)]
    public void IsExcluded(string? className, string? title, bool ownProcess, bool expected)
    {
        Assert.Equal(expected, ForegroundClassifier.IsExcluded(className, title, ownProcess));
    }
}
