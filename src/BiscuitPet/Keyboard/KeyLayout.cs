namespace BiscuitPet.Keyboard;

public sealed record KeyDefinition(
    string Code,
    string Label,
    float X,
    float Y,
    float Width,
    float Height);

public sealed class KeyboardLayout
{
    private const float UnitWidth = 0.05f;
    private const float KeyGap = 0.003f;
    private const float KeyHeight = 0.085f;
    private const float MainRightEdge = 0.812f;
    private const float NavigationLeftEdge = 0.842f;

    public IReadOnlyList<KeyDefinition> Keys { get; }

    public KeyboardLayout()
    {
        Keys = CreateKeys().AsReadOnly();
    }

    public KeyDefinition? FindByCode(string code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        foreach (var key in Keys)
        {
            if (string.Equals(key.Code, code, StringComparison.Ordinal))
            {
                return key;
            }
        }

        return null;
    }

    public KeyDefinition? FindByVirtualKey(int virtualKey)
    {
        var code = MapVirtualKey(virtualKey);
        return code is null ? null : FindByCode(code);
    }

    private static List<KeyDefinition> CreateKeys()
    {
        var keys = new List<KeyDefinition>();

        Add(keys, "Esc", "Esc", 0.023f, 0.025f, 0.0625f, 0.065f);
        float[] functionKeyPositions =
        [
            0.120f, 0.183f, 0.246f, 0.309f,
            0.412f, 0.475f, 0.538f, 0.601f,
            0.704f, 0.767f, 0.830f, 0.893f
        ];
        for (var index = 0; index < functionKeyPositions.Length; index++)
        {
            var number = index + 1;
            Add(keys, $"F{number}", $"F{number}", functionKeyPositions[index], 0.025f, UnitWidth, 0.065f);
        }

        AddRow(keys, 0.130f,
            ("Backquote", "`", 1),
            ("Digit1", "1", 1), ("Digit2", "2", 1), ("Digit3", "3", 1),
            ("Digit4", "4", 1), ("Digit5", "5", 1), ("Digit6", "6", 1),
            ("Digit7", "7", 1), ("Digit8", "8", 1), ("Digit9", "9", 1),
            ("Digit0", "0", 1), ("Minus", "-", 1), ("Equal", "=", 1),
            ("Backspace", "Backspace", 2));

        AddRow(keys, 0.225f,
            ("Tab", "Tab", 1.5f),
            ("KeyQ", "Q", 1), ("KeyW", "W", 1), ("KeyE", "E", 1),
            ("KeyR", "R", 1), ("KeyT", "T", 1), ("KeyY", "Y", 1),
            ("KeyU", "U", 1), ("KeyI", "I", 1), ("KeyO", "O", 1), ("KeyP", "P", 1),
            ("BracketLeft", "[", 1), ("BracketRight", "]", 1),
            ("Backslash", "\\", 1.5f));

        AddRow(keys, 0.320f,
            ("CapsLock", "Caps Lock", 1.75f),
            ("KeyA", "A", 1), ("KeyS", "S", 1), ("KeyD", "D", 1),
            ("KeyF", "F", 1), ("KeyG", "G", 1), ("KeyH", "H", 1),
            ("KeyJ", "J", 1), ("KeyK", "K", 1), ("KeyL", "L", 1),
            ("Semicolon", ";", 1), ("Quote", "'", 1),
            ("Enter", "Enter", 2.25f));

        AddRow(keys, 0.415f,
            ("ShiftLeft", "Left Shift", 2.25f),
            ("KeyZ", "Z", 1), ("KeyX", "X", 1), ("KeyC", "C", 1),
            ("KeyV", "V", 1), ("KeyB", "B", 1), ("KeyN", "N", 1), ("KeyM", "M", 1),
            ("Comma", ",", 1), ("Period", ".", 1), ("Slash", "/", 1),
            ("ShiftRight", "Right Shift", 2.75f));

        AddRow(keys, 0.510f,
            ("ControlLeft", "Left Ctrl", 1.25f),
            ("MetaLeft", "Left Win", 1.25f),
            ("AltLeft", "Left Alt", 1.25f),
            ("Space", "Space", 6.25f),
            ("AltRight", "Right Alt", 1.25f),
            ("MetaRight", "Right Win", 1.25f),
            ("ContextMenu", "Menu", 1.25f),
            ("ControlRight", "Right Ctrl", 1.25f));

        AddNavigationRow(keys, 0.415f, "Insert", "Home", "PageUp");
        AddNavigationRow(keys, 0.510f, "Delete", "End", "PageDown");
        Add(keys, "ArrowUp", "↑", NavigationX(1), 0.605f, UnitWidth, KeyHeight);
        Add(keys, "ArrowLeft", "←", NavigationX(0), 0.700f, UnitWidth, KeyHeight);
        Add(keys, "ArrowDown", "↓", NavigationX(1), 0.700f, UnitWidth, KeyHeight);
        Add(keys, "ArrowRight", "→", NavigationX(2), 0.700f, UnitWidth, KeyHeight);

        return keys;
    }

    private static void AddRow(
        List<KeyDefinition> keys,
        float y,
        params (string Code, string Label, float Units)[] rowKeys)
    {
        var rowWidth = rowKeys.Sum(key => key.Units * UnitWidth)
            + (rowKeys.Length - 1) * KeyGap;
        var x = MainRightEdge - rowWidth;

        foreach (var (code, label, units) in rowKeys)
        {
            Add(keys, code, label, x, y, units * UnitWidth, KeyHeight);
            x += units * UnitWidth + KeyGap;
        }
    }

    private static void AddNavigationRow(List<KeyDefinition> keys, float y, params string[] codes)
    {
        for (var column = 0; column < codes.Length; column++)
        {
            Add(keys, codes[column], codes[column], NavigationX(column), y, UnitWidth, KeyHeight);
        }
    }

    private static float NavigationX(int column) => NavigationLeftEdge + column * (UnitWidth + KeyGap);

    private static void Add(
        List<KeyDefinition> keys,
        string code,
        string label,
        float x,
        float y,
        float width,
        float height)
    {
        keys.Add(new KeyDefinition(code, label, x, y, width, height));
    }

    private static string? MapVirtualKey(int virtualKey) => virtualKey switch
    {
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x1B => "Esc",
        0x14 => "CapsLock",
        0x20 => "Space",
        0x10 or 0xA0 => "ShiftLeft",
        0xA1 => "ShiftRight",
        0x11 or 0xA2 => "ControlLeft",
        0xA3 => "ControlRight",
        0x12 or 0xA4 => "AltLeft",
        0xA5 => "AltRight",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "ArrowLeft",
        0x26 => "ArrowUp",
        0x27 => "ArrowRight",
        0x28 => "ArrowDown",
        0x2D => "Insert",
        0x2E => "Delete",
        0xBA => "Semicolon",
        0xBB => "Equal",
        0xBC => "Comma",
        0xBD => "Minus",
        0xBE => "Period",
        0xBF => "Slash",
        0xC0 => "Backquote",
        0xDB => "BracketLeft",
        0xDC => "Backslash",
        0xDD => "BracketRight",
        0xDE => "Quote",
        >= 0x30 and <= 0x39 => $"Digit{(char)virtualKey}",
        >= 0x41 and <= 0x5A => $"Key{(char)virtualKey}",
        >= 0x70 and <= 0x7B => $"F{virtualKey - 0x6F}",
        _ => null
    };
}
