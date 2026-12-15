using Tin.Core.Input;
using Tin.Core.Model;
using Tin.Core.Search;
using Tin.Core.Settings;
using Tin.Core.Text;
using Tin.Core.Updates;

namespace Tin.Tests;

public class MiscTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Space", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20)]
    [InlineData("ctrl + shift + k", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 0x4B)]
    [InlineData("Win+Alt+F12", HotkeyModifiers.Win | HotkeyModifiers.Alt, 0x7B)]
    public void Hotkeys_parse_and_format(string text, HotkeyModifiers modifiers, int vk)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(new Hotkey(modifiers, vk), hotkey);
        Assert.True(Hotkey.TryParse(hotkey.ToString(), out var again));
        Assert.Equal(hotkey, again);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Space")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Nope")]
    public void Invalid_hotkeys_are_rejected(string text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Links_are_found_and_trailing_punctuation_is_left_out()
    {
        var segments = LinkFinder.Split("See https://example.com/a(b), then www.test.org. Done");
        Assert.Equal(
            ["See ", "https://example.com/a(b)", ", then ", "www.test.org", ". Done"],
            segments.Select(s => s.Text));
        Assert.Equal("https://example.com/a(b)", segments[1].Link!.ToString());
        Assert.Equal("https://www.test.org/", segments[3].Link!.ToString());
        Assert.Null(LinkFinder.FirstLink("no links here"));
    }

    [Fact]
    public void Search_matches_every_word_across_all_lists()
    {
        var document = new TinDocument(
        [
            TinList.Create("Inbox", [TinItem.Create("Retry with backoff"), TinItem.Create("Other")]),
            TinList.Create("Work", [TinItem.Create("note", source: new ItemSource("Chrome", "Retry strategies", "https://backoff.example", null))]),
        ]);
        var hits = ItemSearch.Find(document, "RETRY backoff");
        Assert.Equal(["Inbox", "Work"], hits.Select(h => h.List.Name));
        Assert.Empty(ItemSearch.Find(document, "  "));
        Assert.Empty(ItemSearch.Find(document, "retry missing"));
    }

    [Fact]
    public void Settings_have_safe_defaults_and_round_trip()
    {
        using var temp = new TempFolder();
        var store = new SettingsStore(temp.File("settings.json"));
        var settings = store.Load();
        Assert.Equal(TriggerMode.DoubleShift, settings.Trigger);
        Assert.Equal(300, settings.DoubleShiftIntervalMs);
        Assert.False(settings.FirstRunCompleted);
        Assert.Null(settings.ActiveHotkey);
        Assert.True(settings.IsIgnored(@"C:\Program Files\1Password\1password.EXE"));
        Assert.False(settings.IsIgnored("notepad.exe"));

        settings.Trigger = TriggerMode.Both;
        settings.IgnoredApps.Add("game");
        store.Save(settings);
        var loaded = store.Load();
        Assert.Equal(Hotkey.Default, loaded.ActiveHotkey);
        Assert.True(loaded.IsIgnored("Game.exe"));

        File.WriteAllText(store.Path, "{ not json");
        Assert.Equal(TriggerMode.DoubleShift, store.Load().Trigger);
    }

    [Fact]
    public void Update_manifest_is_compared_with_the_current_version()
    {
        var info = UpdateChecker.Parse("""{ "version": "v1.2.0", "url": "https://example.com/tin" }""", new Version(1, 1, 0));
        Assert.True(info!.IsNewer);
        Assert.Equal("https://example.com/tin", info.DownloadPage!.ToString());
        Assert.False(UpdateChecker.Parse("""{ "version": "1.0.0", "url": "http://insecure" }""", new Version(1, 1, 0))!.IsNewer);
        Assert.Null(UpdateChecker.Parse("""{ "version": "1.0.0", "url": "http://insecure" }""", new Version(1, 1, 0))!.DownloadPage);
        Assert.Null(UpdateChecker.Parse("<html>", new Version(1, 0)));
        Assert.Null(UpdateChecker.Parse("""{ "version": 2 }""", new Version(1, 0)));
        Assert.Null(UpdateChecker.Parse("""{ "version": "2.0", "url": { } }""", new Version(1, 0))!.DownloadPage);
    }
}
