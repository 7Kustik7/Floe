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

    /// <summary>
    /// Полное удаление: Floe и Floe Studio, настройки, буфер, журнал, ярлыки, автозапуск, записи в реестре,
    /// сертификат tomscorp и папка с установленной программой. Остаётся только папка, куда распаковывали архив.
    /// </summary>
    public static int Uninstall()
    {
        string ask = L.T("Удалить Floe полностью?\n\nБудут удалены Floe и Floe Studio, все настройки, история буфера обмена, журнал, ярлыки, автозапуск и сертификат tomscorp. Панель задач Windows вернётся на место.\n\nЕсли Windows спросит про удаление сертификата — нажмите «Да».");
        if (MessageBox(IntPtr.Zero, ask, "Floe", 0x4 | 0x30) != 6) return 0;
        string appDir = AppContext.BaseDirectory.TrimEnd('\\');
        string src = Updater.SourceDir;
        try
        {
            // 1. закрыть всё, что работает
            int me = Environment.ProcessId;
            foreach (var name in new[] { "Floe", "FloeStudio", "MyNotch", "Notchpic" })
                foreach (var p in Process.GetProcessesByName(name))
                {
                    if (p.Id != me) { try { p.Kill(); p.WaitForExit(2000); } catch { } }
                    p.Dispose();
                }
            Thread.Sleep(400);
            // 2. панель задач и обои Windows — на место
            Taskbar.Restore();
            LiveWallpaper.RepaintDesktop();
            // 3. реестр: автозапуск, «Установленные приложения», свои ключи
            using (var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            { run?.DeleteValue("Floe", false); run?.DeleteValue("MyNotch", false); }
            foreach (var k in new[] { Key, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MyNotch", @"Software\Floe", @"Software\MyNotch" })
                try { Registry.CurrentUser.DeleteSubKeyTree(k, false); } catch { }
            // 4. ярлыки
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            foreach (var f in new[] { "Floe.lnk", "MyNotch.lnk", "Floe Studio.lnk" }) try { File.Delete(Path.Combine(desk, f)); } catch { }
            try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "tomscorp"), true); } catch { }
            // 5. настройки, буфер, журнал, обложки
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var d in new[] { "Floe", "MyNotch" }) try { Directory.Delete(Path.Combine(local, d), true); } catch { }
            // 6. сертификат tomscorp
            RemoveCerts();
        }
        catch { }

        // 7. папка с программой: сама себя удалить не может, поэтому — после выхода, отдельной командой
        try
        {
            var dirs = new List<string>();
            if (File.Exists(Path.Combine(appDir, "Floe.exe"))) dirs.Add(appDir);          // только если это правда папка Floe
            if (!string.IsNullOrEmpty(src) && File.Exists(Path.Combine(src, "MyNotch.csproj")))
                foreach (var d in new[] { "App", "App_new", "App_old", "bin", "obj", @"Notchpic\bin", @"Notchpic\obj" })
                {
                    string full = Path.Combine(src, d);
                    if (!dirs.Contains(full, StringComparer.OrdinalIgnoreCase)) dirs.Add(full);
                }
            var sb = new System.Text.StringBuilder("@echo off\r\ntimeout /t 2 /nobreak >nul\r\n");
            foreach (var d in dirs) sb.Append($"rmdir /s /q \"{d}\" 2>nul\r\n");
            if (!string.IsNullOrEmpty(src))
                foreach (var f in new[] { "build_log.txt", "build_status.txt", "update.request" }) sb.Append($"del /f /q \"{Path.Combine(src, f)}\" 2>nul\r\n");
            sb.Append("del /f /q \"%~f0\"\r\n");
            string cmd = Path.Combine(Path.GetTempPath(), "floe_uninstall.cmd");
            File.WriteAllText(cmd, sb.ToString(), new System.Text.UTF8Encoding(false));
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c chcp 65001 >nul & \"{cmd}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }
        catch { }

        string left = string.IsNullOrEmpty(src) ? "" : L.T("\n\nОсталась только папка, куда вы распаковали архив, — её можно удалить как обычную загрузку:\n") + src;
        MessageBox(IntPtr.Zero, L.T("Floe удалён полностью.") + left, "Floe", 0x40);
        return 0;
    }

    static void RemoveCerts()
    {
        foreach (var (name, loc) in new[] { (System.Security.Cryptography.X509Certificates.StoreName.My, 0), (System.Security.Cryptography.X509Certificates.StoreName.TrustedPublisher, 0), (System.Security.Cryptography.X509Certificates.StoreName.Root, 0) })
        {
            try
            {
                using var st = new System.Security.Cryptography.X509Certificates.X509Store(name, System.Security.Cryptography.X509Certificates.StoreLocation.CurrentUser);
                st.Open(System.Security.Cryptography.X509Certificates.OpenFlags.ReadWrite);
                foreach (var c in st.Certificates.Find(System.Security.Cryptography.X509Certificates.X509FindType.FindBySubjectName, "tomscorp", false))
                    try { st.Remove(c); } catch { }   // из корневых Windows спросит подтверждение
            }
            catch { }
        }
    }
}
