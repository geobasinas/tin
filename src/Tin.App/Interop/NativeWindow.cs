using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tin.Interop;

internal readonly record struct MonitorArea(int Left, int Top, int Width, int Height, double Scale);

/// <summary>Small helpers over window handles.</summary>
internal static class NativeWindow
{
    public static string GetTitle(HWND window)
    {
        Span<char> buffer = stackalloc char[512];
        var length = PInvoke.GetWindowText(window, buffer);
        return length > 0 ? buffer[..length].ToString() : "";
    }

    public static string GetClassName(HWND window)
    {
        Span<char> buffer = stackalloc char[256];
        var length = PInvoke.GetClassName(window, buffer);
        return length > 0 ? buffer[..length].ToString() : "";
    }

    /// <summary>Keeps a window out of the taskbar and Alt+Tab.</summary>
    public static void MakeToolWindow(HWND window)
    {
        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style = (style | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) & ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
        PInvoke.SetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (nint)style);
    }

    /// <summary>Work area and scale of the monitor showing <paramref name="window"/>.</summary>
    public static MonitorArea GetMonitorArea(HWND window)
    {
        var monitor = PInvoke.MonitorFromWindow(window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        var info = new MONITORINFO { cbSize = (uint)System.Runtime.CompilerServices.Unsafe.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(monitor, ref info);
        var scale = 1.0;
        if (PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded && dpi > 0) scale = dpi / 96.0;
        var work = info.rcWork;
        return new MonitorArea(work.left, work.top, work.right - work.left, work.bottom - work.top, scale);
    }

    /// <summary>Gives a window keyboard focus even though Tin is a background app.</summary>
    public static bool Activate(HWND window)
    {
        if (window.IsNull || !PInvoke.IsWindow(window)) return false;
        if (PInvoke.IsIconic(window)) PInvoke.ShowWindow(window, SHOW_WINDOW_CMD.SW_RESTORE);
        if (PInvoke.SetForegroundWindow(window) && PInvoke.GetForegroundWindow() == window) return true;

        // Windows only lets the foreground thread hand over focus, so borrow its input queue for a moment.
        var foreground = PInvoke.GetForegroundWindow();
        var foregroundThread = foreground.IsNull ? 0 : PInvoke.GetWindowThreadProcessId(foreground);
        var thisThread = PInvoke.GetCurrentThreadId();
        if (foregroundThread != 0 && foregroundThread != thisThread)
        {
            PInvoke.AttachThreadInput(thisThread, foregroundThread, true);
            try { PInvoke.SetForegroundWindow(window); }
            finally { PInvoke.AttachThreadInput(thisThread, foregroundThread, false); }
            if (PInvoke.GetForegroundWindow() == window) return true;
        }

        // Last resort, for when no window is in the foreground at all (for example on the bare desktop):
        // Windows grants the right to take focus to the process that sent the most recent input.
        InputSender.TapAlt();
        return PInvoke.SetForegroundWindow(window) && PInvoke.GetForegroundWindow() == window;
    }

    /// <summary>True when the focused control is a classic Win32 password box.</summary>
    public static bool IsPasswordEditFocused(HWND window)
    {
        var thread = PInvoke.GetWindowThreadProcessId(window);
        var info = new GUITHREADINFO { cbSize = (uint)System.Runtime.CompilerServices.Unsafe.SizeOf<GUITHREADINFO>() };
        if (thread == 0 || !PInvoke.GetGUIThreadInfo(thread, ref info) || info.hwndFocus.IsNull) return false;
        var style = (uint)PInvoke.GetWindowLongPtr(info.hwndFocus, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        return (style & PInvoke.ES_PASSWORD) != 0 && GetClassName(info.hwndFocus).Contains("Edit", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Executable names of apps that currently have a visible top-level window.</summary>
    public static IReadOnlyList<string> RunningAppNames()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                if (process.MainWindowHandle != 0 && process.Id != Environment.ProcessId) names.Add(process.ProcessName + ".exe");
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); }
        }
        return [.. names];
    }
}
