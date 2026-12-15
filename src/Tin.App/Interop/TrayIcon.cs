using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tin.Interop;

internal sealed record TrayMenuItem(string? Text, Action? Invoke = null, bool Checked = false, bool Default = false)
{
    public static readonly TrayMenuItem Separator = new((string?)null);
}

/// <summary>The notification-area icon and its native context menu.</summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    private const uint CallbackMessage = PInvoke.WM_USER + 0x54;
    private const uint NinSelect = PInvoke.WM_USER, NinKeySelect = PInvoke.WM_USER + 1;
    private const uint TpmRightButton = 0x0002, TpmNoNotify = 0x0080, TpmReturnCmd = 0x0100;

    private readonly HWND _window;
    private readonly uint _taskbarCreated;
    private readonly Func<IReadOnlyList<TrayMenuItem>> _menu;
    private readonly Action _activated;
    private HICON _icon;
    private string _tooltip;
    private bool _added;

    public TrayIcon(WindowMessageHook hook, string iconPath, string tooltip, Action activated, Func<IReadOnlyList<TrayMenuItem>> menu)
    {
        _window = hook.Window;
        _tooltip = tooltip;
        _activated = activated;
        _menu = menu;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        var size = (int)Math.Round(16 * PInvoke.GetDpiForWindow(_window) / 96.0);
        fixed (char* path = iconPath)
        {
            var handle = PInvoke.LoadImage(default, path, GDI_IMAGE_TYPE.IMAGE_ICON, size, size, IMAGE_FLAGS.LR_LOADFROMFILE);
            _icon = new HICON(handle.Value);
        }
        EnableDarkMenus();
        hook.Add(OnMessage);
        Add();
    }

    public void SetTooltip(string tooltip)
    {
        _tooltip = tooltip;
        if (_added) PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, Data());
    }

    private NOTIFYICONDATAW Data()
    {
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window,
            uID = 1,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
            szTip = _tooltip,
        };
        data.Anonymous.uVersion = 4;
        return data;
    }

    private void Add()
    {
        var data = Data();
        _added = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, data);
        if (_added) PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, data);
    }

    private bool OnMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        if (message == _taskbarCreated && _taskbarCreated != 0)
        {
            Add(); // Explorer restarted
            return false;
        }
        if (message != CallbackMessage) return false;

        var notification = (uint)(lParam.Value & 0xFFFF);
        if (notification is NinSelect or NinKeySelect) _activated();
        else if (notification == PInvoke.WM_CONTEXTMENU) ShowMenu();
        return true;
    }

    private void ShowMenu()
    {
        var items = _menu();
        var menu = PInvoke.CreatePopupMenu();
        if (menu.IsNull) return;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Text is null)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
                    continue;
                }
                var flags = MENU_ITEM_FLAGS.MF_STRING | (item.Checked ? MENU_ITEM_FLAGS.MF_CHECKED : 0);
                fixed (char* text = item.Text) PInvoke.AppendMenu(menu, flags, (nuint)(i + 1), text);
            }

            PInvoke.GetCursorPos(out var point);
            PInvoke.SetForegroundWindow(_window); // required so the menu closes when the user clicks elsewhere
            var chosen = PInvoke.TrackPopupMenuEx(menu, TpmRightButton | TpmNoNotify | TpmReturnCmd, point.X, point.Y, _window, null).Value;
            PInvoke.PostMessage(_window, PInvoke.WM_NULL, 0, 0);
            if (chosen > 0 && chosen <= items.Count) items[chosen - 1].Invoke?.Invoke();
        }
        finally { PInvoke.DestroyMenu(menu); }
    }

    // Classic menus only follow the dark theme when the process opts in. These two uxtheme exports
    // have no names (and so are not in CsWin32); failing to find them just leaves the menu light.
    [DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int mode);

    [DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();

    private static void EnableDarkMenus()
    {
        try
        {
            SetPreferredAppMode(1); // AllowDark: follow the system setting
            FlushMenuThemes();
        }
        catch (EntryPointNotFoundException) { }
        catch (DllNotFoundException) { }
    }

    public void Dispose()
    {
        if (_added) PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, Data());
        _added = false;
        if (!_icon.IsNull) PInvoke.DestroyIcon(_icon);
        _icon = default;
    }
}
