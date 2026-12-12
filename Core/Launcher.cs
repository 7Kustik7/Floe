using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace MyNotch.Core;

/// <summary>Что можно запустить: программа, команда MyNotch, расчёт или поиск в интернете.</summary>
public sealed class LaunchItem
{
    public string Name = "";
    public string Target = "";       // «shell:AppsFolder\…», путь к файлу или id команды
    public string Kind = "app";      // app, cmd, calc, web
    public string Hint = "";
    public string Glyph = "";
    public SKBitmap Icon;
    public bool IconTried;
    public string Lower = "", Initials = "";
    public float Score;
}

/// <summary>
/// Быстрый запуск: все программы Windows (как в меню «Пуск», включая приложения из Microsoft Store),
/// команды MyNotch, калькулятор и поиск в интернете. Список строится один раз в фоне.
/// </summary>
public static class Launcher
{
    public static List<LaunchItem> Apps { get; private set; } = new();
    public static bool Ready { get; private set; }
    public static event Action Changed;
    static bool building;
    static DateTime builtAt;

    public static void EnsureIndex(bool force = false)
    {
        if (building || (!force && Ready && (DateTime.Now - builtAt).TotalMinutes < 10)) return;
        building = true;
        var t = new Thread(() =>
        {
            var list = new List<LaunchItem>();
            try { list = FromAppsFolder(); } catch (Exception ex) { Log.Write("launcher: " + ex.Message); }
            if (list.Count == 0) try { list = FromStartMenu(); } catch { }
            foreach (var i in list) Prepare(i);
            list = list.GroupBy(i => i.Lower).Select(g => g.First()).OrderBy(i => i.Name).ToList();
            AppHost.Dq?.TryEnqueue(() => { Apps = list; Ready = true; builtAt = DateTime.Now; building = false; Changed?.Invoke(); });
        }) { IsBackground = true, Name = "Floe launcher index" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    static void Prepare(LaunchItem i)
    {
        i.Lower = i.Name.ToLowerInvariant();
        i.Initials = new string(i.Name.Split(new[] { ' ', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToLowerInvariant(w[0])).ToArray());
    }

    // все приложения, как в «Пуск → Все приложения»
    static List<LaunchItem> FromAppsFolder()
    {
        var list = new List<LaunchItem>();
        var type = Type.GetTypeFromProgID("Shell.Application");
        if (type == null) return list;
        dynamic shell = Activator.CreateInstance(type);
        dynamic folder = shell.NameSpace("shell:AppsFolder");
        if (folder == null) return list;
        foreach (dynamic item in folder.Items())
        {
            string name = item.Name, path = item.Path;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
            string low = name.ToLowerInvariant();
            if (low.Contains("uninstall") || low.Contains("удален") || low.Contains("readme") || low.EndsWith(".url") || low.Contains("help")) continue;
            list.Add(new LaunchItem { Name = name, Target = "shell:AppsFolder\\" + path, Kind = "app", Hint = "Программа" });
        }
        Marshal.FinalReleaseComObject(shell);
        return list;
    }

    // запасной путь: ярлыки меню «Пуск»
    static List<LaunchItem> FromStartMenu()
    {
        var list = new List<LaunchItem>();
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (n.Contains("uninstall", StringComparison.OrdinalIgnoreCase) || n.Contains("удал", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new LaunchItem { Name = n, Target = f, Kind = "app", Hint = "Программа" });
            }
        }
        return list;
    }

    // ----- команды MyNotch -----
    static readonly (string name, string id, string glyph, string hint)[] Commands =
    {
        ("Настройки Floe (Floe Studio)", "settings", "", "Команда"),
        ("Выключить / включить микрофон", "mic", "", "Команда"),
        ("Очистить оперативную память", "ram", "", "Команда"),
        ("Буфер обмена", "clip", "", "Команда"),
        ("Скриншот", "shot", "", "Команда"),
        ("Пипетка: цвет под курсором", "color", "", "Команда"),
        ("Параметры Windows", "ms-settings:", "", "Windows"),
        ("Диспетчер задач", "taskmgr", "", "Windows"),
        ("Корзина", "recycle", "", "Windows"),
        ("Заблокировать компьютер", "lock", "", "Windows"),
        ("Спящий режим", "sleep", "", "Windows"),
    };
    static List<LaunchItem> commandItems;

    /// <summary>Строка с ошибкой раскладки: «сркщьу» → «chrome», «ntktuhfv» → «телеграм».</summary>
    static readonly string ru = "йцукенгшщзхъфывапролджэячсмитьбю.ё", en = "qwertyuiop[]asdfghjkl;'zxcvbnm,./`";
    static string Swap(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char ch in s)
        {
            int i = ru.IndexOf(ch); if (i >= 0) { sb.Append(en[i]); continue; }
            int j = en.IndexOf(ch); if (j >= 0) { sb.Append(ru[j]); continue; }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    static float ScoreOf(LaunchItem i, string q)
    {
        if (q.Length == 0) return 0;
        if (i.Lower == q) return 100;
        if (i.Lower.StartsWith(q)) return 80 - i.Lower.Length * 0.1f;
        if (i.Lower.Split(' ', '-', '_', '.').Any(w => w.StartsWith(q))) return 60 - i.Lower.Length * 0.1f;
        if (q.Length >= 2 && i.Initials.StartsWith(q)) return 50;
        int k = i.Lower.IndexOf(q, StringComparison.Ordinal);
        if (k >= 0) return 40 - k * 0.5f;
        return 0;
    }

    public static List<LaunchItem> Search(string query, int max = 8)
    {
        commandItems ??= Commands.Select(c => { var it = new LaunchItem { Name = c.name, Target = c.id, Kind = "cmd", Glyph = c.glyph, Hint = c.hint }; Prepare(it); return it; }).ToList();
        string q = (query ?? "").Trim().ToLowerInvariant();
        var res = new List<LaunchItem>();
        if (q.Length == 0) return res;

        // калькулятор
        if (System.Text.RegularExpressions.Regex.IsMatch(q, @"^[\d\s+\-*/().,%]+$") && q.IndexOfAny(new[] { '+', '-', '*', '/', '%' }) > 0)
        {
            try
            {
                string expr = q.Replace(',', '.');
                var v = new System.Data.DataTable().Compute(expr, null);
                double d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                string txt = Math.Round(d, 6).ToString("0.######", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
                res.Add(new LaunchItem { Name = "= " + txt, Target = txt, Kind = "calc", Glyph = "", Hint = "Enter — скопировать" });
            }
            catch { }
        }

        var usage = Store.S.LauncherUsage;
        string q2 = Swap(q);
        foreach (var i in Apps.Concat(commandItems))
        {
            float s = Math.Max(ScoreOf(i, q), ScoreOf(i, q2) * 0.9f);
            if (s <= 0) continue;
            if (usage.TryGetValue(i.Target, out int n)) s += Math.Min(25, n * 3);
            i.Score = s;
            res.Add(i);
        }
        res = res.OrderByDescending(i => i.Kind == "calc" ? 1000 : i.Score).Take(max).ToList();
        if (Store.S.LauncherWeb)
            res.Add(new LaunchItem { Name = $"Найти в интернете: «{query.Trim()}»", Target = query.Trim(), Kind = "web", Glyph = "", Hint = "Браузер" });
        return res;
    }

    public static IEnumerable<LaunchItem> Frequent(int max)
    {
        var usage = Store.S.LauncherUsage;
        return Apps.Where(a => usage.ContainsKey(a.Target)).OrderByDescending(a => usage[a.Target]).Take(max);
    }

    public static LaunchItem Find(string target) =>
        Apps.FirstOrDefault(a => string.Equals(a.Target, target, StringComparison.OrdinalIgnoreCase))
        ?? new LaunchItem { Name = Path.GetFileNameWithoutExtension(target.Split('\\').Last()), Target = target, Kind = "app" };

    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);

    public static void Run(LaunchItem i)
    {
        try
        {
            switch (i.Kind)
            {
                case "calc":
                    ClipboardIO.WriteText(AppHost.Island.Hwnd, i.Target);
                    AppHost.Island.ShowPeek("", i.Target + " скопировано", null, Render.Themes.Accent);
                    return;
                case "web":
                    Process.Start(new ProcessStartInfo("https://www.google.com/search?q=" + Uri.EscapeDataString(i.Target)) { UseShellExecute = true });
                    return;
                case "cmd":
                    RunCommand(i.Target);
                    return;
            }
            if (i.Target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + i.Target + "\"") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo(i.Target) { UseShellExecute = true });
            var u = Store.S.LauncherUsage;
            u[i.Target] = (u.TryGetValue(i.Target, out int n) ? n : 0) + 1;
            Store.SaveSoon();
        }
        catch (Exception ex) { Log.Write("launch: " + ex.Message); AppHost.Island.ShowPeek("", "Не удалось запустить", i.Name, new SKColor(255, 69, 58)); }
    }

    static void RunCommand(string id)
    {
        switch (id)
        {
            case "settings": AppHost.OpenSettings(); break;
            case "mic": AppHost.ToggleMic(); break;
            case "ram": Cleaner.CleanRam(false); break;
            case "clip": AppHost.Island.Expand(true); AppHost.Island.Select("clipboard"); AppHost.Island.Clip?.FocusSearch(); break;
            case "shot": Native.Press(0x5B, 0x10, 0x53); break;
            case "color": AppHost.PickColor(); break;
            case "taskmgr": Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); break;
            case "recycle": Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true }); break;
            case "lock": LockWorkStation(); break;
            case "sleep": SetSuspendState(false, false, false); break;
            default: Process.Start(new ProcessStartInfo(id) { UseShellExecute = true }); break;
        }
    }

    // ----- значки: как в «Пуске», через оболочку Windows -----
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbitmap); }
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, ref BITMAP bmp);
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    public static SKBitmap IconFor(LaunchItem i)
    {
        if (i.IconTried) return i.Icon;
        i.IconTried = true;
        if (i.Kind != "app") return null;
        try
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(i.Target, IntPtr.Zero, ref iid, out var f) != 0 || f == null) return null;
            try
            {
                if (f.GetImage(new SIZE { cx = 48, cy = 48 }, 0x1 /*BIGGERSIZEOK*/ | 0x4 /*ICONONLY*/, out IntPtr hb) != 0 || hb == IntPtr.Zero) return null;
                try { i.Icon = FromHBitmap(hb); }
                finally { Native.DeleteObject(hb); }
            }
            finally { Marshal.ReleaseComObject(f); }
        }
        catch { }
        return i.Icon;
    }

    static SKBitmap FromHBitmap(IntPtr hb)
    {
        var bm = new BITMAP();
        if (GetObject(hb, Marshal.SizeOf<BITMAP>(), ref bm) == 0 || bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        var src = new byte[bm.bmWidthBytes * h];
        Marshal.Copy(bm.bmBits, src, 0, src.Length);
        var dst = new byte[w * h * 4];
        bool bottomUp = bm.bmHeight > 0;
        for (int y = 0; y < h; y++)
        {
            int sy = bottomUp ? h - 1 - y : y;
            Buffer.BlockCopy(src, sy * bm.bmWidthBytes, dst, y * w * 4, w * 4);
        }
        Marshal.Copy(dst, 0, bmp.GetPixels(), dst.Length);
        return bmp;
    }
}
