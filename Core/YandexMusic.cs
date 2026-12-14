using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MyNotch.Core;

/// <summary>
/// Лайк и дизлайк в Яндекс Музыке. У Яндекс Музыки нет открытого API для этого, поэтому Floe нажимает
/// кнопки «Нравится» / «Не нравится» в плеере через специальные возможности Windows (UI Automation) —
/// так же, как экранный диктор. Работает и с приложением, и с вкладкой в браузере.
/// </summary>
public static class YandexMusic
{
    // ---- минимальные COM-интерфейсы UI Automation (порядок методов как в UIAutomationClient.h) ----
    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class CUIAutomation { }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation
    {
        void _CompareElements(); void _CompareRuntimeIds(); void _GetRootElement();
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);
        void _ElementFromPoint(); void _GetFocusedElement(); void _GetRootElementBuildCache(); void _ElementFromHandleBuildCache();
        void _ElementFromPointBuildCache(); void _GetFocusedElementBuildCache(); void _CreateTreeWalker(); void _ControlViewWalker();
        void _ContentViewWalker(); void _RawViewWalker(); void _RawViewCondition(); void _ControlViewCondition(); void _ContentViewCondition();
        void _CreateCacheRequest(); void _CreateTrueCondition(); void _CreateFalseCondition();
        IUIAutomationCondition CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value);
    }

    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationCondition { }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement
    {
        void _SetFocus(); void _GetRuntimeId();
        IUIAutomationElement FindFirst(int scope, IUIAutomationCondition condition);
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition condition);
        void _FindFirstBuildCache(); void _FindAllBuildCache(); void _BuildUpdatedCache();
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
        void _GetCurrentPropertyValueEx(); void _GetCachedPropertyValue(); void _GetCachedPropertyValueEx();
        void _GetCurrentPatternAs(); void _GetCachedPatternAs();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetCurrentPattern(int patternId);
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElementArray
    {
        int Length { get; }
        IUIAutomationElement GetElement(int index);
    }

    [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationInvokePattern { void Invoke(); }

    const int TreeScope_Descendants = 4;
    const int UIA_ControlTypePropertyId = 30003, UIA_NamePropertyId = 30005, UIA_BoundingRectanglePropertyId = 30001, UIA_IsOffscreenPropertyId = 30022;
    const int UIA_ButtonControlTypeId = 50000, UIA_InvokePatternId = 10000;

    static readonly string[] AppProcs = { "Яндекс Музыка", "Yandex Music", "YandexMusic", "yandex-music" };
    static bool loggedNames;

    /// <summary>Окно Яндекс Музыки: приложение или вкладка браузера.</summary>
    public static IntPtr FindWindow()
    {
        foreach (var name in AppProcs)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                IntPtr h = p.MainWindowHandle; p.Dispose();
                if (h != IntPtr.Zero) return h;
            }
        }
        IntPtr found = IntPtr.Zero;
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            string t = Native.TitleOf(h);
            if (t.Contains("Яндекс Музык", StringComparison.OrdinalIgnoreCase) || t.Contains("Yandex Music", StringComparison.OrdinalIgnoreCase)
                || t.Contains("Яндекс.Музык", StringComparison.OrdinalIgnoreCase)) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static bool avail; static long availAt;
    /// <summary>Открыта ли Яндекс Музыка (проверка не чаще раза в 5 секунд).</summary>
    public static bool Available
    {
        get
        {
            long now = Environment.TickCount64;
            if (now - availAt > 5000) { availAt = now; try { avail = FindWindow() != IntPtr.Zero; } catch { avail = false; } }
            return avail;
        }
    }

    static bool IsDislike(string n) => n.Contains("не нравится") || n.Contains("dislike") || n.Contains("не рекомендовать") || n.Contains("не показывать");
    static bool IsLike(string n) => !IsDislike(n) && (n.Contains("нравится") || n.Contains("like") || n.Contains("в коллекцию") || n.Contains("из коллекции"));

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

    /// <summary>Щелчок мышью по центру кнопки, если её не закрывает другое окно. Курсор и активное окно возвращаются на место.</summary>
    static bool RealClick(IntPtr hwnd, double[] r)
    {
        if (IsIconic(hwnd)) return false;
        int cx = (int)(r[0] + r[2] / 2), cy = (int)(r[1] + r[3] / 2);
        var pt = new POINT { X = cx, Y = cy };
        if (GetAncestor(WindowFromPoint(pt), 2 /*GA_ROOT*/) != hwnd) return false;   // кнопку что-то закрывает
        Native.GetCursorPos(out POINT old);
        IntPtr fg = Native.GetForegroundWindow();
        SetCursorPos(cx, cy);
        Thread.Sleep(15);
        RemoteInput.Click(false);
        Thread.Sleep(40);
        SetCursorPos(old.X, old.Y);
        if (fg != IntPtr.Zero && fg != hwnd) AppHost.Dq?.TryEnqueue(() => Native.ActivateWindow(fg));
        return true;
    }

    // ---------- через API Яндекс Музыки (нужен токен, окно плеера не нужно) ----------
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };
    static string uid, uidFor;

    /// <summary>Достаёт токен из вставленной ссылки (…#access_token=…&…) или принимает его как есть.</summary>
    public static string ParseToken(string input)
    {
        input = (input ?? "").Trim();
        var m = System.Text.RegularExpressions.Regex.Match(input, @"access_token=([^&\s]+)");
        if (m.Success) return m.Groups[1].Value;
        return System.Text.RegularExpressions.Regex.IsMatch(input, @"^[A-Za-z0-9_\-]{20,}$") ? input : "";
    }

    static async Task<System.Text.Json.JsonElement> Api(HttpMethod method, string path, string form = null)
    {
        var req = new HttpRequestMessage(method, "https://api.music.yandex.net" + path);
        req.Headers.TryAddWithoutValidation("Authorization", "OAuth " + Store.S.YmToken);
        req.Headers.TryAddWithoutValidation("X-Yandex-Music-Client", "YandexMusicAndroid/24023621");
        if (form != null) req.Content = new StringContent(form, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded");
        using var res = await http.SendAsync(req);
        string body = await res.Content.ReadAsStringAsync();
        if ((int)res.StatusCode == 401 || (int)res.StatusCode == 403) throw new UnauthorizedAccessException();
        res.EnsureSuccessStatusCode();
        return System.Text.Json.JsonDocument.Parse(body).RootElement;
    }

    static string Norm(string s)
    {
        s = System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\(.*?\)|\[.*?\]", "");
        s = s.Replace('ё', 'е');
        return System.Text.RegularExpressions.Regex.Replace(s, @"[^\p{L}\p{N}]+", " ").Trim();
    }

    /// <summary>Проверка токена: имя аккаунта или null.</summary>
    public static async Task<string> CheckToken()
    {
        var r = await Api(HttpMethod.Get, "/account/status");
        var acc = r.GetProperty("result").GetProperty("account");
        uid = acc.GetProperty("uid").ToString(); uidFor = Store.S.YmToken;
        return acc.TryGetProperty("login", out var lg) ? lg.GetString() : uid;
    }

    static async Task<string> RateByApi(bool like, string title, string artist)
    {
        if (uid == null || uidFor != Store.S.YmToken) await CheckToken();
        var sr = await Api(HttpMethod.Get, "/search?type=track&page=0&nocorrect=false&text=" + Uri.EscapeDataString((artist + " " + title).Trim()));
        if (!sr.GetProperty("result").TryGetProperty("tracks", out var tr)) return "Трек не найден в Яндекс Музыке";
        string nt = Norm(title), na = Norm(artist);
        string id = null, album = null;
        foreach (var t in tr.GetProperty("results").EnumerateArray().Take(8))
        {
            string tt = Norm(t.GetProperty("title").GetString());
            bool titleOk = tt == nt || tt.StartsWith(nt) || nt.StartsWith(tt);
            bool artOk = na.Length == 0 || t.GetProperty("artists").EnumerateArray().Any(a => na.Contains(Norm(a.GetProperty("name").GetString())));
            if (!titleOk || !artOk) continue;
            id = t.GetProperty("id").ToString();
            var albums = t.GetProperty("albums");
            if (albums.GetArrayLength() > 0) album = albums[0].GetProperty("id").ToString();
            break;
        }
        if (id == null) return "Трек не найден в Яндекс Музыке";
        string ids = album != null ? id + ":" + album : id;
        await Api(HttpMethod.Post, $"/users/{uid}/{(like ? "likes" : "dislikes")}/tracks/add-multiple", "track-ids=" + Uri.EscapeDataString(ids));
        Log.Write($"яндекс музыка: {(like ? "лайк" : "дизлайк")} через API — {artist} — {title} ({ids})");
        if (!like) AppHost.Dq?.TryEnqueue(() => AppHost.Media.Next());   // плеер сам не переключит — переключаем мы
        return like ? "Нравится ♥" : "Не нравится — дальше";
    }

    /// <summary>Нажать «Нравится» (like = true) или «Не нравится». Вызывать не из потока интерфейса.
    /// С токеном — через API (окно плеера не нужно), без токена — кнопкой в окне.</summary>
    public static string Rate(bool like)
    {
        if (!string.IsNullOrEmpty(Store.S.YmToken))
        {
            try
            {
                string title = AppHost.Media.Title, artist = AppHost.Media.Artist;
                if (!string.IsNullOrWhiteSpace(title)) return RateByApi(like, title, artist).GetAwaiter().GetResult();
            }
            catch (UnauthorizedAccessException) { Log.Write("яндекс музыка: токен не подходит — пробую кнопкой в окне"); }
            catch (Exception ex) { Log.Write("яндекс музыка: API — " + ex.Message); }
        }
        return RateInWindow(like);
    }

    static string RateInWindow(bool like)
    {
        IntPtr hwnd = FindWindow();
        if (hwnd == IntPtr.Zero) return "Окно Яндекс Музыки не найдено — откройте приложение или вкладку";
        return ClickRate(hwnd, like, IsLike, IsDislike, "яндекс музыка", like ? "Нравится ♥" : "Не нравится — дальше", null)
            ?? (like ? "Кнопка «Нравится» не найдена" : "Кнопка «Не нравится» не найдена (она есть только в Моей волне)");
    }

    /// <summary>Найти в окне плеера кнопку «нравится»/«не нравится» и нажать её (общая для всех плееров).</summary>
    public static string ClickRate(IntPtr hwnd, bool like, Func<string, bool> isLike, Func<string, bool> isDislike, string who, string okText, string notFound)
    {
        try
        {
            var uia = (IUIAutomation)new CUIAutomation();
            var root = uia.ElementFromHandle(hwnd);
            var cond = uia.CreatePropertyCondition(UIA_ControlTypePropertyId, UIA_ButtonControlTypeId);
            // браузер и Electron строят дерево доступности при первом запросе — даём им чуть-чуть времени
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var all = root.FindAll(TreeScope_Descendants, cond);
                IUIAutomationElement best = null; double bestY = double.MinValue; double[] bestR = null;
                var seen = new List<string>();
                int n = all?.Length ?? 0;
                for (int i = 0; i < n; i++)
                {
                    var el = all.GetElement(i);
                    string name = (el.GetCurrentPropertyValue(UIA_NamePropertyId) as string ?? "").Trim().ToLowerInvariant();
                    if (name.Length == 0) continue;
                    if (name.Contains("рав") || name.Contains("like") || name.Contains("коллекц") || name.Contains("любим") || name.Contains("library")) seen.Add(name);
                    if (like ? !isLike(name) : !isDislike(name)) continue;
                    if (el.GetCurrentPropertyValue(UIA_IsOffscreenPropertyId) is bool off && off) continue;
                    // в плеере кнопка ниже всех (панель плеера внизу окна)
                    var rect = el.GetCurrentPropertyValue(UIA_BoundingRectanglePropertyId) as double[];
                    double y = rect != null && rect.Length >= 4 ? rect[1] : 0;
                    if (y > bestY) { bestY = y; best = el; bestR = rect; }
                }
                if (!loggedNames && seen.Count > 0) { loggedNames = true; Log.Write(who + ": кнопки — " + string.Join(" | ", seen.Distinct().Take(20))); }
                if (best != null)
                {
                    // Сайт Яндекс Музыки не реагирует на «нажатие» через специальные возможности —
                    // поэтому, если кнопка видна на экране, щёлкаем по ней настоящей мышью и сразу возвращаем курсор и окно.
                    if (bestR != null && bestR.Length >= 4 && bestR[2] > 2 && bestR[3] > 2 && RealClick(hwnd, bestR))
                        return okText;
                    var inv = best.GetCurrentPattern(UIA_InvokePatternId) as IUIAutomationInvokePattern;
                    if (inv == null) return "Кнопка найдена, но не нажимается";
                    inv.Invoke();
                    return okText + " (если не сработало — откройте окно с музыкой)";
                }
                Thread.Sleep(350);
            }
            Log.Write($"{who}: кнопка «{(like ? "Нравится" : "Не нравится")}» не найдена");
            return null;   // null — не нашли: можно попробовать другой способ
        }
        catch (Exception ex) { Log.Write(who + ": " + ex.Message); return "Не получилось: " + ex.Message; }
    }
}

/// <summary>Мышь и клавиатура с телефона: тачпад, ввод текста, клавиши для презентаций.</summary>
public static class RemoteInput
{
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

    static void Send(params INPUT[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    static INPUT Mouse(uint flags, int dx = 0, int dy = 0, int data = 0) => new() { type = 0, u = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = flags, mouseData = unchecked((uint)data) } } };
    static INPUT Key(ushort vk, bool up, bool unicode = false, ushort scan = 0) => new()
    { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wVk = unicode ? (ushort)0 : vk, wScan = scan, dwFlags = (up ? 2u : 0u) | (unicode ? 4u : 0u) } } };

    public static void Move(int dx, int dy) => Send(Mouse(0x0001, Math.Clamp(dx, -400, 400), Math.Clamp(dy, -400, 400)));
    public static void Click(bool right) => Send(Mouse(right ? 0x0008u : 0x0002u), Mouse(right ? 0x0010u : 0x0004u));
    public static void Scroll(int notches) => Send(Mouse(0x0800, data: Math.Clamp(notches, -10, 10) * 120));

    public static void Type(string text)
    {
        var list = new List<INPUT>();
        foreach (char ch in text.Replace("\r\n", "\n"))
        {
            if (ch == '\n') { list.Add(Key(0x0D, false)); list.Add(Key(0x0D, true)); continue; }
            list.Add(Key(0, false, true, ch)); list.Add(Key(0, true, true, ch));
        }
        if (list.Count > 0) Send(list.ToArray());
    }

    static readonly Dictionary<string, ushort[]> Keys = new()
    {
        ["enter"] = new ushort[] { 0x0D }, ["backspace"] = new ushort[] { 0x08 }, ["esc"] = new ushort[] { 0x1B }, ["tab"] = new ushort[] { 0x09 },
        ["space"] = new ushort[] { 0x20 }, ["left"] = new ushort[] { 0x25 }, ["up"] = new ushort[] { 0x26 }, ["right"] = new ushort[] { 0x27 },
        ["down"] = new ushort[] { 0x28 }, ["f5"] = new ushort[] { 0x74 }, ["shiftf5"] = new ushort[] { 0x10, 0x74 }, ["f11"] = new ushort[] { 0x7A },
        ["win"] = new ushort[] { 0x5B }, ["altf4"] = new ushort[] { 0x12, 0x73 }, ["alttab"] = new ushort[] { 0x12, 0x09 }, ["desktop"] = new ushort[] { 0x5B, 0x44 },
        ["pgup"] = new ushort[] { 0x21 }, ["pgdn"] = new ushort[] { 0x22 }, ["b"] = new ushort[] { 0x42 }, ["copy"] = new ushort[] { 0x11, 0x43 }, ["paste"] = new ushort[] { 0x11, 0x56 },
    };

    static readonly Dictionary<string, ushort> Mods = new() { ["ctrl"] = 0x11, ["shift"] = 0x10, ["alt"] = 0x12, ["win"] = 0x5B };

    /// <summary>Сочетание вида «ctrl+shift+tab», «alt+left», «f5», «ctrl+t».</summary>
    public static bool Combo(string combo)
    {
        var parts = (combo ?? "").ToLowerInvariant().Replace(" ", "").Split('+', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        if (parts.Length == 1 && Keys.ContainsKey(parts[0])) return Press(parts[0]);
        var ks = new List<ushort>();
        foreach (var p in parts)
        {
            if (Mods.TryGetValue(p, out var mk)) ks.Add(mk);
            else if (Keys.TryGetValue(p, out var arr) && arr.Length == 1) ks.Add(arr[0]);
            else if (p.Length == 1 && char.IsLetterOrDigit(p[0]) && p[0] < 128) ks.Add(char.ToUpperInvariant(p[0]));
            else if (p.Length is 2 or 3 && p[0] == 'f' && int.TryParse(p[1..], out int fn) && fn is >= 1 and <= 12) ks.Add((ushort)(0x6F + fn));
            else if (p == "delete" || p == "del") ks.Add(0x2E);
            else if (p == "home") ks.Add(0x24);
            else if (p == "end") ks.Add(0x23);
            else return false;
        }
        var list = new List<INPUT>();
        foreach (var k in ks) list.Add(Key(k, false));
        for (int i = ks.Count - 1; i >= 0; i--) list.Add(Key(ks[i], true));
        Send(list.ToArray());
        return true;
    }

    public static bool Press(string name)
    {
        if (!Keys.TryGetValue(name, out var ks)) return false;
        var list = new List<INPUT>();
        foreach (var k in ks) list.Add(Key(k, false));
        for (int i = ks.Length - 1; i >= 0; i--) list.Add(Key(ks[i], true));
        Send(list.ToArray());
        return true;
    }
}
