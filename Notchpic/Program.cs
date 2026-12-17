using System.Diagnostics;
using System.Runtime.InteropServices;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>
/// Notchpic — настройки MyNotch в отдельном окне. Не работает в фоне: закрыли окно — процесс завершился.
/// Настройки пишутся в общий файл, MyNotch замечает изменение и применяет его сразу.
/// </summary>
public static class Program
{
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    [STAThread]
    static int Main(string[] args)
    {
        using var single = new Mutex(true, "FloeStudio_tomscorp_Single", out bool created);
        if (!created)
        {
            // уже открыт — просто показываем окно
            IntPtr h = FindWindow(MainWindow.ClassName, null);
            if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
            return 0;
        }
        try
        {
            Store.Load();
            Themes.Apply();
            Gfx.FontScale = 1f;
            var win = new MainWindow(args.Contains("--welcome"));
            win.Show();
            while (GetMessage(out MSG m, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); }
        }
        catch (Exception ex) { Log.Write("Floe Studio: " + ex); return 1; }
        return 0;
    }
}

/// <summary>Связь с запущенным MyNotch: короткие команды через широковещательное сообщение окна.</summary>
public static class Bridge
{
    static readonly uint msg = Native.RegisterWindowMessage("Floe.Command");
    public const int PauseHotkeys = 1, ResumeHotkeys = 2, Exit = 3, RefreshWeather = 4, Reload = 5, ShowIsland = 6, RebuildApps = 7, CheckCalls = 8, JarvisListen = 9, Status = 10, VoiceTest = 11, RunScenario = 12, CheckUpdate = 13, Tour = 14;
    public static void Send(int cmd) => Native.PostMessage(new IntPtr(0xFFFF), msg, new IntPtr(cmd), IntPtr.Zero);

    public static string AppDir => AppContext.BaseDirectory;
    public static string MyNotchExe => Path.Combine(AppDir, "Floe.exe");

    public static bool Running()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("Floe")) { p.Dispose(); return true; }
        }
        catch { }
        return false;
    }

    public static void Start()
    {
        try { if (File.Exists(MyNotchExe)) Process.Start(new ProcessStartInfo(MyNotchExe) { UseShellExecute = true, WorkingDirectory = AppDir }); }
        catch (Exception ex) { Log.Write(ex); }
    }

    public static string MyNotchVersion()
    {
        try { return File.Exists(MyNotchExe) ? FileVersionInfo.GetVersionInfo(MyNotchExe).ProductVersion?.Split('+')[0] ?? "" : ""; }
        catch { return ""; }
    }
}
