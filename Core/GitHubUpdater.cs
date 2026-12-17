using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;
using MyNotch.Render;

namespace MyNotch.Core;

/// <summary>
/// Обновление из релизов GitHub: при запуске Floe (и раз в 6 часов) смотрит последний релиз,
/// если он новее — скачивает Floe.zip, берёт из него готовую сборку (папка Prebuilt),
/// закрывается, подменяет файлы и запускается уже новой версией. Настройки не трогает.
/// </summary>
public static class GitHubUpdater
{
    const string Repo = "7Kustik7/Floe";
    static readonly HttpClient http = CreateHttp();
    static bool running;
    static DateTime lastCheck = DateTime.MinValue;

    public static string Status { get; private set; } = "";
    public static string Latest { get; private set; } = "";

    static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Floe-Updater");
        return h;
    }

    static string TempDir => Path.Combine(Path.GetTempPath(), "FloeUpdate");

    static Version Ver(string s)
    {
        s = (s ?? "").Trim().TrimStart('v', 'V');
        return Version.TryParse(s.Contains('.') ? s : s + ".0", out var v) ? v : new Version(0, 0);
    }

    /// <summary>Из таймера: первая проверка через ~20 с после запуска, дальше раз в 6 часов.</summary>
    public static void Poll(int secondsSinceStart)
    {
        if (!Store.S.AutoUpdateGitHub || running) return;
        if (secondsSinceStart < 20) return;
        if ((DateTime.Now - lastCheck).TotalHours < 6) return;
        _ = CheckAsync(false);
    }

    /// <summary>Проверить обновление. manual — по кнопке из Floe Studio: сообщаем результат, даже если обновлений нет.</summary>
    public static async Task CheckAsync(bool manual)
    {
        if (running) return;
        running = true; lastCheck = DateTime.Now;
        try
        {
            Status = "проверяю…";
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
            var root = doc.RootElement;
            string tag = root.GetProperty("tag_name").GetString() ?? "";
            Latest = tag.TrimStart('v');
            string url = null; long size = 0;
            foreach (var a in root.GetProperty("assets").EnumerateArray())
                if (a.GetProperty("name").GetString() == "Floe.zip") { url = a.GetProperty("browser_download_url").GetString(); size = a.GetProperty("size").GetInt64(); }

            // качаем только из релизов этого репозитория по https
            if (url != null && !url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase)) { Log.Write("обновление: чужая ссылка, пропускаю"); url = null; }
            if (Ver(tag) <= Ver(AppHost.Version) || url == null)
            {
                Status = "у вас последняя версия " + AppHost.Version;
                if (manual) AppHost.Dq?.TryEnqueue(() => AppHost.Notify("", "Обновлений нет", "Floe " + AppHost.Version + " — последняя версия", new SKColor(48, 209, 88)));
                return;
            }
            // не мешаем: в игре или во время звонка подождём следующей проверки
            if (!manual && (Power.Sleeping || AppHost.Calls?.Active == true)) { lastCheck = DateTime.Now.AddHours(-5.5); Status = "отложено"; return; }

            Log.Write($"обновление: {AppHost.Version} → {Latest}");
            AppHost.Dq?.TryEnqueue(() => AppHost.Notify("", "Обновляю Floe до " + Latest, "Скачиваю " + (size / 1048576) + " МБ — Floe перезапустится сам", Themes.Accent));
            Status = "скачиваю " + Latest + "…";

            if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true);
            Directory.CreateDirectory(TempDir);
            string zip = Path.Combine(TempDir, "Floe.zip");
            using (var res = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                res.EnsureSuccessStatusCode();
                await using var src = await res.Content.ReadAsStreamAsync();
                await using var dst = File.Create(zip);
                await src.CopyToAsync(dst);
            }

            // только готовая сборка из папки Prebuilt
            string fresh = Path.Combine(TempDir, "new");
            Directory.CreateDirectory(fresh);
            using (var z = ZipFile.OpenRead(zip))
            {
                foreach (var e in z.Entries)
                {
                    string name = e.FullName.Replace('\\', '/');
                    if (!name.StartsWith("Prebuilt/") || name.EndsWith("/")) continue;
                    string rel = name["Prebuilt/".Length..];
                    string target = Path.GetFullPath(Path.Combine(fresh, rel));
                    if (!target.StartsWith(Path.GetFullPath(fresh), StringComparison.OrdinalIgnoreCase)) continue;   // защита от «../»
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    e.ExtractToFile(target, true);
                }
            }
            if (!File.Exists(Path.Combine(fresh, "Floe.exe"))) throw new Exception("в релизе нет готовой сборки");
            File.Delete(zip);

            string app = AppContext.BaseDirectory.TrimEnd('\\', '/');
            string cmd = Path.Combine(TempDir, "update.cmd");
            File.WriteAllText(cmd,
                "@echo off\r\n" +
                $":wait\r\ntasklist /FI \"PID eq {Environment.ProcessId}\" | find \"{Environment.ProcessId}\" >nul && (timeout /t 1 /nobreak >nul & goto wait)\r\n" +
                "taskkill /IM FloeStudio.exe /F >nul 2>&1\r\n" +
                $"robocopy \"{fresh}\" \"{app}\" /E /R:10 /W:1 /NFL /NDL /NJH /NJS /NP >nul\r\n" +
                $"start \"\" \"{Path.Combine(app, "Floe.exe")}\" --updated\r\n");
            Status = "перезапускаюсь…";
            AppHost.Dq?.TryEnqueue(() =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
                    AppHost.Exit();
                }
                catch (Exception ex) { Log.Write("обновление: " + ex.Message); }
            });
        }
        catch (Exception ex)
        {
            Status = "не получилось: " + ex.Message;
            Log.Write("обновление: " + ex.Message);
            if (manual) AppHost.Dq?.TryEnqueue(() => AppHost.Notify("", "Обновление не получилось", ex.Message, new SKColor(255, 69, 58)));
        }
        finally { running = false; }
    }
}
