using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>Нижняя панель задач в виде острова: Пуск, поиск, представление задач, программы с живыми превью окон,
/// язык ввода, сеть/звук/батарея, часы и «показать рабочий стол».</summary>
public sealed class DockWindow : LayeredWindow, IFrame
{
    const float DockH = 52, WinH = 270, Cell = 44, IconSize = 28;
    static float Gap => Store.S.DockGap;                       // отступ от низа — из настроек
    static float SizeK => Store.S.DockSizePct / 100f;          // общий размер панели
    float DockLeft(float ww, float dw) => Store.S.DockAlign == 1 ? 12 : ww / 2 - dw / 2;

    sealed class App
    {
        public string Key, Path, Title = "";
        public List<IntPtr> Wins = new();
        public SKBitmap Icon;
        public bool Pinned;
        public float Mag = 1, X = float.NaN, Appear;
    }

    readonly List<App> apps = new();
    readonly Dictionary<uint, string> pidPath = new();
    readonly uint myPid = (uint)Environment.ProcessId;
    readonly bool win11 = Store.IsWin11;
    readonly UiState ui = new();
    readonly Spring width = new(300), slide = new(0);
    readonly WinEventProc evProc;
    IntPtr ev1, ev2;
    bool enabled, sleeping, dirty = true, abRegistered;
    uint abMsg;
    RECT abRect;
    long lastEnum, lastTop, enumSoonAt;
    string lastClock = "";
    float mouseX = -1, mouseY = -1;
    Monitors.Info mon;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    long Now => clock.ElapsedMilliseconds;

    public bool IsOn => enabled;

    public DockWindow() : base("Floe Dock")
    {
        shellMsg = Native.RegisterWindowMessage("SHELLHOOK");
        Handlers.Add(OnShellHook);
        Handlers.Add(OnMiddleClick);
        evProc = (h, e, hwnd, idObj, idChild, th, t) =>
        {
            if (idObj != 0 || sleeping) return;
            enumSoonAt = Now + 250;
            dirty = true;
            Frames.Kick();
        };
        Handlers.Add(OnAppBarMessage);
    }

    // ===================== Включение =====================

    public void Enable()
    {
        if (enabled) return;
        enabled = true;
        Taskbar.Hide();
        RegisterAppBar();
        Place();
        ev1 = Native.SetWinEventHook(3, 3, IntPtr.Zero, evProc, 0, 0, 0);
        ev2 = Native.SetWinEventHook(0x16, 0x17, IntPtr.Zero, evProc, 0, 0, 0);
        DockNative.RegisterShellHookWindow(Hwnd);
        TrayService.Changed += OnTrayChanged;
        if (Store.S.DockTrayIcons) TrayService.Start(TrayRect());
        Enumerate();
        dirty = true;
        Frames.Add(this);
    }

    public void Disable()
    {
        if (!enabled) return;
        enabled = false;
        Frames.Remove(this);
        if (ev1 != IntPtr.Zero) Native.UnhookWinEvent(ev1);
        if (ev2 != IntPtr.Zero) Native.UnhookWinEvent(ev2);
        ev1 = ev2 = IntPtr.Zero;
        DockNative.DeregisterShellHookWindow(Hwnd);
        TrayService.Changed -= OnTrayChanged;
        TrayService.Stop();
        trayOpen = false;
        backing?.Hide(); backingKey = null;
        HidePreviewHosts();
        flashing.Clear();
        UnregisterAppBar();
        Hide();
        Taskbar.Restore();
    }

    public void SetSleeping(bool s)
    {
        sleeping = s;
        if (!enabled) return;
        if (s) { Hide(); HidePreviewHosts(); backing?.Hide(); backingKey = null; } else { dirty = true; Frames.Kick(); }
    }

    public void SettingsChanged()
    {
        if (!enabled) return;
        UnregisterAppBar();
        RegisterAppBar();
        Place();
        foreach (var a in apps) a.Pinned = Store.S.DockPinned.Contains(a.Path ?? "", StringComparer.OrdinalIgnoreCase);
        if (Store.S.DockTrayIcons && Store.S.DockTray) { TrayService.Start(TrayRect()); TrayService.Move(TrayRect()); }
        else { TrayService.Stop(); trayOpen = false; }
        dirty = true;
        Frames.Kick();
    }

    // ===================== Резерв места у нижнего края =====================

    APPBARDATA Abd() => new() { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = Hwnd };

    void RegisterAppBar()
    {
        if (abRegistered || Store.S.DockAutoHide || Store.S.DockHideMaximized || Store.S.DockSmartHide) return;
        abMsg = Native.RegisterWindowMessage("FloeDock4AppBar");
        var d = Abd();
        d.uCallbackMessage = abMsg;
        Native.SHAppBarMessage(0, ref d);
        abRegistered = true;
        SetAppBarPos();
    }

    void SetAppBarPos()
    {
        mon = Monitors.Pick(Store.S.Monitor == -2 ? -1 : Store.S.Monitor);
        float sc = Monitors.DpiOf(mon.Handle) / 96f * SizeK;
        int reserve = (int)Math.Ceiling((DockH + Gap + 4) * sc);
        var d = Abd();
        d.uEdge = 3;
        d.rc.Left = mon.Bounds.Left; d.rc.Right = mon.Bounds.Right; d.rc.Bottom = mon.Bounds.Bottom; d.rc.Top = d.rc.Bottom - reserve;
        Native.SHAppBarMessage(2, ref d);
        d.rc.Top = d.rc.Bottom - reserve;
        Native.SHAppBarMessage(3, ref d);
        abRect = d.rc;
    }

    void UnregisterAppBar()
    {
        if (!abRegistered) return;
        var d = Abd();
        Native.SHAppBarMessage(1, ref d);
        abRegistered = false;
    }

    bool OnAppBarMessage(uint m, IntPtr w, IntPtr l)
    {
        if (abRegistered && m == abMsg)
        {
            if (w.ToInt32() == 1) { SetAppBarPos(); Place(); }
            return true;
        }
        return false;
    }

    void Place()
    {
        mon = Monitors.Pick(Store.S.Monitor == -2 ? -1 : Store.S.Monitor);
        Scale = Monitors.DpiOf(mon.Handle) / 96f * SizeK;
        int h = (int)Math.Ceiling(WinH * Scale);
        int w = mon.Bounds.Right - mon.Bounds.Left;
        SetBounds(mon.Bounds.Left, mon.Bounds.Bottom - h, w, h);
        dirty = true;
    }

    protected override void OnDisplayChanged() { if (enabled) { SetAppBarPos(); Place(); } }

    // ===================== Окна программ =====================

    bool Valid(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.GetWindow(h, 4) != IntPtr.Zero) return false;
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        bool appWin = (ex & Native.WS_EX_APPWINDOW) != 0;
        if (!appWin && ((ex & Native.WS_EX_TOOLWINDOW) != 0 || (ex & Native.WS_EX_NOACTIVATE) != 0)) return false;
        if (Native.GetWindowTextLength(h) == 0) return false;
        if (Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
        string cls = Native.ClassOf(h);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        Native.GetWindowThreadProcessId(h, out uint pid);
        return pid != myPid;
    }

    string PathOf(IntPtr h)
    {
        Native.GetWindowThreadProcessId(h, out uint pid);
        if (pidPath.TryGetValue(pid, out var p)) return p;
        p = null;
        IntPtr hp = Native.OpenProcess(0x1000, false, pid);
        if (hp != IntPtr.Zero)
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            if (Native.QueryFullProcessImageName(hp, 0, sb, ref size)) p = sb.ToString();
            Native.CloseHandle(hp);
        }
        if (pidPath.Count > 300) pidPath.Clear();
        pidPath[pid] = p;
        return p;
    }

    void Enumerate()
    {
        lastEnum = Now;
        var found = new List<IntPtr>();
        Native.EnumWindows((h, l) => { if (Valid(h)) found.Add(h); return true; }, IntPtr.Zero);
        var groups = new Dictionary<string, (string path, List<IntPtr> wins)>();
        var order = new List<string>();
        foreach (var h in found)
        {
            string path = PathOf(h);
            string key = path == null || path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? "w:" + h.ToInt64() : path.ToLowerInvariant();
            if (!groups.TryGetValue(key, out var g)) { g = (path, new List<IntPtr>()); groups[key] = g; order.Add(key); }
            g.wins.Add(h);
        }
        // закреплённые — всегда на панели
        foreach (var p in Store.S.DockPinned)
        {
            string key = p.ToLowerInvariant();
            if (!groups.ContainsKey(key)) { groups[key] = (p, new List<IntPtr>()); order.Insert(0, key); }
        }
        bool changed = false;
        foreach (var a in apps.ToList())
            if (!groups.ContainsKey(a.Key)) { apps.Remove(a); changed = true; }
        foreach (var key in order)
        {
            var (path, wins) = groups[key];
            var a = apps.FirstOrDefault(x => x.Key == key);
            if (a == null)
            {
                a = new App { Key = key, Path = path, Pinned = path != null && Store.S.DockPinned.Contains(path, StringComparer.OrdinalIgnoreCase) };
                a.Icon = IconImages.ForApp(path, wins.Count > 0 ? wins[0] : IntPtr.Zero, (int)Math.Round(IconSize * 1.5f * Scale));
                // закреплённые — в начало, новые открытые — в конец
                if (a.Pinned) apps.Insert(apps.Count(x => x.Pinned), a); else apps.Add(a);
                changed = true;
            }
            a.Wins = wins;
            string title = wins.Count > 0 ? Native.TitleOf(wins[0]) : System.IO.Path.GetFileNameWithoutExtension(path ?? "");
            if (title != a.Title) { a.Title = title; changed = true; }
        }
        if (changed) dirty = true;
    }

    // ===================== Размытие под панелью (тема «Жидкое стекло») =====================

    GlassBlur.Backing backing;
    string backingKey;

    void UpdateBacking(Tokens t, SKPath path, SKRect dock)
    {
        if (t.Glass && Store.S.GlassBlur && enabled && !sleeping)
        {
            backing ??= new GlassBlur.Backing();
            string key = $"{dock.Left:0.0}|{dock.Top:0.0}|{dock.Right:0.0}|{dock.Bottom:0.0}|{Scale}|{X}|{Y}";
            if (key != backingKey)
            {
                backingKey = key;
                backing.Show(Hwnd, X + (int)Math.Round(dock.Left * Scale), Y + (int)Math.Round(dock.Top * Scale),
                    (int)Math.Round(dock.Width * Scale), (int)Math.Round(dock.Height * Scale), 20 * Scale);
            }
        }
        else if (backing != null) { backing.Hide(); backingKey = null; }
    }

    // ===================== Значки трея других программ =====================

    bool trayOpen;
    long trayLeaveSince, lastTrayClick;
    string lastTrayKey;
    SKRect trayCardRect = new SKRect(), trayChevRect = new SKRect();

    void OnTrayChanged() { dirty = true; Frames.Kick(); }

    // прямоугольник «панели задач» для окна-перехватчика: внизу выбранного монитора
    RECT TrayRect()
    {
        var m = Monitors.Pick(Store.S.Monitor == -2 ? -1 : Store.S.Monitor);
        float sc = Monitors.DpiOf(m.Handle) / 96f * SizeK;
        int h = (int)Math.Ceiling((DockH + Gap + 4) * sc);
        return new RECT { Left = m.Bounds.Left, Right = m.Bounds.Right, Bottom = m.Bounds.Bottom, Top = m.Bounds.Bottom - h };
    }

    (List<TrayIcon> inline, List<TrayIcon> overflow) TrayLists()
    {
        var inl = new List<TrayIcon>(); var ov = new List<TrayIcon>();
        if (!Store.S.DockTray || !Store.S.DockTrayIcons || !TrayService.Running) return (inl, ov);
        foreach (var ic in TrayService.Icons)
        {
            if (ic.Hidden || ic.Icon == null) continue;
            // системные значки Windows (громкость, сеть, «микрофон используется») уже нарисованы самой панелью — без дублей
            if (ic.ExePath != null && ic.ExePath.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase)) continue;
            // прямо на панели — закреплённые в Windows, но не больше заданного числа; остальные — под «^»
            if (TrayService.IsPromoted(ic) && inl.Count < Store.S.DockTrayInline) inl.Add(ic); else ov.Add(ic);
        }
        return (inl, ov);
    }

    void TrayClick(TrayIcon ic, SKRect r, bool right)
    {
        int sx = X + (int)(r.MidX * Scale), sy = Y + (int)(r.MidY * Scale);
        long now = Now;
        if (!right && lastTrayKey == ic.Key && now - lastTrayClick < 450)
        {
            TrayService.DoubleClick(ic, sx, sy);
            lastTrayClick = 0;
        }
        else
        {
            TrayService.Click(ic, right, sx, sy);
            lastTrayKey = ic.Key; lastTrayClick = now;
        }
        trayOpen = false;
        dirty = true;
    }

    void DrawTrayIcon(SKCanvas c, Tokens t, TrayIcon ic, SKRect r, string prefix)
    {
        string id = prefix + ic.Key;
        float hv = ui.Hov(id);
        if (hv > 0.01f) Gfx.Fill(c, r, 8, t.Text.WithAlpha((byte)(30 * hv)));
        var ir = new SKRect(r.MidX - 8, r.MidY - 8, r.MidX + 8, r.MidY + 8);
        float pr = ui.Prs(id);
        if (pr > 0.01f) ir.Inflate(-1.5f * pr, -1.5f * pr);
        Gfx.ImageFit(c, ic.Icon, ir);
        var icon = ic; var rr = r;
        ui.Add(r, id, () => TrayClick(icon, rr, false), () => TrayClick(icon, rr, true));
    }

    // ===================== Действия =====================

    void Launch(string path)
    {
        if (path == null) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { Log.Write(ex); }
    }

    void ClickApp(App a)
    {
        ClosePreview();
        if (a.Wins.Count == 0) { Launch(a.Path); return; }
        // Shift+щелчок — новое окно, как в Windows
        if ((W32.GetAsyncKeyState(0x10) & 0x8000) != 0) { Launch(a.Path); return; }
        IntPtr f = Native.GetForegroundWindow();
        int idx = a.Wins.IndexOf(f);
        if (idx >= 0 && a.Wins.Count == 1)
        {
            if (Native.IsIconic(f)) Native.ActivateWindow(f); else Native.ShowWindow(f, 6);
        }
        else if (idx >= 0) Native.ActivateWindow(a.Wins[(idx + 1) % a.Wins.Count]);
        else Native.ActivateWindow(a.Wins[0]);
        foreach (var h in a.Wins) flashing.Remove(h);
        dirty = true;
    }

    int PopupMenu(List<(int id, string text)> items)
    {
        IntPtr menu = Native.CreatePopupMenu();
        foreach (var (id, text) in items)
            if (id == 0) Native.AppendMenu(menu, 0x800, UIntPtr.Zero, null); // разделитель
            else Native.AppendMenu(menu, 0, (UIntPtr)id, L.T(text));
        Native.GetCursorPos(out POINT p);
        Native.SetForegroundWindow(Hwnd);
        int cmd = Native.TrackPopupMenuEx(menu, 0x0100 | 0x0002 | 0x0020 /*снизу вверх*/, p.X, p.Y, Hwnd, IntPtr.Zero);
        Native.PostMessage(Hwnd, Native.WM_NULL, IntPtr.Zero, IntPtr.Zero);
        Native.DestroyMenu(menu);
        return cmd;
    }

    void Menu(App a)
    {
        ClosePreview();
        var items = new List<(int, string)>();
        if (a.Path != null && File.Exists(a.Path)) items.Add((2, a.Wins.Count > 0 ? "Открыть ещё одно окно" : "Открыть"));
        if (a.Path != null) items.Add((1, a.Pinned ? "Открепить от панели" : "Закрепить на панели"));
        if (a.Path != null) items.Add((4, "Расположение файла"));
        if (a.Wins.Count > 0)
        {
            items.Add((0, null));
            if (a.Wins.Count == 1) items.Add((5, Native.IsIconic(a.Wins[0]) ? "Развернуть" : "Свернуть"));
            items.Add((3, a.Wins.Count > 1 ? string.Format(L.T("Закрыть все окна ({0})"), a.Wins.Count) : "Закрыть окно"));
        }
        switch (PopupMenu(items))
        {
            case 1:
                if (a.Pinned) Store.S.DockPinned.RemoveAll(x => string.Equals(x, a.Path, StringComparison.OrdinalIgnoreCase));
                else Store.S.DockPinned.Add(a.Path);
                a.Pinned = !a.Pinned;
                Store.SaveSoon();
                Enumerate();
                break;
            case 2: Launch(a.Path); break;
            case 3: foreach (var h in a.Wins.ToList()) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); break;
            case 4: try { Process.Start("explorer.exe", "/select,\"" + a.Path + "\""); } catch { } break;
            case 5: if (Native.IsIconic(a.Wins[0])) Native.ActivateWindow(a.Wins[0]); else Native.ShowWindow(a.Wins[0], 6); break;
        }
        dirty = true;
    }

    void StartMenu()
    {
        // правый щелчок по «Пуску» — меню Win+X, как в Windows
        Native.Press(0x5B, 0x58);
    }

    void DockMenu()
    {
        ClosePreview();
        var items = new List<(int, string)>
        {
            (1, "Диспетчер задач"),
            (2, "Показать рабочий стол"),
            (0, null),
            (3, "Параметры панели Floe"),
        };
        switch (PopupMenu(items))
        {
            case 1: try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch { } break;
            case 2: Native.Press(0x5B, 0x44); break;
            case 3: AppHost.OpenSettings(); break;
        }
    }

    static void Key(params byte[] k) => Native.Press(k);
    void ClockClick() { if (win11) Key(0x5B, 0x4E); else Key(0x5B, 0x41); }          // центр уведомлений / календарь
    void TrayClick() => Key(0x5B, 0x41);                                                 // быстрые настройки (Wi-Fi, звук, яркость)
    void LangClick() => Key(0x5B, 0x20);                                                 // смена раскладки (Win+Пробел)

    // ===================== Уступать место развёрнутым окнам =====================
    long lastMaxCheck;
    bool fgMaximized;

    bool fgOverlaps;

    /// <summary>Активное окно заходит на место панели (например, поле ввода Telegram внизу) — панель уступает.</summary>
    bool ForegroundOverlaps()
    {
        IntPtr f = Native.GetForegroundWindow();
        if (f == IntPtr.Zero || f == Hwnd || Native.IsIconic(f) || !Native.GetWindowRect(f, out RECT r)) return false;
        if (Native.MonitorFromWindow(f, 2) != Native.MonitorFromWindow(Hwnd, 2)) return false;
        float ww = W / Scale, dw = width.X, dl = DockLeft(ww, dw);
        // место панели на экране, в пикселях
        int top = Y + (int)((WinH - Gap - DockH) * Scale), left = X + (int)(dl * Scale), right = X + (int)((dl + dw) * Scale);
        return r.Bottom > top + 2 && r.Left < right && r.Right > left;
    }

    bool ForegroundMaximized()
    {
        IntPtr f = Native.GetForegroundWindow();
        if (f == IntPtr.Zero || f == Hwnd || !Native.IsZoomed(f)) return false;
        return Native.MonitorFromWindow(f, 2) == Native.MonitorFromWindow(Hwnd, 2);
    }

    // ===================== Мигание окон (требуют внимания) =====================

    readonly uint shellMsg;
    readonly HashSet<IntPtr> flashing = new();

    bool OnShellHook(uint m, IntPtr w, IntPtr l)
    {
        if (m != shellMsg || shellMsg == 0) return false;
        int code = w.ToInt32();
        if (code == 0x8006) flashing.Add(l);                       // HSHELL_FLASH
        else if (code == 4 || code == 0x8004) flashing.Remove(l);   // окно активировано
        else if (code == 1 || code == 2) enumSoonAt = Now + 150;    // окно создано / закрыто
        dirty = true;
        Frames.Kick();
        return true;
    }

    // средняя кнопка мыши по программе — новое окно
    bool OnMiddleClick(uint m, IntPtr w, IntPtr l)
    {
        if (m != 0x0208) return false; // WM_MBUTTONUP
        float x = W32.LoWord(l) / Scale, y = W32.HiWord(l) / Scale;
        var z = ui.Hit(x, y);
        if (z != null && z.Id.StartsWith("app"))
        {
            var a = apps.FirstOrDefault(q => "app" + q.Key == z.Id);
            if (a != null) Launch(a.Path);
        }
        return true;
    }

    // ===================== Мышь =====================

    protected override void OnMouseMove(float x, float y)
    {
        mouseX = x; mouseY = y; ui.UpdateHover(x, y);
        var z = ui.Hit(x, y);
        CursorKind = z != null && z.Id != "bg" && z.Id != "pvcard" ? 1 : 0;
        dirty = true; Frames.Kick();
    }
    protected override void OnMouseLeave() { mouseX = mouseY = -1; ui.HoverId = null; dirty = true; Frames.Kick(); }
    protected override void OnMouseDown(float x, float y) { ui.PressId = ui.Hit(x, y)?.Id; dirty = true; Frames.Kick(); }
    protected override void OnMouseUp(float x, float y)
    {
        var z = ui.Hit(x, y);
        string p = ui.PressId; ui.PressId = null;
        if (z != null && z.Id == p) z.Click?.Invoke();
        dirty = true; Frames.Kick();
    }
    protected override void OnRightClick(float x, float y)
    {
        var z = ui.Hit(x, y);
        if (z?.Right != null) z.Right();
        else if (z == null || z.Id == "bg") DockMenu();
    }

    // колёсико над значком звука — громкость
    protected override void OnWheel(int delta)
    {
        if (ui.HoverId != "tray") return;
        var a = AppHost.Audio;
        if (a == null) return;
        a.Refresh(false);
        a.Volume = a.Volume + (delta > 0 ? 0.02f : -0.02f);
        AppHost.VolumeTouchedByUs = Environment.TickCount64;
        volTipUntil = Now + 1200;
        dirty = true; Frames.Kick();
    }

    // ===================== Сеть, язык, батарея =====================

    int netKind;           // 0 нет сети, 1 Wi-Fi, 2 кабель
    string lang = "";
    long lastNet, lastLang, volTipUntil;
    bool netBusy;

    void UpdateNet()
    {
        if (netBusy) return;
        netBusy = true;
        System.Threading.Tasks.Task.Run(() =>
        {
            int kind = 0;
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    string d = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    if (d.Contains("virtual") || d.Contains("vmware") || d.Contains("hyper-v") || d.Contains("vethernet") || d.Contains("loopback") || d.Contains("bluetooth") || d.Contains("tap-") || d.Contains("wintun")) continue;
                    if (ni.GetIPProperties().GatewayAddresses.Count == 0) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211) { kind = 1; break; }
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet) kind = 2;
                }
            }
            catch { }
            AppHost.Dq?.TryEnqueue(() => { if (kind != netKind) { netKind = kind; dirty = true; Frames.Kick(); } netBusy = false; });
        });
    }

    void UpdateLang()
    {
        IntPtr fg = Native.GetForegroundWindow();
        uint tid = fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(fg, out _);
        int langId = (int)(DockNative.GetKeyboardLayout(tid).ToInt64() & 0xFFFF);
        string name;
        try
        {
            var ci = System.Globalization.CultureInfo.GetCultureInfo(langId);
            name = ci.TwoLetterISOLanguageName switch
            {
                "ru" => "РУС", "en" => "ENG", "uz" => "UZB", "kk" => "ҚАЗ", "uk" => "УКР", "de" => "DEU", "fr" => "FRA", "tr" => "TUR",
                _ => ci.ThreeLetterWindowsLanguageName.ToUpperInvariant()
            };
        }
        catch { name = ""; }
        if (name != lang) { lang = name; dirty = true; }
    }

    static string VolumeGlyph(float v, bool muted) =>
        muted || v <= 0.001f ? "" : v < 0.34f ? "" : v < 0.67f ? "" : "";

    static string BatteryGlyph(int p, bool charging)
    {
        if (charging) return "";
        int i = Math.Clamp((int)Math.Round(p / 10f), 0, 10);
        return i == 10 ? "" : ((char)(0xE850 + i)).ToString();
    }

    // ===================== Живые превью окон =====================

    string previewKey;              // для какой программы открыто превью
    string pendingKey;
    long pendingSince, previewLeaveSince;
    SKRect cardRect = new SKRect(), bridgeRect = new SKRect();
    readonly List<(IntPtr win, SKRect thumb, bool live)> tiles = new();
    readonly List<ThumbHost> hosts = new();
    float previewA;

    void ClosePreview() { previewKey = null; pendingKey = null; dirty = true; }

    void HidePreviewHosts() { foreach (var h in hosts) h.Hide(); }

    void UpdatePreviewState(long now, bool haveCursor, float cx, float cy)
    {
        if (!Store.S.DockPreviews) { if (previewKey != null) ClosePreview(); return; }
        string hovered = ui.HoverId != null && ui.HoverId.StartsWith("app") ? ui.HoverId[3..] : null;
        var ha = hovered == null ? null : apps.FirstOrDefault(a => a.Key == hovered);
        if (ha != null && ha.Wins.Count == 0) hovered = null;

        if (hovered != null && hovered != previewKey)
        {
            if (previewKey != null) { previewKey = hovered; dirty = true; }        // уже открыто — переключаем сразу
            else if (pendingKey != hovered) { pendingKey = hovered; pendingSince = now; }
            else if (now - pendingSince >= 380) { previewKey = hovered; pendingKey = null; dirty = true; }
        }
        if (hovered == null) pendingKey = null;

        if (previewKey != null)
        {
            var keep = cardRect; keep.Inflate(8, 8);
            bool inside = haveCursor && (keep.Contains(cx, cy) || bridgeRect.Contains(cx, cy)) || hovered == previewKey;
            if (inside) previewLeaveSince = 0;
            else
            {
                if (previewLeaveSince == 0) previewLeaveSince = now;
                if (now - previewLeaveSince > 280) ClosePreview();
            }
            var pa = apps.FirstOrDefault(a => a.Key == previewKey);
            if (pa == null || pa.Wins.Count == 0) ClosePreview();
        }
    }

    void PlaceHosts()
    {
        byte alpha = (byte)Math.Clamp((int)(Math.Pow(Ease.Clamp01((previewA - 0.35f) / 0.65f), 1.5) * 255), 0, 255);
        int n = 0;
        if (alpha > 8 && previewKey != null && !sleeping && enabled)
        {
            foreach (var (win, r, live) in tiles)
            {
                if (!live) continue;
                while (hosts.Count <= n) hosts.Add(new ThumbHost(Hwnd));
                hosts[n].Show(win, X + (int)Math.Round(r.Left * Scale), Y + (int)Math.Round(r.Top * Scale),
                    (int)Math.Round(r.Width * Scale), (int)Math.Round(r.Height * Scale), alpha);
                n++;
            }
        }
        for (int i = n; i < hosts.Count; i++) hosts[i].Hide();
    }

    // ===================== Кадр =====================

    public int Frame(float dt)
    {
        if (!enabled || sleeping) return 0;
        long now = Now;
        if ((enumSoonAt > 0 && now >= enumSoonAt) || now - lastEnum > 1500) { enumSoonAt = 0; Enumerate(); }
        if (now - lastTop > 3000) { lastTop = now; Topmost(); Taskbar.HideWindows(); if (backing != null) { backingKey = null; dirty = true; } }
        if (now - lastNet > 4000) { lastNet = now; UpdateNet(); }
        if (now - lastLang > 400) { lastLang = now; UpdateLang(); }
        string clk = DateTime.Now.ToString(Store.S.DockClockSeconds ? "HH:mm:ss" : "HH:mm");
        if (clk != lastClock) { lastClock = clk; dirty = true; }

        // активное окно перестало мигать
        if (flashing.Count > 0)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (flashing.Remove(fg)) dirty = true;
            flashing.RemoveWhere(h => !Native.IsWindow(h));
        }

        bool haveCursor = Native.GetCursorPos(out POINT cp);
        float cy = haveCursor ? (cp.Y - Y) / Scale : -999, cx = haveCursor ? (cp.X - X) / Scale : -999;
        UpdatePreviewState(now, haveCursor, cx, cy);
        TrayService.Tick();
        if (trayOpen)
        {
            var keep = trayCardRect; keep.Inflate(10, 10);
            var keep2 = trayChevRect; keep2.Inflate(4, 4);
            bool inside = haveCursor && (keep.Contains(cx, cy) || keep2.Contains(cx, cy) || (cx > trayCardRect.Left - 10 && cx < trayCardRect.Right + 10 && cy > trayCardRect.Bottom && cy < keep2.Bottom));
            if (inside) trayLeaveSince = 0;
            else { if (trayLeaveSince == 0) trayLeaveSince = now; if (now - trayLeaveSince > 600) { trayOpen = false; dirty = true; } }
        }

        // автоскрытие: панель уезжает вниз и выезжает, когда курсор у нижнего края
        if ((Store.S.DockHideMaximized || Store.S.DockSmartHide) && now - lastMaxCheck > 300)
        {
            lastMaxCheck = now;
            fgMaximized = Store.S.DockHideMaximized && ForegroundMaximized();
            fgOverlaps = Store.S.DockSmartHide && ForegroundOverlaps();
        }
        if (Store.S.DockAutoHide || (Store.S.DockHideMaximized && fgMaximized) || (Store.S.DockSmartHide && fgOverlaps))
        {
            bool atEdge = haveCursor && cy > WinH - 6 && cx >= 0 && cx <= W / Scale;
            float dl = DockLeft(W / Scale, width.X);
            bool overDock = haveCursor && cy > WinH - DockH - Gap - 10 && cx > dl - 20 && cx < dl + width.X + 20;
            slide.Target = atEdge || overDock || ui.HoverId != null || previewKey != null || trayOpen ? 0 : DockH + Gap + 6;
        }
        else slide.Target = 0;

        float sp = Ease.Speed;
        float mag = 0;
        foreach (var a in apps) mag += (a.Mag - 1) * Cell;
        width.Target = ContentWidth() + mag;
        bool moving = width.Step(dt, sp) | slide.Step(dt, sp);
        bool flash = flashing.Count > 0;
        bool tip = now < volTipUntil + 300;
        bool need = dirty || moving || ui.Busy || flash || tip;
        if (need) { dirty = false; Render(dt); PlaceHosts(); }
        if (moving || ui.Busy) return 2;
        if (flash || tip || previewKey != null || pendingKey != null || trayOpen) return 1;
        if ((Store.S.DockAutoHide || Store.S.DockHideMaximized || Store.S.DockSmartHide) && haveCursor && cy > WinH - 40) return 1;
        return 0;
    }

    // ===================== Разметка =====================

    float LeftWidth() => 10 + (Store.S.DockStart ? Cell : 0) + (Store.S.DockSearch ? Cell : 0) + (Store.S.DockTaskView ? Cell : 0) + 6 + 7;
    float AppsWidth() => apps.Count * Cell + (apps.Count > 0 ? 6 + 7 : 0);
    float TrayWidth()
    {
        float w = 0;
        if (Store.S.DockTray)
        {
            var (inl, ov) = TrayLists();
            w += inl.Count * 28 + (ov.Count > 0 ? 28 : 0);
            if (Store.S.DockLang && lang.Length > 0) w += 46;
            w += 12 + 26 + 26 + (QuickSettings.Battery().present ? 52 : 0) + 4;
        }
        return w + 84 + 4 + 12 + 6;
    }
    float ContentWidth() => LeftWidth() + AppsWidth() + TrayWidth();

    // ===================== Рисование =====================

    void Render(float dt)
    {
        var t = Themes.Current;
        var c = BeginDraw();
        ui.BeginFrame(dt);
        float ww = W / Scale;
        float dw = width.X;
        float dl0 = DockLeft(ww, dw);
        var dock = new SKRect(dl0, WinH - Gap - DockH + slide.X, dl0 + dw, WinH - Gap + slide.X);
        float rad = Store.S.DockShape switch { 1 => DockH / 2, 2 => 8, _ => 18 };
        using (var path = new SKPath())
        {
            path.AddRoundRect(new SKRoundRect(dock, rad, rad));
            UpdateBacking(t, path, dock);
            if (t.Glass) { c.Save(); c.ClipPath(path, SKClipOperation.Difference, true); }
            Gfx.Shadow(c, path, t.Shadow, 12, 4);
            if (t.Glass) c.Restore();
            var bg = t.Glass ? t.Bg : t.Bg.WithAlpha((byte)Math.Max(235, (int)t.Bg.Alpha));
            Gfx.Path(c, path, bg.WithAlpha((byte)(bg.Alpha * Store.S.DockOpacity / 100)));
            if (t.Glass) GlassBlur.DrawLiquid(c, path, dock, 1);
            else
            {
                if (t.Highlight) Gfx.Gradient(c, path, dock, new SKColor(255, 255, 255, 50), 0.5f);
                using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = t.Border.WithAlpha((byte)(t.Border.Alpha * 0.55f)) };
                c.DrawPath(path, sp);
            }
        }
        ui.Add(dock, "bg", null, DockMenu);   // пустое место панели — своё меню

        float x = dock.Left + 10, cy = dock.MidY;
        var hoverBg = t.Text.WithAlpha(22);

        // --- Пуск, поиск, представление задач ---
        var sr = new SKRect(x, cy - Cell / 2 + 2, x + Cell, cy + Cell / 2 - 2);
        if (Store.S.DockStart)
        {
            ui.Button(c, "start", sr, 12, SKColors.Transparent, hoverBg, r =>
            {
                float q = 8, g = 2, gx = r.MidX - q - g / 2, gy = r.MidY - q - g / 2;
                var col = new SKColor(96, 205, 255);
                for (int i = 0; i < 4; i++) Gfx.Fill(c, new SKRect(gx + (i % 2) * (q + g), gy + (i / 2) * (q + g), gx + (i % 2) * (q + g) + q, gy + (i / 2) * (q + g) + q), 2, col);
            }, () => Key(0x5B), StartMenu);
            x += Cell;
        }
        if (Store.S.DockSearch)
        {
            ui.Button(c, "search", new SKRect(x, sr.Top, x + Cell, sr.Bottom), 12, SKColors.Transparent, hoverBg,
                r => Gfx.Icon(c, "", r, 17, t.Text), () => Key(0x5B, 0x53));
            x += Cell;
        }
        if (Store.S.DockTaskView)
        {
            ui.Button(c, "tasks", new SKRect(x, sr.Top, x + Cell, sr.Bottom), 12, SKColors.Transparent, hoverBg,
                r => Gfx.Icon(c, "", r, 17, t.Text), () => Key(0x5B, 0x09));
            x += Cell;
        }
        x += 6;
        Gfx.Line(c, x, cy - 10, x, cy + 10, t.Text.WithAlpha(34));
        x += 7;

        // --- программы с увеличением при наведении ---
        IntPtr fg = Native.GetForegroundWindow();
        bool fgMin = Native.IsIconic(fg);
        bool hoverDock = mouseY > dock.Top - 30 && mouseY >= 0 && previewKey == null;
        string hoveredTitle = null; float hoveredX = 0;
        SKRect previewCell = new SKRect(); App previewApp = null;
        float pulse = (float)(0.5 + 0.5 * Math.Sin(Now / 260.0));
        foreach (var a in apps)
        {
            float center = x + Cell * a.Mag / 2;
            float target = 1;
            if (Store.S.DockMagnify && hoverDock)
            {
                float dist = Math.Abs(mouseX - center);
                float k = Math.Max(0, 1 - dist / 130f);
                target = 1 + 0.28f * k * k * (3 - 2 * k);          // мягкая кривая без «ступеньки» у соседей
            }
            a.Mag = ui.Anim("mag" + a.Key, target, 12f);
            a.Appear = ui.Anim("ap" + a.Key, 1, 10f);
            float cw = Cell * a.Mag;
            var cell = new SKRect(x, cy - Cell / 2, x + cw, cy + Cell / 2);
            bool flash = a.Wins.Any(flashing.Contains);
            bool active = a.Wins.Contains(fg) && !fgMin;
            float act = ui.Anim("act" + a.Key, active ? 1 : 0, 14f);
            string id = "app" + a.Key;

            // подложка: активная программа и наведение, как в Windows 11
            float hv = ui.Hov(id);
            var bgR = new SKRect(cell.MidX - 19, cell.Top + 3, cell.MidX + 19, cell.Bottom - 3);
            if (flash) Gfx.Fill(c, bgR, 10, new SKColor(255, 140, 0, (byte)(60 + 70 * pulse)));
            else if (act > 0.01f || hv > 0.01f) Gfx.Fill(c, bgR, 9, t.Text.WithAlpha((byte)(Math.Max(act * 14, hv * 20))));

            float isz = IconSize * a.Mag * (0.6f + 0.4f * a.Appear);
            float lift = (a.Mag - 1) * 12;
            var ir = new SKRect(cell.MidX - isz / 2, cy - isz / 2 - lift - 2, cell.MidX + isz / 2, cy + isz / 2 - lift - 2);
            float pr = ui.Prs(id);
            if (pr > 0.01f) ir.Inflate(-isz * 0.06f * pr, -isz * 0.06f * pr);
            float ba = Gfx.Alpha; Gfx.Alpha = a.Appear;
            if (a.Icon != null) Gfx.ImageFit(c, a.Icon, ir);
            else { Gfx.Fill(c, ir, 8, Themes.Accent); Gfx.Text(c, a.Title.Length > 0 ? a.Title[..1].ToUpperInvariant() : "?", ir, isz * 0.5f, Themes.AccentText, true, Align.Center); }
            Gfx.Alpha = ba;

            // индикатор открытых окон: полоска (активное шире), вторая точка — если окон несколько
            if (a.Wins.Count > 0)
            {
                var col = flash ? new SKColor(255, 140, 0) : Gfx.Mix(t.Dim, Themes.Accent, act);
                float iw = 5 + 11 * act;
                float off = a.Wins.Count > 1 ? 4 : 0;
                Gfx.Fill(c, new SKRect(cell.MidX - iw / 2 - off, dock.Bottom - 6, cell.MidX + iw / 2 - off, dock.Bottom - 3.5f), 1.25f, col);
                if (a.Wins.Count > 1) Gfx.Fill(c, new SKRect(cell.MidX + iw / 2 - off + 3, dock.Bottom - 6, cell.MidX + iw / 2 - off + 5.5f, dock.Bottom - 3.5f), 1.25f, col.WithAlpha(150));
            }
            var app = a;
            ui.Add(new SKRect(cell.Left, dock.Top - lift, cell.Right, dock.Bottom), id, () => ClickApp(app), () => Menu(app));
            if (ui.HoverId == id) { hoveredTitle = a.Title; hoveredX = cell.MidX; }
            if (a.Key == previewKey) { previewCell = cell; previewApp = a; }
            x += cw;
        }
        if (apps.Count > 0)
        {
            x += 6;
            Gfx.Line(c, x, cy - 10, x, cy + 10, t.Text.WithAlpha(34));
            x += 7;
        }

        // --- системная область: язык, сеть/звук/батарея ---
        List<TrayIcon> trayOverflow = null;
        if (Store.S.DockTray)
        {
            // значки программ, работающих в фоне: «^» — скрытые, рядом — закреплённые в Windows
            var (inl, ov) = TrayLists();
            trayOverflow = ov;
            if (ov.Count > 0)
            {
                var chev = new SKRect(x, sr.Top + 6, x + 26, sr.Bottom - 6);
                trayChevRect = chev;
                ui.Button(c, "tchev", chev, 8, trayOpen ? t.Text.WithAlpha(30) : SKColors.Transparent, hoverBg,
                    r => Gfx.Icon(c, trayOpen ? "\uE70D" : "\uE70E", r, 11, t.Text), () => { trayOpen = !trayOpen; trayLeaveSince = 0; dirty = true; });
                x += 28;
            }
            else trayOpen = false;
            foreach (var ic in inl)
            {
                var r = new SKRect(x, sr.Top + 6, x + 26, sr.Bottom - 6);
                DrawTrayIcon(c, t, ic, r, "ti");
                if (ui.HoverId == "ti" + ic.Key) { hoveredTitle = ic.Tip; hoveredX = r.MidX; }
                x += 28;
            }
            if (Store.S.DockLang && lang.Length > 0)
            {
                ui.Button(c, "lang", new SKRect(x, sr.Top + 4, x + 44, sr.Bottom - 4), 10, SKColors.Transparent, hoverBg,
                    r => Gfx.Text(c, lang, r, 11, t.Text, true, Align.Center), LangClick);
                x += 46;
            }
            var bat = QuickSettings.Battery();
            float gw = 12 + 26 + 26 + (bat.present ? 52 : 0) + 4;
            var audio = AppHost.Audio;
            float vol = audio?.Volume ?? 0; bool muted = audio?.Muted ?? false;
            ui.Button(c, "tray", new SKRect(x, sr.Top + 4, x + gw, sr.Bottom - 4), 10, SKColors.Transparent, hoverBg, r =>
            {
                float ix = r.Left + 8;
                string net = netKind == 1 ? "" : netKind == 2 ? "" : "";
                Gfx.Icon(c, net, new SKRect(ix, r.Top, ix + 24, r.Bottom), 14, netKind == 0 ? t.Dim.WithAlpha(110) : t.Text);
                if (netKind == 0) Gfx.Line(c, ix + 5, r.MidY + 6, ix + 19, r.MidY - 6, t.Dim);
                ix += 26;
                Gfx.Icon(c, VolumeGlyph(vol, muted), new SKRect(ix, r.Top, ix + 24, r.Bottom), 14, t.Text);
                ix += 26;
                if (bat.present)
                {
                    Gfx.Icon(c, BatteryGlyph(bat.percent, bat.charging), new SKRect(ix, r.Top, ix + 20, r.Bottom), 14, bat.percent <= 15 && !bat.charging ? new SKColor(255, 69, 58) : t.Text);
                    Gfx.Text(c, bat.percent + "%", new SKRect(ix + 20, r.Top, ix + 52, r.Bottom), 11, t.Text, false, Align.Left);
                }
            }, TrayClick);
            x += gw + 4;
        }

        // --- часы ---
        var clr = new SKRect(x, cy - Cell / 2 + 2, x + 84, cy + Cell / 2 - 2);
        var now = DateTime.Now;
        ui.Button(c, "clock", clr, 12, SKColors.Transparent, hoverBg, r =>
        {
            string tm = now.ToString(Store.S.DockClockSeconds ? "HH:mm:ss" : "HH:mm");
            if (Store.S.DockClockDate)
            {
                Gfx.Text(c, tm, new SKRect(r.Left, r.Top + 2, r.Right, r.MidY + 2), 13, t.Text, true, Align.Center);
                Gfx.Text(c, now.ToString("d", L.Culture), new SKRect(r.Left, r.MidY, r.Right, r.Bottom - 2), 11, t.Dim, false, Align.Center);
            }
            else Gfx.Text(c, tm, r, 15, t.Text, true, Align.Center);
        }, ClockClick);
        x += 84 + 4;

        // --- «показать рабочий стол»: узкая полоска у правого края, как в Windows ---
        var dr = new SKRect(x + 1, cy - 11, x + 3, cy + 11);
        float dh = ui.Hov("desk");
        if (dh > 0.01f) Gfx.Fill(c, dr, 1, t.Text.WithAlpha((byte)(70 * dh)));
        ui.Add(new SKRect(x - 3, dock.Top, dock.Right, dock.Bottom), "desk", () => Key(0x5B, 0x44));

        // --- подсказка громкости при прокрутке колёсика ---
        if (Now < volTipUntil && AppHost.Audio != null)
        {
            var z = ui.Zones.FirstOrDefault(q => q.Id == "tray");
            if (z != null)
            {
                float v = AppHost.Audio.Volume;
                var tr = new SKRect(z.R.MidX - 80, dock.Top - 44, z.R.MidX + 80, dock.Top - 12);
                Gfx.Fill(c, tr, 12, t.Light ? SKColors.White : new SKColor(30, 30, 34));
                Gfx.Icon(c, VolumeGlyph(v, AppHost.Audio.Muted), new SKRect(tr.Left + 8, tr.Top, tr.Left + 30, tr.Bottom), 13, t.Text);
                var bar = new SKRect(tr.Left + 34, tr.MidY - 2, tr.Right - 40, tr.MidY + 2);
                Gfx.Fill(c, bar, 2, t.Text.WithAlpha(40));
                Gfx.Fill(c, new SKRect(bar.Left, bar.Top, bar.Left + bar.Width * v, bar.Bottom), 2, Themes.Accent);
                Gfx.Text(c, ((int)Math.Round(v * 100)).ToString(), new SKRect(tr.Right - 36, tr.Top, tr.Right - 8, tr.Bottom), 11, t.Text, false, Align.Right);
            }
        }

        // --- скрытые значки трея: сетка над «^», как в Windows 11 ---
        float tca = ui.Anim("trayc", trayOpen ? 1 : 0, 16f);
        trayCardRect = new SKRect();
        if (trayOverflow != null && trayOverflow.Count > 0 && tca > 0.01f)
        {
            int cols = Math.Min(5, trayOverflow.Count), rows = (trayOverflow.Count + cols - 1) / cols;
            float cs = 38, pad = 8;
            float cw = cols * cs + pad * 2, ch = rows * cs + pad * 2;
            float left = Math.Clamp(trayChevRect.MidX - cw / 2, 6, ww - cw - 6);
            var card = new SKRect(left, dock.Top - 12 - ch + (1 - tca) * 8, left + cw, dock.Top - 12 + (1 - tca) * 8);
            trayCardRect = card;
            float ba2 = Gfx.Alpha; Gfx.Alpha = tca;
            using (var path = new SKPath())
            {
                path.AddRoundRect(new SKRoundRect(card, 14, 14));
                Gfx.Shadow(c, path, t.Shadow, 14, 6);
                Gfx.Path(c, path, t.Light ? new SKColor(250, 250, 252, 250) : new SKColor(28, 28, 32, 250));
                using var spp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = t.Border };
                c.DrawPath(path, spp);
            }
            Gfx.Fill(c, new SKRect(trayChevRect.Left, card.Bottom - 2, trayChevRect.Right, dock.Top + 4), 0, new SKColor(0, 0, 0, 2));
            ui.Add(card, "pvcard");
            for (int i = 0; i < trayOverflow.Count; i++)
            {
                var ic = trayOverflow[i];
                var r = new SKRect(card.Left + pad + (i % cols) * cs + 2, card.Top + pad + (i / cols) * cs + 2, card.Left + pad + (i % cols + 1) * cs - 2, card.Top + pad + (i / cols + 1) * cs - 2);
                DrawTrayIcon(c, t, ic, r, "to");
                if (ui.HoverId == "to" + ic.Key) { hoveredTitle = ic.Tip; hoveredX = r.MidX; }
            }
            Gfx.Alpha = ba2;
        }

        // --- превью окон над программой ---
        previewA = ui.Anim("pv", previewApp != null ? 1 : 0, 16f);
        tiles.Clear();
        cardRect = new SKRect(); bridgeRect = new SKRect();
        if (previewApp != null && previewA > 0.01f) DrawPreview(c, t, previewApp, previewCell, dock, ww);

        // --- подсказка над иконкой (когда превью не открыто) ---
        if (previewApp != null) hoveredTitle = null;
        float ta = ui.Anim("tip", hoveredTitle != null ? 1 : 0, 14f);
        if (ta > 0.01f && !string.IsNullOrEmpty(hoveredTitle))
        {
            float tw = Math.Min(Gfx.Measure(hoveredTitle, 12) + 24, 360);
            float tx = Math.Clamp(ui.Anim("tipx", hoveredX, 20f) - tw / 2, 4, ww - tw - 4);
            float tipBase = trayOpen && ui.HoverId != null && ui.HoverId.StartsWith("to") ? trayCardRect.Top - 8 : dock.Top - 40;
            var tr = new SKRect(tx, tipBase - 26 + (1 - ta) * 4, tx + tw, tipBase + (1 - ta) * 4);
            float ba = Gfx.Alpha; Gfx.Alpha = ta;
            Gfx.Fill(c, tr, 9, t.Light ? SKColors.White : new SKColor(30, 30, 34));
            Gfx.Text(c, hoveredTitle, new SKRect(tr.Left + 12, tr.Top, tr.Right - 12, tr.Bottom), 12, t.Text, false, Align.Center);
            Gfx.Alpha = ba;
        }
        EndDraw();
    }

    void DrawPreview(SKCanvas c, Tokens t, App a, SKRect cell, SKRect dock, float ww)
    {
        const float TileW = 208, ThumbMaxW = 192, ThumbMaxH = 112, TitleH = 26, Pad = 8;
        var wins = a.Wins.Take(6).ToList();
        float cardW = wins.Count * TileW + (wins.Count - 1) * 4 + Pad * 2;
        float cardH = Pad + TitleH + ThumbMaxH + Pad + 4;
        float left = Math.Clamp(cell.MidX - cardW / 2, 6, ww - cardW - 6);
        float rise = (1 - previewA) * 8;
        var card = new SKRect(left, dock.Top - 12 - cardH + rise, left + cardW, dock.Top - 12 + rise);
        cardRect = card;
        bridgeRect = new SKRect(cell.Left, card.Bottom - 2, cell.Right, dock.Top + 4);

        float ba = Gfx.Alpha; Gfx.Alpha = previewA;
        using (var path = new SKPath())
        {
            path.AddRoundRect(new SKRoundRect(card, 14, 14));
            Gfx.Shadow(c, path, t.Shadow, 14, 6);
            Gfx.Path(c, path, t.Light ? new SKColor(250, 250, 252, 250) : new SKColor(28, 28, 32, 250));
            using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = t.Border };
            c.DrawPath(path, sp);
        }
        // невидимый «мостик» между иконкой и карточкой, чтобы мышь не «проваливалась» сквозь панель
        Gfx.Fill(c, bridgeRect, 0, new SKColor(0, 0, 0, 2));
        ui.Add(card, "pvcard");

        IntPtr fg = Native.GetForegroundWindow();
        for (int i = 0; i < wins.Count; i++)
        {
            IntPtr h = wins[i];
            var tile = new SKRect(card.Left + Pad + i * (TileW + 4), card.Top + Pad - 2, card.Left + Pad + i * (TileW + 4) + TileW, card.Bottom - Pad + 2);
            string tid = "pv" + h.ToInt64();
            float hv = ui.Hov(tid);
            bool flash = flashing.Contains(h);
            if (hv > 0.01f || h == fg || flash)
                Gfx.Fill(c, tile, 10, flash ? new SKColor(255, 140, 0, 60) : t.Text.WithAlpha((byte)(Math.Max(h == fg ? 14 : 0, hv * 26))));
            ui.Add(tile, tid, () => { ClosePreview(); flashing.Remove(h); Native.ActivateWindow(h); });

            // заголовок: значок, название окна, крестик
            var titleR = new SKRect(tile.Left + 8, tile.Top + 2, tile.Right - 30, tile.Top + TitleH);
            if (a.Icon != null) Gfx.ImageFit(c, a.Icon, new SKRect(titleR.Left, titleR.MidY - 8, titleR.Left + 16, titleR.MidY + 8));
            Gfx.Text(c, Native.TitleOf(h), new SKRect(titleR.Left + 22, titleR.Top, titleR.Right, titleR.Bottom), 12, t.Text, false);
            var xr = new SKRect(tile.Right - 28, tile.Top + 3, tile.Right - 4, tile.Top + TitleH - 1);
            string cid = "pvx" + h.ToInt64();
            float xh = ui.Hov(cid);
            if (hv > 0.01f || xh > 0.01f)
            {
                if (xh > 0.01f) Gfx.Fill(c, xr, 6, new SKColor(232, 17, 35, (byte)(230 * xh)));
                Gfx.Icon(c, "", xr, 10, xh > 0.5f ? SKColors.White : t.Text.WithAlpha((byte)(255 * Math.Max(hv, xh))));
            }
            ui.Add(xr, cid, () => Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero));

            // область миниатюры: живое превью DWM (кроме свёрнутых окон — для них крупный значок)
            var area = new SKRect(tile.Left + (TileW - ThumbMaxW) / 2, tile.Top + TitleH + 2, tile.Left + (TileW + ThumbMaxW) / 2, tile.Top + TitleH + 2 + ThumbMaxH);
            bool minimized = Native.IsIconic(h);
            if (!minimized && Native.GetWindowRect(h, out RECT wr) && wr.Right - wr.Left > 0 && wr.Bottom - wr.Top > 0)
            {
                float aspect = (wr.Right - wr.Left) / (float)(wr.Bottom - wr.Top);
                float tw = ThumbMaxW, th = tw / aspect;
                if (th > ThumbMaxH) { th = ThumbMaxH; tw = th * aspect; }
                var tr = new SKRect(area.MidX - tw / 2, area.MidY - th / 2, area.MidX + tw / 2, area.MidY + th / 2);
                Gfx.Fill(c, tr, 6, new SKColor(0, 0, 0, 90));
                tiles.Add((h, tr, true));
            }
            else
            {
                Gfx.Fill(c, area, 8, t.Text.WithAlpha(12));
                if (a.Icon != null) Gfx.ImageFit(c, a.Icon, new SKRect(area.MidX - 22, area.MidY - 22, area.MidX + 22, area.MidY + 22));
                tiles.Add((h, area, false));
            }
        }
        if (a.Wins.Count > wins.Count)
            Gfx.Text(c, $"+{a.Wins.Count - wins.Count}", new SKRect(card.Right - 40, card.Bottom - 20, card.Right - 8, card.Bottom - 4), 11, t.Dim, false, Align.Right);
        Gfx.Alpha = ba;
    }

    public override void Destroy()
    {
        Disable();
        foreach (var h in hosts) h.Destroy();
        backing?.Destroy();
        hosts.Clear();
        base.Destroy();
    }
}
