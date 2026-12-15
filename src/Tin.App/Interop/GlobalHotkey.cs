using Tin.Core.Input;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tin.Interop;

/// <summary>The conventional hotkey alternative to double Shift, registered with RegisterHotKey.</summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int Id = 0x5449;
    private readonly WindowMessageHook _hook;
    private bool _registered;

    public GlobalHotkey(WindowMessageHook hook, Action pressed)
    {
        _hook = hook;
        hook.Add((message, wParam, _) =>
        {
            if (message != PInvoke.WM_HOTKEY || (int)wParam.Value != Id) return false;
            pressed();
            return true;
        });
    }

    /// <summary>Registers <paramref name="hotkey"/>, or removes the hotkey when null. Returns false if another app owns the combination.</summary>
    public bool Set(Hotkey? hotkey)
    {
        if (_registered) PInvoke.UnregisterHotKey(_hook.Window, Id);
        _registered = false;
        if (hotkey is not { IsValid: true } h) return true;

        var modifiers = HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (h.Modifiers.HasFlag(HotkeyModifiers.Alt)) modifiers |= HOT_KEY_MODIFIERS.MOD_ALT;
        if (h.Modifiers.HasFlag(HotkeyModifiers.Ctrl)) modifiers |= HOT_KEY_MODIFIERS.MOD_CONTROL;
        if (h.Modifiers.HasFlag(HotkeyModifiers.Shift)) modifiers |= HOT_KEY_MODIFIERS.MOD_SHIFT;
        if (h.Modifiers.HasFlag(HotkeyModifiers.Win)) modifiers |= HOT_KEY_MODIFIERS.MOD_WIN;
        _registered = PInvoke.RegisterHotKey(_hook.Window, Id, modifiers, (uint)h.VirtualKey);
        return _registered;
    }

    public void Dispose() => Set(null);
}
