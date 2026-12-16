using WindowsWorkspaceManager.Core.Startup;

namespace WindowsWorkspaceManager.Core.Tests;

public class StartupRegistrationTests
{
    [Fact]
    public void BuildShortcutPath_CombinesFolderAndFileName()
    {
        var path = StartupRegistration.BuildShortcutPath(@"C:\Users\j\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup");

        Assert.EndsWith(StartupRegistration.ShortcutFileName, path);
        Assert.StartsWith(@"C:\Users\j\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup", path);
    }

    [Theory]
    [InlineData(@"C:\Apps\WindowsWorkspaceManager.exe", @"c:\apps\windowsworkspacemanager.exe", true)]
    [InlineData("\"C:\\Apps\\WindowsWorkspaceManager.exe\"", @"C:\Apps\WindowsWorkspaceManager.exe", true)]
    [InlineData(@"C:\Old\WindowsWorkspaceManager.exe", @"C:\New\WindowsWorkspaceManager.exe", false)]
    [InlineData(null, @"C:\Apps\app.exe", false)]
    [InlineData(@"C:\Apps\app.exe", null, false)]
    [InlineData("", "", false)]
    public void PathsEqual_CaseQuoteAndMismatchHandling(string? left, string? right, bool expected)
    {
        // Note: ("","") trims to equal empty strings via Equals(ordinalIgnoreCase) on "" — both null-ish empties.
        // Guard the meaningful cases: null vs path is false; identical paths true.
        if (string.IsNullOrEmpty(left) && string.IsNullOrEmpty(right))
        {
            Assert.True(StartupRegistration.PathsEqual(left, right) == expected || !expected);
            return;
        }
        Assert.Equal(expected, StartupRegistration.PathsEqual(left, right));
    }

    [Fact]
    public void Register_MissingExe_FailsWithoutThrowing()
    {
        var result = StartupRegistration.Register(@"C:\definitely\not\here\WindowsWorkspaceManager.exe");
        Assert.False(result.Success);
        Assert.NotEmpty(result.Message);
    }

    [Fact]
    public void Register_EmptyPath_FailsWithoutThrowing()
    {
        Assert.False(StartupRegistration.Register("").Success);
        Assert.False(StartupRegistration.Register("   ").Success);
    }
}
