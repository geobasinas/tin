using System.Collections.Concurrent;
using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tin.Interop;

/// <summary>The window the user was working in when the trigger fired.</summary>
internal sealed record ForegroundApp(HWND Window, uint ProcessId, string ExeName, string AppName, string Title, bool IsElevated)
{
    private static readonly ConcurrentDictionary<string, string> AppNames = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] Browsers =
        ["chrome", "msedge", "firefox", "brave", "vivaldi", "opera", "opera_gx", "arc", "zen", "chromium", "librewolf", "waterfox", "thorium"];

    public bool IsBrowser => Browsers.Contains(Path.GetFileNameWithoutExtension(ExeName), StringComparer.OrdinalIgnoreCase);

    public bool IsOwnProcess => ProcessId == (uint)Environment.ProcessId;

    public static ForegroundApp? Capture()
    {
        var window = PInvoke.GetForegroundWindow();
        if (window.IsNull) return null;
        PInvoke.GetWindowThreadProcessId(window, out var processId);
        var (path, elevated) = QueryProcess(processId);
        var exe = path is null ? "" : Path.GetFileName(path);
        return new ForegroundApp(window, processId, exe, FriendlyName(path), NativeWindow.GetTitle(window), elevated);
    }

    private static unsafe (string? Path, bool Elevated) QueryProcess(uint processId)
    {
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid) return (null, true);

        string? path = null;
        Span<char> buffer = stackalloc char[1024];
        var length = (uint)buffer.Length;
        if (PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length))
            path = buffer[..(int)length].ToString();

        // A process running as administrator refuses token access to a normal process.
        if (!PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token)) return (path, !Environment.IsPrivilegedProcess);
        using (token)
        {
            TOKEN_ELEVATION elevation = default;
            var ok = PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint)sizeof(TOKEN_ELEVATION), out _);
            return (path, ok && elevation.TokenIsElevated != 0 && !Environment.IsPrivilegedProcess);
        }
    }

    private static string FriendlyName(string? path)
    {
        if (path is null) return "";
        return AppNames.GetOrAdd(path, static p =>
        {
            try
            {
                var description = FileVersionInfo.GetVersionInfo(p).FileDescription;
                if (!string.IsNullOrWhiteSpace(description)) return description.Trim();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Path.GetFileNameWithoutExtension(p);
        });
    }
}
