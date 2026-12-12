using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using MyNotch.Core;

namespace MyNotch;

public static class Program
{
    static Mutex single;

    [STAThread]
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);

    static int Main(string[] args)
    {
        // при сбое — без системного окна «Exception Processing Message»: сторож тихо перезапустит MyNotch
        SetErrorMode(0x0001 | 0x0002 | 0x8000);
        // режим сторожа: отдельный крошечный процесс без интерфейса
        if (args.Length >= 2 && args[0] == "--watchdog" && int.TryParse(args[1], out int pid))
            return Watchdog.Run(pid);

        // удаление из «Установленных приложений» Windows
        if (args.Length >= 1 && args[0] == "--uninstall") { Updater.Init(); return InstallInfo.Uninstall(); }

        single = new Mutex(true, "Floe4_SingleInstance", out bool created);
        if (!created) return 0; // уже запущено

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var ctx = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(ctx);
            _ = new App();
        });
        return 0;
    }
}
