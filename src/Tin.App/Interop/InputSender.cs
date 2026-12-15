using System.Runtime.CompilerServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tin.Interop;

/// <summary>Sends the two key chords Tin needs: Ctrl+C for the copy fallback and Ctrl+V for paste-into-previous-app.</summary>
internal static class InputSender
{
    /// <summary>Tag on injected keys so the keyboard hook can ignore them.</summary>
    public const nuint Marker = 0x54494E;

    public static void SendCopy() => SendChord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_C);

    public static void SendPaste() => SendChord(VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_V);

    public static void TapAlt()
    {
        ReadOnlySpan<INPUT> inputs = [Key(VIRTUAL_KEY.VK_MENU, false), Key(VIRTUAL_KEY.VK_MENU, true)];
        PInvoke.SendInput(inputs, Unsafe.SizeOf<INPUT>());
    }

    private static void SendChord(VIRTUAL_KEY modifier, VIRTUAL_KEY key)
    {
        ReadOnlySpan<INPUT> inputs = [Key(modifier, false), Key(key, false), Key(key, true), Key(modifier, true)];
        PInvoke.SendInput(inputs, Unsafe.SizeOf<INPUT>());
    }

    private static INPUT Key(VIRTUAL_KEY key, bool up)
    {
        var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
        input.Anonymous.ki = new KEYBDINPUT
        {
            wVk = key,
            dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0,
            dwExtraInfo = Marker,
        };
        return input;
    }

    /// <summary>Waits until Shift, Ctrl, Alt and Win are all up, so a sent chord is not combined with them.</summary>
    public static bool WaitForModifiersReleased(int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (AnyModifierDown())
        {
            if (Environment.TickCount64 > deadline) return false;
            Thread.Sleep(5);
        }
        return true;
    }

    private static bool AnyModifierDown()
    {
        ReadOnlySpan<VIRTUAL_KEY> keys = [VIRTUAL_KEY.VK_SHIFT, VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_MENU, VIRTUAL_KEY.VK_LWIN, VIRTUAL_KEY.VK_RWIN];
        foreach (var key in keys)
            if (PInvoke.GetAsyncKeyState((int)key) < 0) return true;
        return false;
    }
}
