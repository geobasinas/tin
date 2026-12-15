using System.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using Tin.Core.Input;
using Tin.Core.Licensing;
using Tin.Core.Settings;
using Tin.Core.Updates;
using Tin.Interop;
using Tin.Services;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Tin.Views;

/// <summary>Settings. Every control applies immediately; there is no Save button.</summary>
internal sealed partial class SettingsWindow : Window
{
    private readonly AppController _app;
    private bool _loading = true;
    private bool _recordingHotkey;

    public SettingsWindow(AppController app)
    {
        _app = app;
        InitializeComponent();
        this.UseMica(FallbackBackground);
        this.SizeAndCentre(640, 760);
        Load();
        _app.StateChanged += OnAppStateChanged;
        Closed += (_, _) => _app.StateChanged -= OnAppStateChanged;
    }

    private TinSettings Settings => _app.Settings;

    private void Load()
    {
        _loading = true;
        TriggerBox.SelectedIndex = (int)Settings.Trigger;
        IntervalSlider.Value = Settings.DoubleShiftInterval.TotalMilliseconds;
        SourceSwitch.IsOn = Settings.CaptureSourceDetails;
        FocusSwitch.IsOn = Settings.RestoreFocusOnClose;
        StartupSwitch.IsOn = StartupRegistration.IsEnabled;
        ThemeBox.SelectedIndex = (int)Settings.Theme;
        VersionText.Text = $"{AppInfo.Name} {AppInfo.VersionText}";
        UpdateRow.Visibility = AppInfo.UpdateUrl is null ? Visibility.Collapsed : Visibility.Visible;
        ShowState();
        ShowIgnoredApps();
        ShowLicence();
        _loading = false;
    }

    private void OnAppStateChanged(object? sender, EventArgs e) => ShowState();

    /// <summary>Reflects things that can also change outside this window (pause from the tray, hotkey conflicts).</summary>
    private void ShowState()
    {
        var wasLoading = _loading;
        _loading = true;
        PauseSwitch.IsOn = _app.Paused;
        _loading = wasLoading;

        IntervalText.Text = $"{Settings.DoubleShiftInterval.TotalMilliseconds:0} ms";
        IntervalRow.Visibility = Settings.DoubleShiftEnabled ? Visibility.Visible : Visibility.Collapsed;
        var hotkeyUsed = Settings.Trigger != TriggerMode.DoubleShift;
        HotkeyRow.Visibility = hotkeyUsed ? Visibility.Visible : Visibility.Collapsed;
        HotkeyError.IsOpen = hotkeyUsed && !_app.Paused && !_app.HotkeyAvailable;
        if (!_recordingHotkey) HotkeyButton.Content = Settings.Hotkey;
        NotesPathText.Text = _app.Notes.Path;
    }

    // ---- Capture ----------------------------------------------------------------------------

    private void OnTriggerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TriggerBox.SelectedIndex < 0) return;
        Settings.Trigger = (TriggerMode)TriggerBox.SelectedIndex;
        _app.ApplySettings();
    }

    private void OnIntervalChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading) return;
        Settings.DoubleShiftIntervalMs = (int)e.NewValue;
        _app.ApplySettings();
    }

    private void OnHotkeyClick(object sender, RoutedEventArgs e)
    {
        _recordingHotkey = true;
        HotkeyButton.Content = "Press a shortcut";
    }

    private void OnHotkeyLostFocus(object sender, RoutedEventArgs e) => StopRecording();

    private void StopRecording()
    {
        _recordingHotkey = false;
        HotkeyButton.Content = Settings.Hotkey;
    }

    private void OnHotkeyKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_recordingHotkey) return;
        e.Handled = true;
        if (e.Key == VirtualKey.Escape) { StopRecording(); return; }
        if (e.Key is VirtualKey.Control or VirtualKey.Shift or VirtualKey.Menu or VirtualKey.LeftWindows or VirtualKey.RightWindows
            or VirtualKey.LeftControl or VirtualKey.RightControl or VirtualKey.LeftShift or VirtualKey.RightShift
            or VirtualKey.LeftMenu or VirtualKey.RightMenu) return;

        var modifiers = HotkeyModifiers.None;
        if (Down(VirtualKey.Control)) modifiers |= HotkeyModifiers.Ctrl;
        if (Down(VirtualKey.Menu)) modifiers |= HotkeyModifiers.Alt;
        if (Down(VirtualKey.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows)) modifiers |= HotkeyModifiers.Win;

        var hotkey = new Hotkey(modifiers, (int)e.Key);
        if (!hotkey.IsValid) return; // needs a modifier and a supported key; keep listening
        Settings.Hotkey = hotkey.ToString();
        StopRecording();
        _app.ApplySettings();
    }

    private static bool Down(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void OnSourceToggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.CaptureSourceDetails = SourceSwitch.IsOn;
        _app.ApplySettings();
    }

    private void OnPauseToggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) _app.SetPaused(PauseSwitch.IsOn);
    }

    // ---- Ignored apps -----------------------------------------------------------------------

    private void ShowIgnoredApps()
    {
        IgnoredList.Children.Clear();
        foreach (var app in Settings.IgnoredApps)
        {
            var row = new Grid { MinHeight = 32 };
            row.Children.Add(new TextBlock { Text = app, VerticalAlignment = VerticalAlignment.Center });
            var remove = new Button
            {
                Content = "\uE74D",
                Style = (Style)Application.Current.Resources["IconButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Right,
                Tag = app,
            };
            AutomationProperties.SetName(remove, $"Remove {app}");
            ToolTipService.SetToolTip(remove, "Remove");
            remove.Click += (s, _) =>
            {
                Settings.IgnoredApps.Remove((string)((Button)s).Tag);
                _app.ApplySettings();
                ShowIgnoredApps();
            };
            row.Children.Add(remove);
            IgnoredList.Children.Add(row);
        }
    }

    private void OnIgnoreDropDownOpened(object? sender, object e) => IgnoreBox.ItemsSource = NativeWindow.RunningAppNames();

    private void OnIgnoreSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        AddIgnored(args.Text);
        args.Handled = true;
    }

    private void OnIgnoreAddClick(object sender, RoutedEventArgs e) => AddIgnored(IgnoreBox.Text);

    private void AddIgnored(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var app = TinSettings.NormalizeApp(name);
        if (!Settings.IsIgnored(app)) Settings.IgnoredApps.Add(app);
        IgnoreBox.SelectedItem = null;
        IgnoreBox.Text = "";
        _app.ApplySettings();
        ShowIgnoredApps();
    }

    // ---- Behaviour, storage, appearance -------------------------------------------------------

    private void OnFocusToggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.RestoreFocusOnClose = FocusSwitch.IsOn;
        _app.ApplySettings();
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        try { StartupRegistration.IsEnabled = StartupSwitch.IsOn; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    private async void OnChangeLocationClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker(AppWindow.Id) { CommitButtonText = "Use this folder" };
            var folder = await picker.PickSingleFolderAsync();
            if (folder is null) return;
            var path = Path.Combine(folder.Path, AppPaths.NotesFileName);
            if (!_app.ChangeNotesLocation(path))
            {
                StorageError.Message = _app.Notes.SaveError ?? "That folder can't be used.";
                StorageError.IsOpen = true;
                return;
            }
            StorageError.IsOpen = false;
            ShowState();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException)
        {
            StorageError.Message = ex.Message;
            StorageError.IsOpen = true;
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        var path = _app.Notes.Path;
        var arguments = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{Path.GetDirectoryName(path)}\"";
        try { Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedIndex < 0) return;
        Settings.Theme = (ThemeChoice)ThemeBox.SelectedIndex;
        _app.ApplySettings();
    }

    // ---- About ------------------------------------------------------------------------------

    /// <summary>The only place Tin touches the network, and only when this button is pressed.</summary>
    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        if (AppInfo.UpdateUrl is not { } url) return;
        UpdateButton.IsEnabled = false;
        UpdateLink.Visibility = Visibility.Collapsed;
        UpdateText.Text = "Checking…";
        try
        {
            var info = await UpdateChecker.CheckAsync(url, AppInfo.Version);
            if (info is null) UpdateText.Text = "Couldn't check";
            else if (!info.IsNewer) UpdateText.Text = "Up to date";
            else
            {
                UpdateText.Text = $"Version {info.Latest} is available";
                if (info.DownloadPage is not null)
                {
                    UpdateLink.NavigateUri = info.DownloadPage;
                    UpdateLink.Visibility = Visibility.Visible;
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            UpdateText.Text = "Couldn't check";
        }
        finally { UpdateButton.IsEnabled = true; }
    }

    private void ShowLicence()
    {
        var licence = LicenceKey.Verify(Settings.LicenceKey);
        LicenceText.Text = licence is null ? "Unlicensed" : $"Licensed to {licence.Name}";
    }

    private void OnLicenceApplyClick(object sender, RoutedEventArgs e)
    {
        if (LicenceKey.Verify(LicenceBox.Text) is null)
        {
            LicenceError.Visibility = Visibility.Visible;
            return;
        }
        LicenceError.Visibility = Visibility.Collapsed;
        Settings.LicenceKey = string.Concat(LicenceBox.Text.Where(c => !char.IsWhiteSpace(c)));
        _app.SaveSettings();
        LicenceBox.Text = "";
        LicenceFlyout.Hide();
        ShowLicence();
    }
}
