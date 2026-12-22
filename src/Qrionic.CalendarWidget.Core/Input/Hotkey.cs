using System.Globalization;

namespace Qrionic.CalendarWidget.Core.Input;

/// <summary>Modifier keys of a hotkey. The values match Win32 <c>MOD_*</c>.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>Names of the modifier keys in the user's language (for example "Strg" in German).</summary>
public sealed record HotkeyNames(string Control, string Alt, string Shift, string Win);

/// <summary>
/// A global keyboard shortcut: modifiers plus one key (Windows virtual-key code). Stored as text
/// such as <c>Ctrl+Alt+K</c>; an empty text means "no shortcut".
/// </summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int Key)
{
    private const int Pause = 0x13;
    private const int ScrollLock = 0x91;
    private const int F1 = 0x70;
    private const int F24 = 0x87;

    private static readonly Dictionary<int, string> s_namedKeys = new()
    {
        [Pause] = "Pause",
        [ScrollLock] = "ScrollLock",
        [0x20] = "Space",
        [0x21] = "PageUp",
        [0x22] = "PageDown",
        [0x23] = "End",
        [0x24] = "Home",
        [0x25] = "Left",
        [0x26] = "Up",
        [0x27] = "Right",
        [0x28] = "Down",
        [0x2D] = "Insert",
        [0x2E] = "Delete",
    };

    private static readonly (HotkeyModifiers Modifier, string Name)[] s_modifierOrder =
    [
        (HotkeyModifiers.Control, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift"),
        (HotkeyModifiers.Win, "Win"),
    ];

    /// <summary>
    /// Whether this can be used as a global shortcut. Keys that type text (letters, digits,
    /// space) need Ctrl, Alt or Win, or typing would trigger the widget. Function keys, Pause and
    /// Scroll Lock work alone.
    /// </summary>
    public bool IsValid =>
        KeyName(Key) is not null
        && (Modifiers & ~(HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win)) == 0
        && (IsStandaloneKey(Key) || (Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0);

    /// <summary>Keys that are allowed without a modifier.</summary>
    public static bool IsStandaloneKey(int key) => key is Pause or ScrollLock or >= F1 and <= F24;

    /// <summary>Virtual-key codes of Shift, Ctrl, Alt and the Windows keys (left, right and generic).</summary>
    public static bool IsModifierKey(int key) => key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or >= 0xA0 and <= 0xA5;

    /// <summary>Parses the stored text. Case and spaces are ignored; "Control" and "Strg" are accepted for Ctrl.</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            var modifier = part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" or "STRG" => HotkeyModifiers.Control,
                "ALT" => HotkeyModifiers.Alt,
                "SHIFT" => HotkeyModifiers.Shift,
                "WIN" or "WINDOWS" => HotkeyModifiers.Win,
                _ => HotkeyModifiers.None,
            };
            if (modifier == HotkeyModifiers.None || (modifiers & modifier) != 0)
            {
                return false;
            }

            modifiers |= modifier;
        }

        var key = KeyFromName(parts[^1]);
        if (key is null)
        {
            return false;
        }

        hotkey = new Hotkey(modifiers, key.Value);
        return hotkey.IsValid;
    }

    /// <summary>The stored form, for example <c>Ctrl+Alt+K</c>.</summary>
    public override string ToString() => Format(new HotkeyNames("Ctrl", "Alt", "Shift", "Win"));

    /// <summary>The form shown to the user, with localized modifier names.</summary>
    public string Format(HotkeyNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var parts = new List<string>(5);
        foreach (var (modifier, _) in s_modifierOrder)
        {
            if ((Modifiers & modifier) != 0)
            {
                parts.Add(modifier switch
                {
                    HotkeyModifiers.Control => names.Control,
                    HotkeyModifiers.Alt => names.Alt,
                    HotkeyModifiers.Shift => names.Shift,
                    _ => names.Win,
                });
            }
        }

        parts.Add(KeyName(Key) ?? "?");
        return string.Join('+', parts);
    }

    /// <summary>The name of a supported key, or null if the key cannot be used.</summary>
    public static string? KeyName(int key) => key switch
    {
        >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39 => ((char)key).ToString(),
        >= F1 and <= F24 => "F" + (key - F1 + 1).ToString(CultureInfo.InvariantCulture),
        >= 0x60 and <= 0x69 => "Num" + (key - 0x60).ToString(CultureInfo.InvariantCulture),
        _ => s_namedKeys.GetValueOrDefault(key),
    };

    private static int? KeyFromName(string name)
    {
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
        {
            return char.ToUpperInvariant(name[0]);
        }

        if (name.Length is 2 or 3 && (name[0] is 'F' or 'f')
            && int.TryParse(name.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 24)
        {
            return F1 + f - 1;
        }

        if (name.Length == 4 && name.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && char.IsAsciiDigit(name[3]))
        {
            return 0x60 + (name[3] - '0');
        }

        foreach (var (key, keyName) in s_namedKeys)
        {
            if (string.Equals(keyName, name, StringComparison.OrdinalIgnoreCase))
            {
                return key;
            }
        }

        return null;
    }
}
