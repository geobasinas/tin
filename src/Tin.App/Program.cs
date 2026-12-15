using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tin.Services;

namespace Tin;

public static class Program
{
    /// <summary>
    /// Tin.exe             start, or bring up the panel of the running instance
    /// Tin.exe --background  start without showing the panel (used by start at sign-in)
    /// Tin.exe --settings    open settings
    /// Tin.exe --quit        ask the running instance to exit (used by the installer)
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        var quit = args.Contains("--quit", StringComparer.OrdinalIgnoreCase);
        var settings = args.Contains("--settings", StringComparer.OrdinalIgnoreCase);
        var background = args.Contains(StartupRegistration.BackgroundArgument, StringComparer.OrdinalIgnoreCase);

        var instance = SingleInstance.TryAcquire();
        if (instance is null)
        {
            if (!background) SingleInstance.Signal(quit ? InstanceCommand.Quit : settings ? InstanceCommand.Settings : InstanceCommand.Show);
            return 0;
        }
        if (quit)
        {
            instance.Dispose();
            return 0;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            var app = new App(instance, background);
            GC.KeepAlive(app);
        });
        return 0;
    }
}
