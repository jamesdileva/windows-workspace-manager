using WindowsWorkspaceManager.Core.Hotkeys;

namespace WindowsWorkspaceManager.Core.Tests;

public class HotkeyChordTests
{
    [Theory]
    [InlineData("Ctrl+Alt+T", HotkeyModifiers.Control | HotkeyModifiers.Alt, 'T')]
    [InlineData("ctrl+alt+g", HotkeyModifiers.Control | HotkeyModifiers.Alt, 'G')]
    [InlineData(" Control + Shift + 3 ", HotkeyModifiers.Control | HotkeyModifiers.Shift, '3')]
    [InlineData("Win+5", HotkeyModifiers.Windows, '5')]
    [InlineData("Alt+F4", HotkeyModifiers.Alt, (uint)0x73)] // VK_F4
    [InlineData("Ctrl+Space", HotkeyModifiers.Control, (uint)0x20)]
    public void TryParse_ValidChords(string text, HotkeyModifiers expectedModifiers, uint expectedKey)
    {
        Assert.True(HotkeyChord.TryParse(text, out var chord));
        Assert.NotNull(chord);
        Assert.Equal(expectedModifiers, chord!.Modifiers);
        Assert.Equal(expectedKey, chord.VirtualKeyCode);
    }

    [Theory]
    [InlineData("Ctrl+Alt+T", "Ctrl+Alt+T")]
    [InlineData("alt+control+t", "Ctrl+Alt+T")] // order normalised
    [InlineData("shift+win+f5", "Shift+Win+F5")]
    [InlineData("Ctrl+1", "Ctrl+1")]
    public void Display_IsNormalised(string text, string expected)
    {
        Assert.True(HotkeyChord.TryParse(text, out var chord));
        Assert.Equal(expected, chord!.Display);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+Alt")] // modifier only, no key
    [InlineData("Ctrl+T+G")] // two keys
    [InlineData("Banana")]
    [InlineData("Ctrl+UnknownKey")]
    public void TryParse_RejectsInvalidChords(string? text)
    {
        Assert.False(HotkeyChord.TryParse(text, out var chord));
        Assert.Null(chord);
    }

    [Fact]
    public void Parse_ThrowsOnInvalid()
    {
        Assert.Throws<FormatException>(() => HotkeyChord.Parse("nope!"));
    }
}
