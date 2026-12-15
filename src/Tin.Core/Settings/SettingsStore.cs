using System.Text.Json;
using Tin.Core.Storage;

namespace Tin.Core.Settings;

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Path { get; } = path;

    public TinSettings Load()
    {
        try
        {
            var text = AtomicFile.ReadAllTextOrNull(Path);
            if (text is not null && JsonSerializer.Deserialize<TinSettings>(text, Options) is { } settings)
            {
                settings.IgnoredApps ??= [];
                return settings;
            }
        }
        catch (JsonException) { }
        catch (IOException) { }
        return new TinSettings();
    }

    public void Save(TinSettings settings) =>
        AtomicFile.WriteAllText(Path, JsonSerializer.Serialize(settings, Options));
}
