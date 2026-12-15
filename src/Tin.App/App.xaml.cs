using Microsoft.UI.Xaml;
using Tin.Services;

namespace Tin;

public partial class App : Application
{
    private readonly SingleInstance _instance;
    private readonly bool _background;
    private AppController? _controller;

    internal App(SingleInstance instance, bool background)
    {
        _instance = instance;
        _background = background;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _controller = new AppController(_instance);
        _controller.Start(_background);
    }
}
