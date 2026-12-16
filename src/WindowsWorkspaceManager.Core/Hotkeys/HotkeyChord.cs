namespace WindowsWorkspaceManager.Core.Hotkeys;

/// <summary>Modifier set for a global hotkey (values mirror Win32 HOT_KEY_MODIFIERS, without the type).</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Windows = 0x0008,
}

/// <summary>
/// A parsed hotkey chord such as <c>Ctrl+Alt+T</c>. Pure logic — parsing and
/// display-name normalisation are unit-tested; registration lives in
/// <see cref="HotkeyService"/>.
/// </summary>
public sealed record HotkeyChord(HotkeyModifiers Modifiers, uint VirtualKeyCode)
{
    public string Display
    {
        get
        {
            var parts = new List<string>(4);
            if ((Modifiers & HotkeyModifiers.Control) != 0) parts.Add("Ctrl");
            if ((Modifiers & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
            if ((Modifiers & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
            if ((Modifiers & HotkeyModifiers.Windows) != 0) parts.Add("Win");
            parts.Add(KeyName(VirtualKeyCode));
            return string.Join("+", parts);
        }
    }

    public static bool TryParse(string? text, out HotkeyChord? chord)
    {
        chord = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var tokens = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0) return false;

        var modifiers = HotkeyModifiers.None;
        uint virtualKey = 0;
        var haveKey = false;

        foreach (var token in tokens)
        {
            switch (token.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "win":
                case "windows":
                case "meta":
                    modifiers |= HotkeyModifiers.Windows;
                    break;
                default:
                    if (haveKey) return false; // two non-modifier keys
                    if (!TryParseKey(token, out virtualKey)) return false;
                    haveKey = true;
                    break;
            }
        }

        if (!haveKey) return false;
        chord = new HotkeyChord(modifiers, virtualKey);
        return true;
    }

    public static HotkeyChord Parse(string text)
        => TryParse(text, out var chord) ? chord! : throw new FormatException($"Invalid hotkey chord: '{text}'");

    private static bool TryParseKey(string token, out uint virtualKey)
    {
        virtualKey = 0;
        if (token.Length == 1)
        {
            var c = char.ToUpperInvariant(token[0]);
            if ((c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9'))
            {
                virtualKey = c;
                return true;
            }
            return false;
        }

        var upper = token.ToUpperInvariant();
        if (upper.StartsWith('F') && int.TryParse(upper[1..], out var f) && f is >= 1 and <= 24)
        {
            virtualKey = (uint)(0x70 + (f - 1)); // VK_F1..VK_F24
            return true;
        }

        virtualKey = upper switch
        {
            "SPACE" => 0x20,
            "TAB" => 0x09,
            "ENTER" or "RETURN" => 0x0D,
            "ESCAPE" or "ESC" => 0x1B,
            "DELETE" or "DEL" => 0x2E,
            "INSERT" => 0x2D,
            "HOME" => 0x24,
            "END" => 0x23,
            "PAGEUP" => 0x21,
            "PAGEDOWN" => 0x22,
            "LEFT" => 0x25,
            "UP" => 0x26,
            "RIGHT" => 0x27,
            "DOWN" => 0x28,
            _ => 0,
        };
        return virtualKey != 0;
    }

    private static string KeyName(uint virtualKey) => virtualKey switch
    {
        >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x70 + 1}",
        0x20 => "Space",
        0x09 => "Tab",
        0x0D => "Enter",
        0x1B => "Esc",
        0x2E => "Del",
        0x2D => "Insert",
        0x24 => "Home",
        0x23 => "End",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        _ => $"VK_{virtualKey:X2}",
    };
}
