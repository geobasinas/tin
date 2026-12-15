namespace Tin.Services;

internal enum InstanceCommand { Show, Settings, Quit }

/// <summary>Ensures one Tin per user session and lets later launches talk to the running one.</summary>
internal sealed class SingleInstance : IDisposable
{
    private const string Prefix = @"Local\Tin.3f6c1c1e.";
    private readonly Mutex _mutex;
    private readonly List<(EventWaitHandle Handle, RegisteredWaitHandle Wait)> _listeners = [];

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Returns the instance lock, or null when Tin is already running.</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, Prefix + "Mutex", out var created);
        if (created) return new SingleInstance(mutex);
        mutex.Dispose();
        return null;
    }

    /// <summary>Sends a command to the running instance. Returns false when there is none.</summary>
    public static bool Signal(InstanceCommand command)
    {
        if (!EventWaitHandle.TryOpenExisting(Prefix + command, out var handle)) return false;
        using (handle) handle.Set();
        return true;
    }

    public void Listen(InstanceCommand command, Action received)
    {
        var handle = new EventWaitHandle(false, EventResetMode.AutoReset, Prefix + command);
        var wait = ThreadPool.RegisterWaitForSingleObject(handle, (_, _) => received(), null, Timeout.Infinite, executeOnlyOnce: false);
        _listeners.Add((handle, wait));
    }

    public void Dispose()
    {
        foreach (var (handle, wait) in _listeners)
        {
            wait.Unregister(null);
            handle.Dispose();
        }
        _listeners.Clear();
        _mutex.Dispose();
    }
}
