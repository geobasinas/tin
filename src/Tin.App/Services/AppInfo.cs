using System.Reflection;

namespace Tin.Services;

internal static class AppInfo
{
    public const string Name = "Tin";

    public static Version Version { get; } = typeof(AppInfo).Assembly.GetName().Version ?? new Version(1, 0, 0);

    public static string VersionText => Version.ToString(3);

    /// <summary>
    /// The single address the update check may contact. It is set at build time
    /// (<c>-p:TinUpdateUrl=https://…</c>); when empty, Tin contains no reachable network code path at all.
    /// </summary>
    public static Uri? UpdateUrl { get; } = ReadUpdateUrl();

    public static string ExecutablePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Tin.exe");

    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Assets", "Tin.ico");

    private static Uri? ReadUpdateUrl()
    {
        var value = typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "TinUpdateUrl")?.Value;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri : null;
    }
}
