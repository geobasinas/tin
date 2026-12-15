using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Tin.Core.Settings;
using Tin.Interop;
using Tin.Services;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tin.Views;

internal static class WindowExtensions
{
    public static HWND Handle(this Window window) => new(WinRT.Interop.WindowNative.GetWindowHandle(window));

    /// <summary>Mica where Windows supports it; otherwise <paramref name="fallback"/> is made visible.</summary>
    public static void UseMica(this Window window, UIElement fallback)
    {
        if (MicaController.IsSupported()) window.SystemBackdrop = new MicaBackdrop();
        else fallback.Visibility = Visibility.Visible;
    }

    public static void ApplyTheme(this Window window, ThemeChoice theme)
    {
        if (window.Content is not FrameworkElement root) return;
        root.RequestedTheme = theme switch
        {
            ThemeChoice.Light => ElementTheme.Light,
            ThemeChoice.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        window.AppWindow.TitleBar.PreferredTheme = theme switch
        {
            ThemeChoice.Light => TitleBarTheme.Light,
            ThemeChoice.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
    }

    /// <summary>Sizes a normal window in device-independent pixels and centres it on its monitor.</summary>
    public static void SizeAndCentre(this Window window, double width, double height)
    {
        var hwnd = window.Handle();
        var area = NativeWindow.GetMonitorArea(PInvoke.GetForegroundWindow());
        var w = (int)Math.Min(Math.Round(width * area.Scale), area.Width);
        var h = (int)Math.Min(Math.Round(height * area.Scale), area.Height);
        window.AppWindow.MoveAndResize(new RectInt32(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h));
        if (File.Exists(AppInfo.IconPath)) window.AppWindow.SetIcon(AppInfo.IconPath);
        _ = hwnd;
    }
}
