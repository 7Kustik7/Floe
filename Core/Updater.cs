using System.Diagnostics;

namespace MyNotch.Core;

/// <summary>
/// Автообновление от Claude: новая версия исходников кладётся прямо в папку проекта,
/// последним — файл update.request. MyNotch замечает его, в фоне собирает новую версию в App_new
/// и, если сборка прошла, перезапускается уже новой версией. Если сборка не прошла — работает прежняя.
/// </summary>
public static class Updater
{
    public static string SourceDir { get; private set; }
    static Process build;
    static DateTime buildStarted;
    static string target = "";

    public static string LogPath => Path.Combine(Store.Dir, "update_log.txt");

    public static void Init()
    {
        try
        {
            string app = AppContext.BaseDirectory.TrimEnd('\\', '/');
            string src = Path.GetDirectoryName(app);
            if (src != null && File.Exists(Path.Combine(src, "MyNotch.csproj")) && File.Exists(Path.Combine(src, "update.ps1")))
            {
                SourceDir = src;
                Log.Write("Автообновление: папка проекта " + src);
            }
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    /// <summary>Раз в несколько секунд из основного таймера: почти ничего не стоит (одна проверка файла).</summary>
    public static void Poll()
    {
        if (SourceDir == null || !Store.S.AutoUpdate) return;
        try
        {
            if (build != null) { CheckBuild(); return; }
            if (Power.Sleeping) return;   // в игре новую сборку не начинаем — дождёмся выхода из неё
            string req = Path.Combine(SourceDir, "update.request");
            if (!File.Exists(req)) return;
            // ждём, пока запись файлов закончится
            if ((DateTime.Now - File.GetLastWriteTime(req)).TotalSeconds < 3) return;
            target = File.ReadAllText(req).Trim();
            File.Delete(req);
            build = Run("build");
            buildStarted = DateTime.Now;
            AppHost.Notify("", "Обновляю Floe" + (target.Length > 0 ? " до " + target : ""), "Собираю новую версию в фоне — можно работать", Render.Themes.Accent);
        }
        catch (Exception ex) { Log.Write(ex); build = null; }
    }

    static void CheckBuild()
    {
        if (!build.HasExited)
        {
            if ((DateTime.Now - buildStarted).TotalMinutes > 15) { try { build.Kill(true); } catch { } }
            return;
        }
        int code = build.ExitCode;
        build.Dispose(); build = null;
        if (code == 0)
        {
            AppHost.Notify("", "Обновление готово", "Перезапускаюсь…", new SkiaSharp.SKColor(48, 209, 88));
            Run("swap", Environment.ProcessId);
            _ = Task.Delay(1800).ContinueWith(_ => AppHost.Dq?.TryEnqueue(AppHost.Exit));
        }
        else
        {
            Log.Write("Автообновление: сборка не удалась, код " + code + " (см. update_log.txt)");
            AppHost.Notify("", "Обновление не собралось", "Работает прежняя версия", new SkiaSharp.SKColor(255, 69, 58));
        }
    }

    static Process Run(string stage, int waitPid = 0)
    {
        string script = Path.Combine(SourceDir, "update.ps1");
        var psi = new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" -Stage {stage}" + (waitPid > 0 ? $" -WaitPid {waitPid}" : ""))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = SourceDir
        };
        var p = Process.Start(psi);
        try { if (p != null && stage == "build") p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        return p;
    }
}
