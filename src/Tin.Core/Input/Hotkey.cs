namespace Tin.Core.Input;

[Flags]
public enum HotkeyModifiers { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

/// <summary>A conventional hotkey such as Ctrl+Alt+Space. <see cref="VirtualKey"/> is a Windows virtual-key code.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    public static readonly Hotkey Default = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20);

    private static readonly (string Name, int Vk)[] Named =
    [
        ("Space", 0x20), ("Tab", 0x09), ("Enter", 0x0D), ("Esc", 0x1B), ("Backspace", 0x08),
        ("Insert", 0x2D), ("Delete", 0x2E), ("Home", 0x24), ("End", 0x23), ("PageUp", 0x21), ("PageDown", 0x22),
        ("Left", 0x25), ("Up", 0x26), ("Right", 0x27), ("Down", 0x28),
        (";", 0xBA), ("=", 0xBB), (",", 0xBC), ("-", 0xBD), (".", 0xBE), ("/", 0xBF), ("`", 0xC0),
        ("[", 0xDB), ("\\", 0xDC), ("]", 0xDD), ("'", 0xDE),
    ];

    public bool IsValid => Modifiers != HotkeyModifiers.None && KeyName(VirtualKey) is not null;

    public static string? KeyName(int vk)
    {
        if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A) return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87) return "F" + (vk - 0x6F);
        foreach (var (name, code) in Named) if (code == vk) return name;
        return null;
    }

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyName(VirtualKey) ?? "?");
        return string.Join('+', parts);
    }

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var modifiers = HotkeyModifiers.None;
        int? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": modifiers |= HotkeyModifiers.Ctrl; continue;
                case "alt": modifiers |= HotkeyModifiers.Alt; continue;
                case "shift": modifiers |= HotkeyModifiers.Shift; continue;
                case "win" or "windows": modifiers |= HotkeyModifiers.Win; continue;
            }
            if (key is not null || ParseKey(part) is not { } vk) return false;
            key = vk;
        }
        if (key is null) return false;
        hotkey = new Hotkey(modifiers, key.Value);
        return hotkey.IsValid;
    }

    private static int? ParseKey(string name)
    {
        if (name.Length == 1 && char.ToUpperInvariant(name[0]) is var c && (c is >= '0' and <= '9' or >= 'A' and <= 'Z')) return c;
        if (name.Length is 2 or 3 && char.ToUpperInvariant(name[0]) == 'F' && int.TryParse(name.AsSpan(1), out var f) && f is >= 1 and <= 24) return 0x6F + f;
        foreach (var (known, vk) in Named) if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase)) return vk;
        return null;
    }
}
