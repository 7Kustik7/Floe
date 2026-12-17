using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MyNotch.Core;

/// <summary>
/// Руки Джарвиса: файлы и папки, профили браузеров, аккаунты Steam, нажатие кнопок в окнах.
/// </summary>
public static class PcControl
{
    static readonly string[] NumWords = { "ноль", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять", "десять" };
    static string Norm(string s)
    {
        s = Regex.Replace((s ?? "").ToLowerInvariant().Replace('ё', 'е'), @"[^\p{L}\p{N}]+", " ").Trim();
        for (int i = 0; i < NumWords.Length; i++) s = Regex.Replace(s, $@"(?<!\p{{L}}){NumWords[i]}(?!\p{{L}})", i.ToString());
        return Regex.Replace(s, @"(?<!\p{L})(первый|первая)(?!\p{L})", "1").Replace("person ", "профиль ");
    }

    /// <summary>Похожесть строк 0…1 (для «открой профиль Работа» → «Работа 2»).</summary>
    static readonly string[] Lat = { "a","b","v","g","d","e","zh","z","i","y","k","l","m","n","o","p","r","s","t","u","f","h","ts","ch","sh","sch","","y","","e","yu","ya" };
    static string Translit(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in s) sb.Append(c >= 'а' && c <= 'я' ? Lat[c - 'а'] : c.ToString());
        return sb.ToString();
    }

    /// <summary>Похожесть с учётом того, что «томс» по-русски — это «Toms» латиницей.</summary>
    public static double Similar(string a, string b)
    {
        double d = Similar0(Norm(a), Norm(b));
        if (d >= 0.9) return d;
        return Math.Max(d, Similar0(Translit(Norm(a)), Translit(Norm(b))) - 0.03);
    }

    static double Similar0(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        if (b.Contains(a) || a.Contains(b)) return 0.9;
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return 1 - d[a.Length, b.Length] / (double)Math.Max(a.Length, b.Length);
    }

    // =====================================================================
    // Браузеры и их профили
    // =====================================================================
    public sealed record Profile(string Browser, string Dir, string Name, string Exe);

    static readonly (string browser, string userData, string exeName, string[] exeGuess)[] Browsers =
    {
        ("Chrome", @"Google\Chrome\User Data", "chrome.exe", new[] { @"Google\Chrome\Application\chrome.exe" }),
        ("Edge", @"Microsoft\Edge\User Data", "msedge.exe", new[] { @"Microsoft\Edge\Application\msedge.exe" }),
        ("Яндекс Браузер", @"Yandex\YandexBrowser\User Data", "browser.exe", new[] { @"Yandex\YandexBrowser\Application\browser.exe" }),
        ("Brave", @"BraveSoftware\Brave-Browser\User Data", "brave.exe", new[] { @"BraveSoftware\Brave-Browser\Application\brave.exe" }),
    };

    static string FindExe(string exeName, string[] guesses)
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var k = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName);
                if (k?.GetValue(null) is string p && File.Exists(p.Trim('"'))) return p.Trim('"');
            }
            catch { }
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            foreach (var g in guesses) { string p = Path.Combine(root, g); if (File.Exists(p)) return p; }
        return null;
    }

    static List<Profile> profiles; static DateTime profilesAt;

    public static List<Profile> Profiles()
    {
        if (profiles != null && (DateTime.Now - profilesAt).TotalMinutes < 2) return profiles;
        var list = new List<Profile>();
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (var (browser, userData, exeName, guess) in Browsers)
        {
            try
            {
                string state = Path.Combine(local, userData, "Local State");
                if (!File.Exists(state)) continue;
                string exe = FindExe(exeName, guess);
                if (exe == null) continue;
                using var fs = new FileStream(state, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var doc = JsonDocument.Parse(fs);
                if (!doc.RootElement.TryGetProperty("profile", out var pr) || !pr.TryGetProperty("info_cache", out var cache)) continue;
                foreach (var p in cache.EnumerateObject())
                {
                    string name = p.Value.TryGetProperty("name", out var n) ? n.GetString() ?? p.Name : p.Name;
                    string gaia = p.Value.TryGetProperty("gaia_name", out var g) ? g.GetString() ?? "" : "";
                    string user = p.Value.TryGetProperty("user_name", out var u) ? u.GetString() ?? "" : "";
                    string shown = name;
                    if (gaia.Length > 0 && !shown.Contains(gaia, StringComparison.OrdinalIgnoreCase)) shown += " (" + gaia + ")";
                    else if (user.Length > 0) shown += " (" + user + ")";
                    list.Add(new Profile(browser, p.Name, shown, exe));
                }
            }
            catch (Exception ex) { Log.Write("джарвис: профили " + browser + " — " + ex.Message); }
        }
        profilesAt = DateTime.Now;
        return profiles = list;
    }

    public static string OpenBrowser(string browser)
    {
        var p = Profiles().FirstOrDefault(x => browser == null || x.Browser.Contains(browser, StringComparison.OrdinalIgnoreCase));
        string exe = p?.Exe ?? FindExe("chrome.exe", Browsers[0].exeGuess);
        if (exe == null) return null;
        try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); } catch (Exception ex) { return ex.Message; }
        return "Открываю " + (p?.Browser ?? "Chrome");
    }

    /// <summary>Открыть браузер в профиле, который больше всего похож на названный.</summary>
    public static string OpenProfile(string name, string browser = null, string url = null)
    {
        var all = Profiles().Where(p => browser == null || p.Browser.Contains(browser, StringComparison.OrdinalIgnoreCase) || Similar(browser, p.Browser) > 0.6).ToList();
        if (all.Count == 0) return "Не нашёл профилей браузера";
        var best = all.Select(p => (p, s: Math.Max(Similar(name, p.Name), Similar(name, p.Dir)))).OrderByDescending(x => x.s).First();
        if (best.s < 0.45) return "Нет профиля «" + name + "». Есть: " + string.Join(", ", all.Select(p => p.Name));
        string args = $"--profile-directory=\"{best.p.Dir}\"" + (string.IsNullOrEmpty(url) ? "" : " \"" + url + "\"");
        try { Process.Start(new ProcessStartInfo(best.p.Exe, args) { UseShellExecute = true }); } catch (Exception ex) { return ex.Message; }
        return "Открываю " + best.p.Browser + ", профиль «" + best.p.Name + "»";
    }

    // =====================================================================
    // Steam: аккаунты из loginusers.vdf, переключение как в TcNo Account Switcher
    // =====================================================================
    public sealed record SteamAccount(string Login, string Persona, ulong Id);

    public static string SteamDir()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (k?.GetValue("SteamPath") is string p && Directory.Exists(p)) return p.Replace('/', '\\');
        }
        catch { }
        string guess = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        return Directory.Exists(guess) ? guess : null;
    }

    public static List<SteamAccount> SteamAccounts()
    {
        var list = new List<SteamAccount>();
        try
        {
            string dir = SteamDir(); if (dir == null) return list;
            string vdf = Path.Combine(dir, "config", "loginusers.vdf");
            if (!File.Exists(vdf)) return list;
            string text = File.ReadAllText(vdf);
            foreach (Match m in Regex.Matches(text, "\"(\\d{17})\"\\s*\\{([^}]*)\\}"))
            {
                string body = m.Groups[2].Value;
                string login = Regex.Match(body, "\"AccountName\"\\s+\"([^\"]*)\"").Groups[1].Value;
                string persona = Regex.Match(body, "\"PersonaName\"\\s+\"([^\"]*)\"").Groups[1].Value;
                if (login.Length > 0) list.Add(new SteamAccount(login, persona.Length > 0 ? persona : login, ulong.Parse(m.Groups[1].Value)));
            }
        }
        catch (Exception ex) { Log.Write("джарвис: Steam — " + ex.Message); }
        return list;
    }

    static int SteamValue(string name)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"); return k?.GetValue(name) is int v ? v : 0; } catch { return 0; }
    }
    static int SteamRunningApp()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"); return k?.GetValue("RunningAppID") is int v ? v : 0; } catch { return 0; }
    }

    /// <summary>Под каким аккаунтом Steam вошёл сейчас (null — не запущен или не вошёл).</summary>
    public static SteamAccount SteamCurrent()
    {
        if (Process.GetProcessesByName("steam").Length == 0) return null;
        int active = SteamValue("ActiveUser");
        if (active == 0) return null;
        return SteamAccounts().FirstOrDefault(a => (uint)(a.Id - 76561197960265728UL) == (uint)active);
    }

    public static string OpenSteamMain()
    {
        try { Process.Start(new ProcessStartInfo("steam://open/main") { UseShellExecute = true }); } catch (Exception ex) { return ex.Message; }
        return "Открываю Steam";
    }

    /// <summary>Войти в Steam под другим аккаунтом (если у него стоит «Запомнить меня»).</summary>
    public static string SwitchSteam(string who)
    {
        var accs = SteamAccounts();
        if (accs.Count == 0) return "Не нашёл сохранённых аккаунтов Steam";
        var best = accs.Select(a => (a, s: Math.Max(Similar(who, a.Persona), Similar(who, a.Login)))).OrderByDescending(x => x.s).First();
        if (best.s < 0.45) return "Нет аккаунта «" + who + "». Есть: " + string.Join(", ", accs.Select(a => a.Persona));
        var acc = best.a;
        var cur = SteamCurrent();
        if (cur != null && cur.Login.Equals(acc.Login, StringComparison.OrdinalIgnoreCase)) { OpenSteamMain(); return "Steam уже под «" + acc.Persona + "» — открываю"; }
        if (SteamRunningApp() != 0) return "Сейчас запущена игра — сначала закройте её, потом переключу аккаунт";
        string dir = SteamDir();
        string exe = Path.Combine(dir, "steam.exe");
        Task.Run(() =>
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Valve\Steam"))
                {
                    k.SetValue("AutoLoginUser", acc.Login);
                    k.SetValue("RememberPassword", 1, RegistryValueKind.DWord);
                }
                bool running = Process.GetProcessesByName("steam").Length > 0;
                if (running)
                {
                    // мягко просим Steam закрыться, при необходимости — закрываем
                    try { Process.Start(new ProcessStartInfo(exe, "-shutdown") { UseShellExecute = true }); } catch { }
                    for (int i = 0; i < 40 && Process.GetProcessesByName("steam").Length > 0; i++) Thread.Sleep(250);
                    foreach (var p in Process.GetProcessesByName("steam")) { try { p.Kill(); } catch { } p.Dispose(); }
                    Thread.Sleep(800);
                }
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                Log.Write("джарвис: Steam — вход под " + acc.Persona);
            }
            catch (Exception ex) { Log.Write("джарвис: переключение Steam — " + ex.Message); }
        });
        return "Захожу в Steam под «" + acc.Persona + "»";
    }

    // =====================================================================
    // Файлы и папки
    // =====================================================================
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

    static string Known(Guid id)
    {
        try { if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out IntPtr p) == 0) { string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; } } catch { }
        return null;
    }

    public static string Downloads => Known(new Guid("374DE290-123F-4565-9164-39C4925E467B")) ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    /// <summary>Известные папки по-русски: «загрузки», «документы», «рабочий стол»…</summary>
    public static string KnownFolder(string what)
    {
        string w = Norm(what);
        string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return w switch
        {
            var x when x.StartsWith("загрузк") || x.StartsWith("скачан") || x == "downloads" => Downloads,
            var x when x.StartsWith("документ") || x == "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            var x when x.StartsWith("рабоч") || x == "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            var x when x.StartsWith("изображен") || x.StartsWith("картинк") || x.StartsWith("фото") || x == "pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            var x when x.StartsWith("видео") || x == "videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            var x when x.StartsWith("музык") || x == "music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            var x when x.StartsWith("скриншот") => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"),
            var x when x.StartsWith("корзин") => "shell:RecycleBinFolder",
            var x when x.StartsWith("этот компьютер") || x.StartsWith("мой компьютер") || x == "компьютер" => "shell:MyComputerFolder",
            var x when x.StartsWith("пользовател") || x.StartsWith("домашн") => up,
            var x when Regex.IsMatch(x, @"^диск ([a-zа-я])$") => Regex.Match(x, @"^диск ([a-zа-я])$").Groups[1].Value.ToUpperInvariant() switch { "С" => "C", "Д" => "D", "Е" => "E", var l => l } + @":\",
            _ => null
        };
    }

    public sealed record Found(string Path, string Name, bool IsDir, DateTime Modified);

    /// <summary>Поиск файлов и папок по имени: сначала индекс Windows, если он недоступен — обход своих папок.</summary>
    public static List<Found> FindFiles(string query, int max = 8)
    {
        var res = new List<Found>();
        string q = (query ?? "").Trim();
        if (q.Length < 2) return res;
        try
        {
            // индекс Windows через ADODB (есть в любой Windows) — без лишних библиотек
            dynamic con = Activator.CreateInstance(Type.GetTypeFromProgID("ADODB.Connection"));
            dynamic rs = Activator.CreateInstance(Type.GetTypeFromProgID("ADODB.Recordset"));
            try
            {
                con.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
                string like = q.Replace("'", "''").Replace("%", "").Replace(" ", "%");
                rs.Open($"SELECT TOP {max * 3} System.ItemPathDisplay, System.ItemNameDisplay, System.ItemType, System.DateModified FROM SystemIndex " +
                        $"WHERE System.ItemNameDisplay LIKE '%{like}%' AND SCOPE='file:' ORDER BY System.DateModified DESC", con);
                while (!(bool)rs.EOF && res.Count < max)
                {
                    string path = rs.Fields.Item(0).Value as string;
                    string name = rs.Fields.Item(1).Value as string;
                    string type = rs.Fields.Item(2).Value as string;
                    object mod = rs.Fields.Item(3).Value;
                    rs.MoveNext();
                    if (string.IsNullOrEmpty(path)) continue;
                    if (path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase) || path.Contains(@"\$Recycle", StringComparison.OrdinalIgnoreCase)) continue;
                    bool dir = (type ?? "").Equals("Directory", StringComparison.OrdinalIgnoreCase) || Directory.Exists(path);
                    res.Add(new Found(path, name ?? Path.GetFileName(path), dir, mod is DateTime dt ? dt : DateTime.MinValue));
                }
            }
            finally { try { rs.Close(); } catch { } try { con.Close(); } catch { } }
        }
        catch (Exception ex) { Log.Write("джарвис: индекс Windows недоступен — " + ex.Message); }
        if (res.Count > 0) return res;

        // запасной путь — свои папки, неглубоко
        var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Downloads, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) };
        string nq = Norm(q);
        var sw = Stopwatch.StartNew();
        foreach (var root in roots.Where(Directory.Exists))
        {
            var stack = new Stack<(string, int)>(); stack.Push((root, 0));
            while (stack.Count > 0 && sw.ElapsedMilliseconds < 2500 && res.Count < max)
            {
                var (d, depth) = stack.Pop();
                try
                {
                    foreach (var e in Directory.EnumerateFileSystemEntries(d))
                    {
                        string n = Path.GetFileName(e);
                        bool isDir = Directory.Exists(e);
                        if (Norm(Path.GetFileNameWithoutExtension(n)).Contains(nq)) res.Add(new Found(e, n, isDir, File.GetLastWriteTime(e)));
                        if (isDir && depth < 4 && !n.StartsWith(".") && !n.Equals("node_modules", StringComparison.OrdinalIgnoreCase)) stack.Push((e, depth + 1));
                        if (res.Count >= max) break;
                    }
                }
                catch { }
            }
        }
        return res.OrderByDescending(f => f.Modified).ToList();
    }

    // скрипты и установщики голосом не запускаем: имя файла или окна мог подсунуть кто угодно
    static readonly HashSet<string> Risky = new(StringComparer.OrdinalIgnoreCase)
    { ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".scr", ".msi", ".msp", ".jar", ".com", ".pif", ".reg", ".cpl", ".appref-ms" };

    public static bool IsRisky(string path) => Risky.Contains(Path.GetExtension(path ?? ""));

    public static string OpenPath(string path)
    {
        if (IsRisky(path)) return L.T("Скрипты и установщики голосом не запускаю — откройте этот файл сами");
        try
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
            else if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            else if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else return "Не нашёл «" + path + "»";
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    /// <summary>Открыть известную папку или найти файл/папку по имени и открыть самое свежее совпадение.</summary>
    public static string OpenByName(string what, bool preferFolder)
    {
        string known = KnownFolder(what);
        if (known != null) { var err = OpenPath(known); return err ?? "Открываю"; }
        var found = FindFiles(what, 8);
        if (preferFolder) found = found.OrderByDescending(f => f.IsDir).ToList();
        var best = found.OrderByDescending(f => Similar(what, Path.GetFileNameWithoutExtension(f.Name)) + (preferFolder && f.IsDir ? 0.2 : 0)).FirstOrDefault();
        if (best == null) return "Не нашёл «" + what + "»";
        return OpenPath(best.Path) ?? "Открываю «" + best.Name + "»";
    }

    // =====================================================================
    // Кнопки в окнах (UI Automation): «нажми Отправить», «выбери Библиотека»
    // =====================================================================
    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class CUIAutomation { }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation
    {
        void _1(); void _2(); void _3();
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);
        void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18();
        IUIAutomationCondition CreateTrueCondition();
    }
    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationCondition { }
    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement
    {
        void _1(); void _2(); void _3();
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition condition);
        void _5(); void _6(); void _7();
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
        void _9(); void _10(); void _11(); void _12(); void _13();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetCurrentPattern(int patternId);
    }
    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElementArray { int Length { get; } IUIAutomationElement GetElement(int index); }
    [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationInvokePattern { void Invoke(); }

    const int NameProp = 30005, TypeProp = 30003, RectProp = 30001, OffscreenProp = 30022, EnabledProp = 30010;
    static readonly HashSet<int> Clickable = new() { 50000 /*Button*/, 50005 /*Link*/, 50011 /*MenuItem*/, 50019 /*TabItem*/, 50007 /*ListItem*/, 50002 /*CheckBox*/, 50013 /*RadioButton*/, 50024 /*TreeItem*/, 50020 /*Text*/, 50025 /*Custom*/, 50026 /*Group*/, 50006 /*Image*/ };

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);

    /// <summary>Названия того, что можно нажать в активном окне (для ИИ).</summary>
    public static List<string> ClickableNames(int max = 60)
    {
        var names = new List<string>();
        try
        {
            IntPtr fg = Native.GetForegroundWindow();
            var uia = (IUIAutomation)new CUIAutomation();
            var all = uia.ElementFromHandle(fg).FindAll(4, uia.CreateTrueCondition());
            int n = Math.Min(all?.Length ?? 0, 3000);
            for (int i = 0; i < n && names.Count < max; i++)
            {
                var e = all.GetElement(i);
                if (e.GetCurrentPropertyValue(TypeProp) is not int t || !Clickable.Contains(t) || t is 50020 or 50025 or 50026 or 50006) continue;
                if (e.GetCurrentPropertyValue(OffscreenProp) is bool off && off) continue;
                string nm = (e.GetCurrentPropertyValue(NameProp) as string ?? "").Trim();
                if (nm.Length is > 0 and < 60 && !names.Contains(nm)) names.Add(nm);
            }
        }
        catch { }
        return names;
    }

    /// <summary>Нажать в активном окне то, что называется похоже на name. Вызывать не из потока интерфейса.</summary>
    public static string Click(string name, bool right = false)
    {
        try
        {
            IntPtr fg = Native.GetForegroundWindow();
            var uia = (IUIAutomation)new CUIAutomation();
            var all = uia.ElementFromHandle(fg).FindAll(4, uia.CreateTrueCondition());
            int n = Math.Min(all?.Length ?? 0, 4000);
            IUIAutomationElement best = null; double bestScore = 0; double[] bestRect = null; string bestName = "";
            for (int i = 0; i < n; i++)
            {
                var e = all.GetElement(i);
                if (e.GetCurrentPropertyValue(TypeProp) is not int t || !Clickable.Contains(t)) continue;
                if (e.GetCurrentPropertyValue(OffscreenProp) is bool off && off) continue;
                string nm = (e.GetCurrentPropertyValue(NameProp) as string ?? "").Trim();
                if (nm.Length == 0 || nm.Length > 120) continue;
                double sc = Similar(name, nm);
                if (t is 50000 or 50005 or 50011 or 50019 or 50007) sc += 0.05;       // настоящие кнопки — в приоритете
                if (sc > bestScore) { bestScore = sc; best = e; bestName = nm; bestRect = e.GetCurrentPropertyValue(RectProp) as double[]; }
            }
            if (best == null || bestScore < 0.55) return "Не нашёл «" + name + "» в этом окне";
            if (bestRect != null && bestRect.Length >= 4 && bestRect[2] > 1 && bestRect[3] > 1)
            {
                int cx = (int)(bestRect[0] + bestRect[2] / 2), cy = (int)(bestRect[1] + bestRect[3] / 2);
                if (GetAncestor(WindowFromPoint(new POINT { X = cx, Y = cy }), 2) == GetAncestor(fg, 2))
                {
                    SetCursorPos(cx, cy); Thread.Sleep(30);
                    RemoteInput.Click(right);
                    return "Нажимаю «" + bestName + "»";
                }
            }
            if (!right && best.GetCurrentPattern(10000) is IUIAutomationInvokePattern inv) { inv.Invoke(); return "Нажимаю «" + bestName + "»"; }
            return "«" + bestName + "» сейчас не нажать";
        }
        catch (Exception ex) { return "Не получилось: " + ex.Message; }
    }
}
