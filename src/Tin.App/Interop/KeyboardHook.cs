using Tin.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tin.Interop;

/// <summary>
/// Low-level keyboard hook that feeds the double-Shift detector.
/// Privacy: the callback only decides "is this a Shift key or not". It never stores, buffers or
/// logs a key code, and it does nothing at all while disabled. It runs on its own thread so a
/// busy UI can never delay the user's typing.
/// </summary>
internal sealed unsafe class KeyboardHook : IDisposable
{
    private const uint VkShift = 0x10, VkLeftShift = 0xA0, VkRightShift = 0xA1;

    private readonly DoubleShiftDetector _detector;
    private readonly Action _triggered;
    private readonly HOOKPROC _callback;
    private Thread? _thread;
    private uint _threadId;
    private volatile bool _enabled;

    /// <param name="triggered">Called on the hook thread; must return immediately.</param>
    public KeyboardHook(DoubleShiftDetector detector, Action triggered)
    {
        _detector = detector;
        _triggered = triggered;
        _callback = Callback;
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (!value) _detector.Reset();
            _enabled = value;
        }
    }

    public TimeSpan Interval { set => _detector.Interval = value; }

    public void Start()
    {
        if (_thread is not null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "Tin keyboard hook" };
        _thread.Start();
    }

    private void Run()
    {
        _threadId = PInvoke.GetCurrentThreadId();
        using var hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _callback, PInvoke.GetModuleHandle((string?)null!), 0);
        if (hook.IsInvalid) return;
        while (PInvoke.GetMessage(out _, default, 0, 0).Value > 0) { }
    }

    private LRESULT Callback(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0 && _enabled)
        {
            var key = (KBDLLHOOKSTRUCT*)lParam.Value;
            if (key->dwExtraInfo != InputSender.Marker) // ignore the Ctrl+C / Ctrl+V Tin sends itself
            {
                var message = (uint)wParam.Value;
                var down = message is PInvoke.WM_KEYDOWN or PInvoke.WM_SYSKEYDOWN;
                switch (key->vkCode)
                {
                    case VkShift or VkLeftShift: Shift(ShiftSide.Left, down, key->time); break;
                    case VkRightShift: Shift(ShiftSide.Right, down, key->time); break;
                    default: _detector.OnOtherKey(); break;
                }
            }
        }
        return PInvoke.CallNextHookEx(default(HHOOK), code, wParam, lParam);
    }

    private void Shift(ShiftSide side, bool down, uint time)
    {
        if (down) _detector.OnShiftDown(side, time);
        else if (_detector.OnShiftUp(side, time)) _triggered();
    }

    public void Dispose()
    {
        _enabled = false;
        if (_threadId != 0) PInvoke.PostThreadMessage(_threadId, PInvoke.WM_QUIT, 0, 0);
        _thread = null;
    }
}
