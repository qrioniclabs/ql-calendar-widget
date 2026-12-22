using Qrionic.CalendarWidget.Core.Input;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.Core.Tests;

public class HotkeyTests
{
    private static readonly HotkeyNames German = new("Strg", "Alt", "Umschalt", "Win");

    [Theory]
    [InlineData("Ctrl+Alt+K", "Ctrl+Alt+K")]
    [InlineData(" strg + alt + k ", "Ctrl+Alt+K")]
    [InlineData("Alt+Control+K", "Ctrl+Alt+K")]
    [InlineData("Win+Shift+F5", "Shift+Win+F5")]
    [InlineData("F10", "F10")]
    [InlineData("f24", "F24")]
    [InlineData("Pause", "Pause")]
    [InlineData("ScrollLock", "ScrollLock")]
    [InlineData("Shift+F9", "Shift+F9")]
    [InlineData("Ctrl+Num7", "Ctrl+Num7")]
    [InlineData("Ctrl+Shift+PageUp", "Ctrl+Shift+PageUp")]
    [InlineData("Win+Alt+1", "Alt+Win+1")]
    public void Parses_and_formats_valid_shortcuts(string text, string expected)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(expected, hotkey.ToString());
        Assert.True(Hotkey.TryParse(hotkey.ToString(), out var again));
        Assert.Equal(hotkey, again);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("K")]                // would trigger while typing
    [InlineData("Shift+K")]          // capital letter
    [InlineData("Space")]
    [InlineData("Shift+Space")]
    [InlineData("Ctrl+Ctrl+K")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Hyper+K")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Alt+Ä")]
    [InlineData("Ctrl+Alt+Enter")]
    [InlineData("+")]
    public void Rejects_invalid_shortcuts(string? text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Shortcut_is_off_by_default() => Assert.Equal(string.Empty, new AppSettings().Hotkey);

    [Fact]
    public void Formats_with_localized_modifier_names() =>
        Assert.Equal("Strg+Alt+Umschalt+K", new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x4B).Format(German));

    [Theory]
    [InlineData(0x10, true)]
    [InlineData(0xA2, true)]
    [InlineData(0x5B, true)]
    [InlineData(0x4B, false)]
    [InlineData(0x79, false)]
    public void Recognizes_modifier_keys(int key, bool expected) => Assert.Equal(expected, Hotkey.IsModifierKey(key));

    [Theory]
    [InlineData("Ctrl+Alt+K", "Ctrl+Alt+K")]
    [InlineData("strg+alt+c", "Ctrl+Alt+C")]
    [InlineData("", "")]
    [InlineData("nonsense", "")]
    [InlineData("K", "")]
    public void Normalizer_keeps_valid_shortcuts_and_repairs_broken_ones(string stored, string expected)
    {
        var settings = new AppSettings { Hotkey = stored };
        SettingsNormalizer.Normalize(settings);
        Assert.Equal(expected, settings.Hotkey);
    }

    [Fact]
    public void Missing_shortcut_in_old_settings_files_means_off()
    {
        var settings = new AppSettings { Hotkey = null! };
        SettingsNormalizer.Normalize(settings);
        Assert.Equal(string.Empty, settings.Hotkey);
    }
}
