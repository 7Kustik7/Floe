using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MyNotch.Core;

/// <summary>
/// Запись в «Установленные приложения» Windows: MyNotch, издатель tomscorp, версия и значок.
/// Кнопка «Удалить» там вызывает MyNotch.exe --uninstall.
/// </summary>
public static class InstallInfo
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Floe";
    public const string Publisher = "tomscorp";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr h, string text, string caption, uint type);

    public static void Register()
    {
        try
        {
            string exe = Environment.ProcessPath;
            string dir = AppContext.BaseDirectory.TrimEnd('\\');
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MyNotch", false); } catch { }
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                if (run?.GetValue("MyNotch") != null) Store.Autostart = true;   // переносим автозапуск на Floe.exe
            }
            catch { }
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            k.SetValue("DisplayName", "Floe");
            k.SetValue("DisplayVersion", AppHost.Version);
            k.SetValue("Publisher", Publisher);
            k.SetValue("DisplayIcon", File.Exists(Tray.IconPath) ? Tray.IconPath : exe);
            k.SetValue("InstallLocation", Updater.SourceDir ?? dir);
            k.SetValue("UninstallString", $"\"{exe}\" --uninstall");
            k.SetValue("Comments", "Dynamic Island и панель-остров для Windows");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            try
            {
                long bytes = new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
                k.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
            }
            catch { }
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    public static int Uninstall()
    {
        if (MessageBox(IntPtr.Zero, L.T("Удалить Floe?\n\nПанель задач Windows вернётся на место, автозапуск и ярлык будут убраны."), "Floe", 0x4 | 0x20) != 6) return 0;
        try
        {
            int me = Environment.ProcessId;
            foreach (var p in Process.GetProcessesByName("Floe"))
                if (p.Id != me) { try { p.Kill(); } catch { } }
            Thread.Sleep(500);
            Taskbar.Restore();
            using (var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) run?.DeleteValue("Floe", false);
            try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Floe.lnk")); } catch { }
            try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "tomscorp"), true); } catch { }
            Registry.CurrentUser.DeleteSubKeyTree(Key, false);
        }
        catch (Exception ex) { Log.Write(ex); }
        string folder = Updater.SourceDir ?? Path.GetDirectoryName(AppContext.BaseDirectory.TrimEnd('\\'));
        MessageBox(IntPtr.Zero, L.T("Floe удалён.\n\nПапку с программой можно удалить вручную:\n") + folder, "Floe", 0x40);
        try { Process.Start("explorer.exe", "\"" + folder + "\""); } catch { }
        return 0;
    }
}
