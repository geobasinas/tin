using Microsoft.UI.Dispatching;
using Tin.Core.Input;
using Tin.Core.Model;
using Tin.Core.Settings;
using Tin.Interop;
using Tin.ViewModels;
using Tin.Views;
using Windows.Win32;

namespace Tin.Services;

/// <summary>
/// The composition root. It owns the long-lived pieces (notes, trigger, tray, windows) and
/// contains the one piece of real flow in the app: what happens when the trigger fires.
/// </summary>
internal sealed class AppController : IPanelHost, IDisposable
{
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly SingleInstance _instance;
    private readonly SettingsStore _settingsStore = new(AppPaths.SettingsFile);
    private readonly UiaReader _uia = new();
    private readonly CaptureService _capture;
    private readonly NotesService _notes;
    private readonly PanelViewModel _panelViewModel;
    private readonly PanelWindow _panel;
    private readonly WindowMessageHook _messages;
    private readonly KeyboardHook _keyboard;
    private readonly GlobalHotkey _hotkey;
    private readonly TrayIcon _tray;
    private SettingsWindow? _settingsWindow;
    private FirstRunWindow? _firstRun;

    public AppController(SingleInstance instance)
    {
        _instance = instance;
        Settings = _settingsStore.Load();
        _capture = new CaptureService(_uia);
        _notes = new NotesService(AppPaths.NotesFile(Settings), _dispatcher);
        LinkText.ResolveAttachment = _notes.ResolveAttachment; // rows need it to find their thumbnails
        _panelViewModel = new PanelViewModel(_notes, Settings, SaveSettings);
        _panel = new PanelWindow(_panelViewModel, _notes, this);

        ClipboardSnapshot.Owner = _panel.Handle();
        _messages = new WindowMessageHook(_panel.Handle());
        _keyboard = new KeyboardHook(new DoubleShiftDetector(Settings.DoubleShiftInterval), () => _dispatcher.TryEnqueue(DispatcherQueuePriority.High, OnTrigger));
        _hotkey = new GlobalHotkey(_messages, OnTrigger);
        _tray = new TrayIcon(_messages, AppInfo.IconPath, AppInfo.Name, () => ShowPanel(), BuildTrayMenu);

        _instance.Listen(InstanceCommand.Show, () => _dispatcher.TryEnqueue(() => ShowPanel()));
        _instance.Listen(InstanceCommand.Settings, () => _dispatcher.TryEnqueue(OpenSettings));
        _instance.Listen(InstanceCommand.Quit, () => _dispatcher.TryEnqueue(Quit));
    }

    public TinSettings Settings { get; }

    public NotesService Notes => _notes;

    public bool Paused { get; private set; }

    /// <summary>False when another program already owns the configured hotkey.</summary>
    public bool HotkeyAvailable { get; private set; } = true;

    public bool RestoreFocusOnClose => Settings.RestoreFocusOnClose;

    public event EventHandler? StateChanged;

    public void Start(bool background)
    {
        _uia.Warm();
        _keyboard.Start();
        ApplySettings(save: false);

        if (!Settings.FirstRunCompleted) ShowFirstRun();
        else if (!background) ShowPanel();
    }

    // ---- The trigger ------------------------------------------------------------------------

    private void OnTrigger()
    {
        if (Paused) return;
        _firstRun?.OnTriggerDetected();

        if (_panel.IsOpen)
        {
            _panel.HidePanel(restoreFocus: true);
            return;
        }

        var origin = ForegroundApp.Capture();
        if (origin is { IsOwnProcess: true }) origin = null;
        if (origin is not null && Settings.IsIgnored(origin.ExeName)) return;

        Guid? captured = null;
        // An administrator window cannot be read or sent keys by a normal app, so just open the panel.
        if (origin is { IsElevated: false } && _capture.ReadSelection(origin) is { } content && _notes.ToItemText(content) is { } text)
        {
            var source = Settings.CaptureSourceDetails ? new ItemSource(Clean(origin.AppName), Clean(origin.Title), null, DateTimeOffset.Now) : null;
            captured = _panelViewModel.Capture(text, source);
            if (captured is { } id && source is not null && origin.IsBrowser) _ = AddBrowserUrlAsync(id, origin);
        }
        _panel.ShowPanel(origin, captured);
    }

    private static string? Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task AddBrowserUrlAsync(Guid itemId, ForegroundApp browser)
    {
        var url = await _uia.ReadBrowserUrlAsync(browser.Window, TimeSpan.FromSeconds(1.5));
        if (url is not null) _dispatcher.TryEnqueue(() => _panelViewModel.SetSourceUrl(itemId, url));
    }

    public Guid? AddClipboard(bool includeText)
    {
        var content = CapturedContent.FromClipboard(includeText);
        return content.IsEmpty || _notes.ToItemText(content) is not { } text ? null : _panelViewModel.Add(text);
    }

    public string? ResolveAttachment(string target) => _notes.ResolveAttachment(target);

    public async Task PasteIntoPreviousAppAsync(string text, ForegroundApp? target)
    {
        if (!ClipboardSnapshot.SetText(text) || target is null || target.IsElevated) return;
        NativeWindow.Activate(target.Window);
        for (var i = 0; i < 30 && PInvoke.GetForegroundWindow() != target.Window; i++) await Task.Delay(10);
        if (PInvoke.GetForegroundWindow() != target.Window) return;
        // Ctrl+Shift+V was just pressed; wait for the keys to come up so the app sees a plain Ctrl+V.
        for (var i = 0; i < 100 && !InputSender.WaitForModifiersReleased(0); i++) await Task.Delay(10);
        InputSender.SendPaste();
    }

    // ---- Windows ----------------------------------------------------------------------------

    public void ShowPanel()
    {
        if (_panel.IsOpen) return;
        var origin = ForegroundApp.Capture();
        _panel.ShowPanel(origin is { IsOwnProcess: true } ? null : origin, null);
    }

    public void OpenSettings()
    {
        _panel.HidePanel(restoreFocus: false);
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.ApplyTheme(Settings.Theme);
        _settingsWindow.Activate();
        NativeWindow.Activate(_settingsWindow.Handle());
    }

    private void ShowFirstRun()
    {
        _firstRun = new FirstRunWindow(this);
        _firstRun.Closed += (_, _) =>
        {
            _firstRun = null;
            Settings.FirstRunCompleted = true;
            SaveSettings();
        };
        _firstRun.ApplyTheme(Settings.Theme);
        _firstRun.Activate();
        NativeWindow.Activate(_firstRun.Handle());
    }

    private IReadOnlyList<TrayMenuItem> BuildTrayMenu() =>
    [
        new("Open Tin", () => ShowPanel(), Default: true),
        new("Settings", OpenSettings),
        new("Pause capture", () => SetPaused(!Paused), Checked: Paused),
        TrayMenuItem.Separator,
        new("Quit Tin", Quit),
    ];

    // ---- Settings ---------------------------------------------------------------------------

    public void SetPaused(bool paused)
    {
        if (Paused == paused) return;
        Paused = paused;
        ApplySettings(save: false);
    }

    public void SaveSettings()
    {
        try { _settingsStore.Save(Settings); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Pushes the current settings into the running pieces. Call after changing <see cref="Settings"/>.</summary>
    public void ApplySettings(bool save = true)
    {
        if (save) SaveSettings();
        _keyboard.Interval = Settings.DoubleShiftInterval;
        _keyboard.Enabled = Settings.DoubleShiftEnabled && !Paused;
        HotkeyAvailable = _hotkey.Set(Paused ? null : Settings.ActiveHotkey);
        _tray.SetTooltip(Paused ? $"{AppInfo.Name} (paused)" : AppInfo.Name);
        _panel.ApplyTheme(Settings.Theme);
        _settingsWindow?.ApplyTheme(Settings.Theme);
        _firstRun?.ApplyTheme(Settings.Theme);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves the notes to a new file. Returns false (and keeps the old location) if that fails.</summary>
    public bool ChangeNotesLocation(string path)
    {
        if (!_notes.ChangeLocation(path)) return false;
        Settings.NotesPath = string.Equals(path, AppPaths.DefaultNotesFile, StringComparison.OrdinalIgnoreCase) ? null : path;
        SaveSettings();
        _panelViewModel.Refresh();
        return true;
    }

    public void Quit()
    {
        Dispose();
        Microsoft.UI.Xaml.Application.Current.Exit();
    }

    public void Dispose()
    {
        _keyboard.Dispose();
        _hotkey.Dispose();
        _tray.Dispose();
        _messages.Dispose();
        _notes.Dispose();
        _instance.Dispose();
    }
}
