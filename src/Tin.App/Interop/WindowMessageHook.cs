using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace Tin.Interop;

/// <summary>Lets code see the Win32 messages of a WinUI window (hotkey, tray icon callbacks).</summary>
internal sealed class WindowMessageHook : IDisposable
{
    public delegate bool Handler(uint message, WPARAM wParam, LPARAM lParam);

    private readonly HWND _window;
    private readonly SUBCLASSPROC _proc;
    private readonly List<Handler> _handlers = [];

    public WindowMessageHook(HWND window)
    {
        _window = window;
        _proc = Proc;
        PInvoke.SetWindowSubclass(window, _proc, 1, 0);
    }

    public HWND Window => _window;

    /// <summary>Adds a handler. Return true from it to mark the message as handled.</summary>
    public void Add(Handler handler) => _handlers.Add(handler);

    private LRESULT Proc(HWND hWnd, uint message, WPARAM wParam, LPARAM lParam, nuint id, nuint data)
    {
        foreach (var handler in _handlers)
            if (handler(message, wParam, lParam)) return (LRESULT)0;
        return PInvoke.DefSubclassProc(hWnd, message, wParam, lParam);
    }

    public void Dispose() => PInvoke.RemoveWindowSubclass(_window, _proc, 1);
}
