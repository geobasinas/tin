using System.Text.Json.Serialization;
using Tin.Core.Input;

namespace Tin.Core.Settings;

public enum TriggerMode { DoubleShift, Hotkey, Both }

public enum ThemeChoice { System, Light, Dark }

/// <summary>User preferences, stored as JSON in %AppData%\Tin.</summary>
public sealed class TinSettings
{
    public const int MinIntervalMs = 150;
    public const int MaxIntervalMs = 800;

    [JsonConverter(typeof(JsonStringEnumConverter<TriggerMode>))]
    public TriggerMode Trigger { get; set; } = TriggerMode.DoubleShift;

    public int DoubleShiftIntervalMs { get; set; } = 300;

    public string Hotkey { get; set; } = Input.Hotkey.Default.ToString();

    /// <summary>Full path of the notes file. Null means the default under %AppData%\Tin.</summary>
    public string? NotesPath { get; set; }

    public bool CaptureSourceDetails { get; set; } = true;

    public bool RestoreFocusOnClose { get; set; } = true;

    [JsonConverter(typeof(JsonStringEnumConverter<ThemeChoice>))]
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;

    /// <summary>Executable names (for example "1Password.exe") in which the trigger does nothing.</summary>
    public List<string> IgnoredApps { get; set; } = ["1Password.exe", "KeePass.exe", "KeePassXC.exe", "Bitwarden.exe"];

    public bool FirstRunCompleted { get; set; }

    public bool DoneExpanded { get; set; }

    public string? LastList { get; set; }

    public string? LicenceKey { get; set; }

    [JsonIgnore]
    public TimeSpan DoubleShiftInterval =>
        TimeSpan.FromMilliseconds(Math.Clamp(DoubleShiftIntervalMs, MinIntervalMs, MaxIntervalMs));

    [JsonIgnore]
    public bool DoubleShiftEnabled => Trigger is TriggerMode.DoubleShift or TriggerMode.Both;

    [JsonIgnore]
    public Hotkey? ActiveHotkey =>
        Trigger is TriggerMode.Hotkey or TriggerMode.Both && Input.Hotkey.TryParse(Hotkey, out var hotkey) ? hotkey : null;

    public bool IsIgnored(string? executableName) =>
        !string.IsNullOrEmpty(executableName) &&
        IgnoredApps.Any(a => string.Equals(NormalizeApp(a), NormalizeApp(executableName), StringComparison.OrdinalIgnoreCase));

    public static string NormalizeApp(string name)
    {
        var file = Path.GetFileName(name.Trim().Trim('"'));
        return file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file : file + ".exe";
    }
}
