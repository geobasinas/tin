namespace Tin.Core.Settings;

public static class AppPaths
{
    public const string NotesFileName = "Tin.md";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tin");

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static string DefaultNotesFile => Path.Combine(DataDirectory, NotesFileName);

    public static string NotesFile(TinSettings settings) =>
        string.IsNullOrWhiteSpace(settings.NotesPath) ? DefaultNotesFile : settings.NotesPath;
}
