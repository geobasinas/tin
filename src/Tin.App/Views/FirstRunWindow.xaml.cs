using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Tin.Services;

namespace Tin.Views;

/// <summary>Shown once: explains the double-Shift trigger, lets the user try it, and offers start at sign-in.</summary>
internal sealed partial class FirstRunWindow : Window
{
    public FirstRunWindow(AppController app)
    {
        InitializeComponent();
        this.UseMica(FallbackBackground);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        this.SizeAndCentre(480, 348);
        StartupSwitch.IsOn = StartupRegistration.IsEnabled;
        if (!app.Settings.DoubleShiftEnabled) StatusText.Text = $"Press {app.Settings.Hotkey} to open Tin. Try it now.";
        DoneButton.Loaded += (_, _) => DoneButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Called when the trigger fired while this window is open.</summary>
    public void OnTriggerDetected()
    {
        DoneIcon.Visibility = Visibility.Visible;
        StatusText.Text = "That's it. Tin is ready.";
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        try { StartupRegistration.IsEnabled = StartupSwitch.IsOn; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
}
