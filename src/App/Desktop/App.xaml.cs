using Microsoft.UI.Xaml;

namespace FarmDoku.Generator.Desktop;

public partial class App : Microsoft.UI.Xaml.Application
{
    private Window? window;
    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => LocalPreferences.Log(e.Exception.ToString());
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow(); window.Activate();
    }
}
