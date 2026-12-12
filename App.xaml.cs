using Microsoft.UI.Xaml;
using MyNotch.Core;

namespace MyNotch;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        RequestedTheme = ApplicationTheme.Dark;
        // приложение живёт в трее: закрытие окна настроек не должно его завершать
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (s, e) => { Log.Write(e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log.Write(e.ExceptionObject as Exception); Taskbar.Restore(); };
        TaskScheduler.UnobservedTaskException += (s, e) => { Log.Write(e.Exception); e.SetObserved(); };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try { AppHost.Start(); }
        catch (Exception ex) { Log.Write(ex); Taskbar.Restore(); throw; }
    }
}
