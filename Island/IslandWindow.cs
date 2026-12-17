using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

public enum IState { Idle, Hover, Peek, Expanded }

public interface IModule
{
    string Id { get; }
    string Glyph { get; }
    string Name { get; }
    bool Animating { get; }          // модулю нужны плавные кадры
    bool Ticking { get; }            // модулю нужны редкие кадры (прогресс трека, часы)
    void Draw(SKCanvas c, UiState ui, SKRect area, float dt);
    void Shown();
    void Hidden();
    bool Key(int vk);
    void Char(char ch);
    bool Wheel(int delta);
    void Blur();                     // снять фокус с полей ввода
}

/// <summary>
/// Островок. Окно-слой постоянного размера; видна только фигура, всё остальное прозрачно и пропускает клики.
/// Форма, размер и скругления анимируются пружиной; содержимое появляется каскадом.
/// </summary>
public sealed class IslandWindow : LayeredWindow, IFrame
{
    public const float ExpW = 600, ExpH = 340, PeekW = 390, PeekH = 56, Margin = 30, MaxTop = 22;
    static float Wc => ExpW * 1.1f + 2 * Margin;
    static float EW => ExpW * Store.S.ExpandedWidthPct / 100f;   // ширина открытого островка
    static float Hc => 400 + MaxTop + Margin;
    static float EH => Store.S.ExpandedHeight;           // высота открытого островка (меняется только снизу)

    readonly Spring sw = new(190), sh = new(32), sr = new(16);
    float shapeT, shapeA = 1, contentA, peekA, collA = 1, tabA = 1, tabDir = 1, hoverA;
    public IState State { get; private set; } = IState.Idle;
    readonly UiState ui = new();
    readonly List<IModule> modules = new();
    IModule current;
    public Monitors.Info Monitor { get; private set; }

    long hoverSince, leaveSince, peekUntil, pinUntil, lastSlow, lastMonitorCheck, lastTop, lastGrab, shownAt;
    bool dirty = true, sleeping, hidden, dragging, pressDrag;
    string pressZone;
    float pressX, pressY;
    double t0;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

    // peek
    string peekGlyph = "", peekTitle = "", peekSub = "";
    SKColor peekColor = SKColors.White;
    float peekBar = -1;
    SKBitmap peekCover;

    // настоящее размытие
    SKBitmap blurred;
    bool captureExcluded;

    readonly DropTarget drop = new();

    public IslandWindow() : base("Floe Island")
    {
        drop.Hover = on =>
        {
            dragging = on;
            if (on && Store.S.DragOpens) { Expand(); Select("shelf"); }
            Shelf?.SetDragOver(on);
            Kick();
        };
        drop.Dropped = files =>
        {
            // открыт ИИ-чат — файлы идут в чат, иначе на полку
            if (State == IState.Expanded && current?.Id == "chat" && files.Any(AiChat.Supported)) (current as ChatModule)?.AddFiles(files);
            else Shelf?.Add(files);
            Kick();
        };
        W32.RegisterDragDrop(Hwnd, drop);
        Place();
        sw.Snap(TargetSize().w); sh.Snap(TargetSize().h); sr.Snap(Radius(sh.X));
        shapeT = Store.S.Pill ? 1 : 0;
        Frames.Add(this);
    }

    long Now => clock.ElapsedMilliseconds;
    public void Kick() { dirty = true; Frames.Kick(); }

    // ===================== Модули =====================

    public void SetModules(IEnumerable<IModule> list)
    {
        current?.Hidden();
        modules.Clear();
        modules.AddRange(list);
        current = null;
        var first = Store.S.TabOrder.FirstOrDefault(Enabled);
        if (first != null) Select(first);
    }

    public T Get<T>(string id) where T : class => modules.FirstOrDefault(m => m.Id == id) as T;
    public ShelfModule Shelf => Get<ShelfModule>("shelf");
    public WidgetsModule Widgets => Get<WidgetsModule>("widgets");
    public ClipboardModule Clip => Get<ClipboardModule>("clipboard");

    static bool Enabled(string id) => !Store.S.TabsOff.Contains(id);

    List<IModule> Tabs => Store.S.TabOrder.Where(Enabled).Select(id => modules.FirstOrDefault(m => m.Id == id)).Where(m => m != null).ToList();

    public void Select(string id)
    {
        var m = modules.FirstOrDefault(x => x.Id == id);
        if (m == null || !Enabled(id) || m == current) return;
        var tabs = Tabs;
        int oldI = current == null ? 0 : tabs.IndexOf(current), newI = tabs.IndexOf(m);
        tabDir = newI >= oldI ? 1 : -1;
        current?.Hidden();
        current = m;
        tabA = 0;
        if (State == IState.Expanded) m.Shown();
        Kick();
    }

    // ===================== Монитор и размеры =====================

    void Place()
    {
        Monitor = Monitors.Pick(Store.S.Monitor);
        Power.IslandMonitor = Monitor.Handle;
        Scale = Monitors.DpiOf(Monitor.Handle) / 96f * Store.S.IslandScalePct / 100f;   // общий размер островка из настроек
        int w = (int)Math.Ceiling(Wc * Scale), h = (int)Math.Ceiling(Hc * Scale);
        int mw = Monitor.Bounds.Right - Monitor.Bounds.Left;
        SetBounds(Monitor.Bounds.Left + (mw - w) / 2, Monitor.Bounds.Top, w, h);
        Kick();
    }

    protected override void OnDisplayChanged() => Place();

    float Top => (float)Store.S.TopOffset * shapeT + hideY;

    // ----- уезжание вверх -----
    float hideY;                 // 0 — на месте, отрицательное — уехал за край
    bool coveredTop, hideMode;
    long lastCover, edgeSince, revealUntil;

    static readonly HashSet<string> ShellClasses = new() { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "FloeLayer4" };

    // активное окно на нашем мониторе касается верхнего края под островком (развёрнутый Chrome и т.п.)
    readonly Dictionary<uint, string> procNames = new();

    bool TopCovered(bool chromeOnly)
    {
        IntPtr f = Native.GetForegroundWindow();
        if (f == IntPtr.Zero || f == Hwnd) return false;
        if (ShellClasses.Contains(Native.ClassOf(f))) return false;
        if (chromeOnly)
        {
            Native.GetWindowThreadProcessId(f, out uint pid);
            if (!procNames.TryGetValue(pid, out var name))
            {
                try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); name = p.ProcessName; } catch { name = ""; }
                if (procNames.Count > 200) procNames.Clear();
                procNames[pid] = name;
            }
            if (!string.Equals(name, "chrome", StringComparison.OrdinalIgnoreCase)) return false;
        }
        if (!Native.GetWindowRect(f, out RECT r)) return false;
        var b = Monitor.Bounds; int mid = X + W / 2;
        return r.Top <= b.Top + 10 && r.Left < mid && r.Right > mid && r.Bottom > b.Top + 120;
    }

    float ActivityExtra()
    {
        var a = Activity();
        float extra = a switch { "call" => 112, "timer" => 112, "jarvis" => 150, "agent" => 150, "music" => 96, "download" => 190, "dictation" => 170, _ => 0 };
        if (a == "music" && Store.S.CollapsedText > 0) extra += 180;
        if (a == "timer" && (Widgets?.TimerLabel ?? "").Length > 0) extra += 80;
        if (a == "none") extra = Store.S.IdleInfo switch { 2 => 70, 3 => 130, _ => 0 };
        if (AppHost.MicMuted) extra = extra == 0 ? 52 : extra + 22;
        int dots = PrivacyCount;
        if (dots > 0) extra += 10 + dots * 9;
        if (ShelfModule.Count > 0 && a is "none" or "music") extra += 34;
        return extra;
    }

    bool IdleVisible => Store.S.IdleWidthPercent > 0 || Activity() != "none" || AppHost.MicMuted || PrivacyCount > 0;
    static int PrivacyCount => Store.S.PrivacyDots ? (PrivacyDots.Cam ? 1 : 0) + (PrivacyDots.Mic ? 1 : 0) : 0;

    /// <summary>Гирлянда и снег: в праздники (1 дек — 15 янв), всегда или никогда.</summary>
    static bool HolidayOn
    {
        get
        {
            int m = Store.S.HolidayDecor;
            if (m == 1) return true;
            if (m == 2) return false;
            var d = DateTime.Now;
            return d.Month == 12 || (d.Month == 1 && d.Day <= 15);
        }
    }

    (float w, float h) TargetSize()
    {
        var s = Store.S;
        switch (State)
        {
            case IState.Expanded: return (EW, EH);
            case IState.Peek: return (PeekW, PeekH);
            default:
                float baseW = (float)s.RestW * Math.Max(s.IdleWidthPercent, 30) / 100f;
                if (s.IdleWidthPercent == 0 && Activity() == "none" && !AppHost.MicMuted) baseW = (float)s.RestW * 0.5f;
                float w = baseW + ActivityExtra(), h = (float)s.RestH;
                if (State == IState.Hover && s.HoverGrow) { w += 18; h += 4; }
                return (w, h);
        }
    }

    float Radius(float h) => Store.S.Pill
        ? (State == IState.Expanded ? 30 : Math.Min(h / 2, 30))
        : (State == IState.Expanded ? 26 : State == IState.Peek ? 22 : h * 0.42f);

    SKRect ShapeRect => new(Wc / 2 - sw.X / 2, Top, Wc / 2 + sw.X / 2, Top + sh.X);

    /// <summary>Фигура: вырез с «ушками» (как чёлка MacBook) или капсула; между ними — плавный морфинг.</summary>
    SKPath ShapePath()
    {
        float w = sw.X, h = sh.X, x = Wc / 2 - w / 2, y = Top;
        float fl = 8 * (1 - shapeT), br = sr.X, tr = br * shapeT;
        var p = new SKPath();
        if (fl >= tr && fl > 0.5f)
        {
            br = Math.Max(1, Math.Min(br, Math.Min(h - fl - 0.5f, w / 2)));
            p.MoveTo(x + w + fl, y);
            p.LineTo(x - fl, y);
            p.ArcTo(new SKRect(x - 2 * fl, y, x, y + 2 * fl), 270, 90, false);
            p.LineTo(x, y + h - br);
            p.ArcTo(new SKRect(x, y + h - 2 * br, x + 2 * br, y + h), 180, -90, false);
            p.LineTo(x + w - br, y + h);
            p.ArcTo(new SKRect(x + w - 2 * br, y + h - 2 * br, x + w, y + h), 90, -90, false);
            p.LineTo(x + w, y + fl);
            p.ArcTo(new SKRect(x + w, y, x + w + 2 * fl, y + 2 * fl), 180, 90, false);
            p.Close();
        }
        else
        {
            tr = Math.Max(0.5f, Math.Min(tr, Math.Min(h / 2, w / 2)));
            br = Math.Max(0.5f, Math.Min(br, Math.Min(h / 2, w / 2)));
            var rr = new SKRoundRect();
            rr.SetRectRadii(new SKRect(x, y, x + w, y + h), new[] { new SKPoint(tr, tr), new SKPoint(tr, tr), new SKPoint(br, br), new SKPoint(br, br) });
            p.AddRoundRect(rr);
        }
        return p;
    }

    // ===================== Состояния =====================

    public void Expand(bool pin = false)
    {
        if (sleeping || hidden) return;
        if (pin) pinUntil = Now + 2500;
        if (State == IState.Expanded) return;
        SetState(IState.Expanded);
    }

    public void Collapse()
    {
        if (State == IState.Expanded) { current?.Blur(); AllowKeyboard(false); current?.Hidden(); }
        SetState(MouseInside && Store.S.HoverGrow ? IState.Hover : IState.Idle);
    }

    /// <summary>Режим скриншота: островок остаётся открытым, пока режим не выключат той же клавишей.</summary>
    public bool Locked { get; private set; }
    public void ToggleLock()
    {
        Locked = !Locked;
        if (Locked) Expand(true);
        else Collapse();
        Kick();
    }

    public void Toggle()
    {
        Locked = false;
        if (State == IState.Expanded) { pinUntil = 0; SetState(IState.Idle); current?.Hidden(); AllowKeyboard(false); }
        else Expand(true);
    }

    void SetState(IState s)
    {
        if (s == State) return;
        var old = State;
        State = s;
        if (s == IState.Expanded)
        {
            shownAt = Now;
            current?.Shown();
            AppHost.Stats.Update();
            Power.SetIdle(false);
            lastGrab = 0;
        }
        if (old == IState.Expanded && s != IState.Expanded) { current?.Blur(); AllowKeyboard(false); current?.Hidden(); }
        if (s == IState.Idle) Power.SetIdle(true); else Power.SetIdle(false);
        Kick();
    }

    (string text, string glyph, Action act)[] peekActions;

    /// <summary>Карточка события с кнопками: «+10 мин», «Ещё раз», ✓. Пока курсор на ней — не раскрывается и не прячется.</summary>
    public void ShowCard(string glyph, string title, string sub, SKColor color, int ms, params (string text, string glyph, Action act)[] actions)
    {
        if (sleeping || hidden || State == IState.Expanded || Store.S.DoNotDisturb) return;
        ShowPeek(glyph, title, sub, color, -1, null, ms);
        if (State == IState.Peek) peekActions = actions;
    }

    int moodOverride; long moodUntil;
    /// <summary>Персонаж ненадолго меняет настроение: радуется лайку, ест файл и т. п.</summary>
    public void Mood(int mood, double seconds) { moodOverride = mood; moodUntil = Now + (long)(seconds * 1000); Kick(); }

    /// <summary>Курсор над пилюлей с кнопками — не раскрываем островок.</summary>
    bool HoldPill => (State == IState.Peek && peekActions != null) || Activity() == "dictation";

    public void ShowPeek(string glyph, string title, string sub, SKColor color, float bar = -1, SKBitmap cover = null, int ms = 2400)
    {
        if (sleeping || hidden || State == IState.Expanded) return;
        peekActions = null;
        peekGlyph = glyph; peekTitle = title ?? ""; peekSub = sub ?? ""; peekColor = color; peekBar = bar; peekCover = cover;
        peekUntil = Now + ms;
        SetState(IState.Peek);
        Kick();
    }

    public void SetSleeping(bool s)
    {
        sleeping = s;
        if (s)
        {
            if (State != IState.Idle) { current?.Hidden(); State = IState.Idle; }
            Hide();
            backing?.Hide(); rgnKey = null;
        }
        else if (!hidden) { Place(); Kick(); }
    }

    public void ToggleHidden()
    {
        hidden = !hidden;
        if (hidden) { if (State == IState.Expanded) Collapse(); Hide(); backing?.Hide(); rgnKey = null; }
        else if (!sleeping) Kick();
    }

    public bool IsHiddenByUser => hidden;

    // ===================== Мышь и клавиатура =====================


    protected override void OnMouseEnter() { leaveSince = 0; Kick(); }

    protected override void OnMouseMove(float x, float y)
    {
        leaveSince = 0;
        if ((State == IState.Idle || State == IState.Peek) && ShapeRect.Contains(x, y))
        {
            if (hoverSince == 0) hoverSince = Now;
            if (State == IState.Idle && Store.S.HoverGrow) SetState(IState.Hover);
        }
        if (pressDrag)
        {
            var z = ui.Zones.FirstOrDefault(q => q.Id == pressZone);
            z?.Drag?.Invoke(x, y);
            Kick();
            return;
        }
        if (pressZone != null && current is ShelfModule shelf && Math.Abs(x - pressX) + Math.Abs(y - pressY) > 8)
        {
            string id = pressZone; pressZone = null; ui.PressId = null;
            if (shelf.TryDragOut(id)) { Kick(); return; }
        }
        if (ui.UpdateHover(x, y)) Kick();
        var hz = ui.Hit(x, y);
        CursorKind = hz?.Cursor ?? 0;
    }

    protected override void OnMouseLeave()
    {
        if (leaveSince == 0) leaveSince = Now;
        ui.HoverId = null;
        Kick();
    }

    protected override void OnMouseDown(float x, float y)
    {
        if (State != IState.Expanded)
        {
            if (!ShapeRect.Contains(x, y)) return;
            if (AppHost.Jarvis?.State == JState.Speaking) { AppHost.Jarvis.StopSpeaking(); return; }   // щелчок — замолчать
            // кнопки на карточке события или на пилюле (диктовка)
            var pz = ui.Hit(x, y);
            if (pz != null && pz.Click != null && (pz.Id.StartsWith("pk:") || pz.Id.StartsWith("pill:")))
            {
                bool card = pz.Id.StartsWith("pk:");
                var click = pz.Click;
                if (card) { peekActions = null; peekUntil = 0; SetState(IState.Idle); }   // сначала закрыть — кнопка может показать следующую карточку
                try { click(); } catch (Exception ex) { Log.Write(ex); }
                Kick();
                return;
            }
            if (HoldPill && State != IState.Peek) return;
            if (State == IState.Peek || State == IState.Hover || State == IState.Idle) Expand();
            return;
        }
        var z = ui.Hit(x, y);
        if (z == null) return;
        pressZone = z.Id; pressX = x; pressY = y;
        ui.PressId = z.Id;
        if (z.Drag != null) { pressDrag = true; Capture(true); z.Drag(x, y); }
        Kick();
    }

    protected override void OnMouseUp(float x, float y)
    {
        if (pressDrag) { pressDrag = false; Capture(false); }
        var z = ui.Hit(x, y);
        string pz = pressZone;
        pressZone = null; ui.PressId = null;
        if (z != null && z.Id == pz && z.Click != null)
        {
            // клик мимо поля ввода снимает с него фокус
            if (z.Cursor != 2) current?.Blur();
            try { z.Click(); } catch (Exception ex) { Log.Write(ex); }
        }
        else if (z == null) current?.Blur();
        Kick();
    }

    protected override void OnCaptureLost() { pressDrag = false; }

    protected override void OnRightClick(float x, float y)
    {
        var z = ui.Hit(x, y);
        z?.Right?.Invoke();
        Kick();
    }

    protected override void OnWheel(int delta)
    {
        if (State == IState.Expanded)
        {
            if (!Native.GetCursorPos(out POINT p)) return;
            var z = ui.Hit((p.X - X) / Scale, (p.Y - Y) / Scale);
            if (z?.Wheel != null) z.Wheel(delta);
            else current?.Wheel(delta);
        }
        else
        {
            // колёсико над свёрнутым островком — громкость
            var a = AppHost.Audio;
            a.Refresh(false);
            a.Volume = a.Volume + (delta > 0 ? 0.02f : -0.02f);
            ShowPeek(a.Muted ? "" : "", "Громкость " + (int)Math.Round(a.Volume * 100) + "%", null, Themes.Current.Text, a.Volume);
        }
        Kick();
    }

    protected override bool OnKey(int vk)
    {
        if (State == IState.Expanded && current != null && current.Key(vk)) { Kick(); return true; }
        if (vk == 0x1B && State == IState.Expanded) { pinUntil = 0; Collapse(); return true; }
        return false;
    }

    protected override void OnChar(char ch)
    {
        if (State == IState.Expanded) { current?.Char(ch); Kick(); }
    }

    protected override void OnFocusLost()
    {
        current?.Blur();
        AllowKeyboard(false);
        Kick();
    }

    /// <summary>Поле ввода получило фокус: окну нужна клавиатура.</summary>
    public void RequestKeyboard() => AllowKeyboard(true);

    // ===================== Кадр =====================

    public int Frame(float dt)
    {
        long now = Now;
        if (sleeping || hidden) return 0;

        if (now - lastSlow > 1000)
        {
            lastSlow = now;
            if (State == IState.Expanded) { AppHost.Stats.Update(); dirty = true; }
            if (Store.S.Monitor == -2 && State == IState.Idle && now - lastMonitorCheck > 1500)
            {
                lastMonitorCheck = now;
                var m = Monitors.Pick(-2);
                if (m.Handle != Monitor?.Handle) Place();
            }
        }
        if (now - lastTop > 5000) { lastTop = now; Topmost(); rgnKey = null; dirty = true; }

        // --- курсор ---
        bool haveCursor = Native.GetCursorPos(out POINT cp);
        float cx = haveCursor ? (cp.X - X) / Scale : -1, cy = haveCursor ? (cp.Y - Y) / Scale : -1;
        var shape = ShapeRect;
        bool overShape = haveCursor && shape.Contains(cx, cy);

        // скрытый в покое островок: показываемся, когда курсор у центра верхнего края
        bool hot = false;
        if (Store.S.IdleWidthPercent == 0 && haveCursor && (State == IState.Idle || State == IState.Hover))
        {
            hot = cy >= -2 && cy < Top + Store.S.RestH + 6 && Math.Abs(cx - Wc / 2) < Store.S.RestW / 2 + 30;
            if (hot && State == IState.Idle) { if (hoverSince == 0) hoverSince = now; SetState(IState.Hover); }
        }

        // уезжание вверх: прячемся, пока активное окно у верхнего края; выезжаем, если упереть курсор в край
        int mode = Store.S.AutoHideUp;
        if ((mode == 1 || mode == 2) && now - lastCover > 250) { lastCover = now; coveredTop = TopCovered(mode == 1); }
        hideMode = mode == 3 || ((mode == 1 || mode == 2) && coveredTop);
        bool wantHide = false;
        if (hideMode && (State == IState.Idle || State == IState.Hover) && !dragging)
        {
            bool edge = haveCursor && cp.Y <= Monitor.Bounds.Top + 1 && Math.Abs(cx - Wc / 2) < Store.S.RestW / 2 + 40;
            if (edge) { if (edgeSince == 0) edgeSince = now; if (now - edgeSince >= Store.S.RevealDelay) revealUntil = now + 700; }
            else edgeSince = 0;
            // пока курсор рядом с выехавшим островком — не прячемся
            bool nearShown = haveCursor && hideY > -4 && cy < (float)Store.S.TopOffset * shapeT + sh.X + 24 && Math.Abs(cx - Wc / 2) < sw.X / 2 + 30;
            if (nearShown && now < revealUntil + 50) revealUntil = now + 700;
            wantHide = now >= revealUntil;
            if (wantHide) { hot = false; if (State == IState.Hover && !overShape) { hoverSince = 0; SetState(IState.Idle); } }
        }
        else edgeSince = 0;
        float hideTarget = wantHide ? -((float)Store.S.TopOffset * shapeT + sh.X + 16) : 0;
        float oldHide = hideY;
        hideY = Ease.To(hideY, hideTarget, 16f / Ease.Speed, dt);
        if (Math.Abs(hideY - hideTarget) < 0.3f) hideY = hideTarget;
        bool sliding = oldHide != hideY;
        if (wantHide) overShape = false;

        // сквозь всё, что вне видимой формы (тень, свечение, пустые края окна), мышь и перетаскивание проходят
        // в окна под островком — иначе он раскрывается, когда курсор просто рядом
        var hitR = shape; hitR.Inflate(State == IState.Expanded ? 8 : 2, State == IState.Expanded ? 8 : 2);
        bool overHit = haveCursor && !wantHide && hitR.Contains(cx, cy);
        SetClickThrough(!overHit && !pressDrag && !dragging);

        // наведение → раскрытие после задержки
        bool still = overShape || hot;
        if (overShape && hoverSince == 0 && State == IState.Idle && !dragging)
        {
            hoverSince = now;
            if (State == IState.Idle && Store.S.HoverGrow) SetState(IState.Hover);
        }
        if (State == IState.Hover && !still) { hoverSince = 0; SetState(IState.Idle); }
        if ((State == IState.Idle || State == IState.Hover || State == IState.Peek) && hoverSince > 0)
        {
            if (!still) hoverSince = 0;
            else if (now - hoverSince >= Store.S.HoverDelay && !HoldPill) { hoverSince = 0; Expand(); }
        }

        // уход курсора → сворачивание (с допуском по краям)
        if (State == IState.Expanded)
        {
            var exp = new SKRect(Wc / 2 - EW / 2 - 16, -4, Wc / 2 + EW / 2 + 16, Top + EH + 18);
            bool near = haveCursor && exp.Contains(cx, cy);
            bool hold = Locked || dragging || pressDrag || now < pinUntil || (KeyboardActive && near);
            if (near || hold) leaveSince = 0;
            else
            {
                if (leaveSince == 0) leaveSince = now;
                if (now - leaveSince > (KeyboardActive ? 1200 : 320)) { leaveSince = 0; Collapse(); }
            }
        }
        if (State == IState.Peek && now > peekUntil && !overShape) SetState(IState.Idle);

        // --- анимации ---
        var (tw, th) = TargetSize();
        sw.Target = tw; sh.Target = th; sr.Target = Radius(th);
        float sp = Ease.Speed;
        bool moving = sw.Step(dt, sp) | sh.Step(dt, sp) | sr.Step(dt, sp);
        float prog = Ease.Clamp01((sh.X - (float)Store.S.RestH) / (EH - (float)Store.S.RestH));

        float o1 = contentA, o2 = peekA, o3 = collA, o4 = shapeT, o5 = tabA, o6 = shapeA;
        bool expanded = State == IState.Expanded;
        contentA = Ease.To(contentA, expanded && prog > 0.45f ? 1 : 0, expanded ? 12f / sp : 30f, dt);
        peekA = Ease.To(peekA, State == IState.Peek && sw.X > PeekW * 0.72f ? 1 : 0, State == IState.Peek ? 14f / sp : 30f, dt);
        collA = Ease.To(collA, (State == IState.Idle || State == IState.Hover) && prog < 0.2f && sh.X < Store.S.RestH + 14 ? 1 : 0, 12f / sp, dt);
        shapeT = Ease.To(shapeT, Store.S.Pill ? 1 : 0, 9f / sp, dt);
        tabA = Ease.To(tabA, 1, 12f / sp, dt);
        shapeA = Ease.To(shapeA, State != IState.Idle || IdleVisible ? 1 : 0, 10f, dt);
        bool fading = sliding || o1 != contentA || o2 != peekA || o3 != collA || o4 != shapeT || o5 != tabA || o6 != shapeA;

        if (Store.S.CollapsedText > 0 && collA > 0.01f && Activity() == "music")
        {
            var m = AppHost.Media;
            if (Store.S.CollapsedText == 2 && Store.S.Lyrics && m.Title.Length > 0 && lastLyricsSong != m.Artist + "|" + m.Title)
            {
                lastLyricsSong = m.Artist + "|" + m.Title;
                _ = AppHost.Lyrics.LoadAsync(m.Artist, m.Title, m.Duration);
            }
            string ct = CollapsedMusicText();
            if (ct != lastCText) { lastCText = ct; ui.SetAnim("ctext", 0); dirty = true; }
        }
        bool eq = AppHost.Media.Playing && Store.S.EqAnimation && collA > 0.01f && Activity() == "music";
        bool charAnim = collA > 0.01f && CharVisible(Activity()) != null;
        eq |= charAnim;   // персонаж двигается — перерисовываем свёрнутый островок, как эквалайзер
        eq |= collA > 0.01f && !Power.Sleeping && (HolidayOn || (Store.S.WaveEdge && AppHost.Media.Playing && Activity() == "music"));
        eq |= peekA > 0.01f && peekActions != null;
        if (Store.S.IdleInfo > 0 && collA > 0.01f && Activity() == "none")
        {
            string clk = DateTime.Now.ToString("HH:mm");
            if (clk != lastClock) { lastClock = clk; dirty = true; }
        }
        bool liveText = collA > 0.01f && (Activity() is "call" or "timer" or "agent" or "jarvis" or "dictation" or "download");
        bool moduleAnim = expanded && contentA > 0 && current != null && (current.Animating || now - shownAt < 700);
        bool moduleTick = expanded && current != null && current.Ticking;

        // настоящее размытие: обновляем снимок фона
        if (captureExcluded) { ExcludeFromCapture(false); captureExcluded = false; blurred?.Dispose(); blurred = null; }
        bool wantBlur = Themes.Current.Glass && Store.S.GlassBlur;
        if (wantBlur != blurOn)
        {
            blurOn = wantBlur;
            GlassBlur.SetAccent(Hwnd, false);              // на самом островке размытия быть не должно
            Native.SetWindowRgn(Hwnd, IntPtr.Zero, true);
            rgnKey = null;
            if (wantBlur) backing ??= new GlassBlur.Backing();
            else backing?.Hide();
            dirty = true;
        }

        bool need = dirty || moving || fading || ui.Busy || moduleAnim || eq || ui.Blink || liveText || moduleTick;
        if (need)
        {
            dirty = false;
            bool partial = !moving && !fading && !ui.Busy && !moduleAnim && State != IState.Expanded && (eq || liveText);
            Render(dt, partial);
        }

        if (moving || fading || ui.Busy || moduleAnim) return 2;
        if (eq || ui.Blink || liveText || moduleTick || expanded || State == IState.Hover || State == IState.Peek) return 1;
        if (Store.S.IdleWidthPercent == 0 && haveCursor && cy < 80 && cy > -40) return 1;
        // курсор неподалёку — проверяем чаще, чтобы островок откликался сразу, когда на него наведут
        if (haveCursor && cy < shape.Bottom + 120 && cy > -40 && Math.Abs(cx - shape.MidX) < shape.Width / 2 + 120) return 1;
        if (hideMode && haveCursor && cy < 40 && cy > -40) return 1;
        if (Store.S.CollapsedText == 2 && Activity() == "music" && collA > 0.01f) return 1;   // строки песни сменяются вовремя
        if (ui.Anim("ctext", 1, 8f) < 0.999f) return 2;   // чаще проверяем курсор у края
        return 0;
    }

    void Grab()
    {
        var old = blurred;
        try
        {
            using var shot = ScreenGrab.Grab(X, Y, W, H);
            if (shot == null) return;
            // размываем в четверть размера — быстро и очень мягко
            int qw = Math.Max(1, W / 4), qh = Math.Max(1, H / 4);
            var small = new SKBitmap(new SKImageInfo(qw, qh, SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var cv = new SKCanvas(small))
            using (var p = new SKPaint { FilterQuality = SKFilterQuality.Medium, ImageFilter = SKImageFilter.CreateBlur(Store.S.BlurStrength / 4f, Store.S.BlurStrength / 4f) })
            {
                cv.Clear(SKColors.Black);
                cv.DrawBitmap(shot, new SKRect(0, 0, qw, qh), p);
            }
            blurred = small;
            old?.Dispose();
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    // ===================== Активности в свёрнутом виде =====================

    public string Activity()
    {
        if (AppHost.Calls.Active) return "call";
        var w = Widgets;
        var jv = AppHost.Jarvis;
        if (jv != null && jv.State is JState.Listening or JState.Thinking or JState.Speaking) return "jarvis";
        if (jv != null && (jv.Dictating || jv.DictBusy)) return "dictation";
        if (w != null && w.TimerRunning) return "timer";
        if (Store.S.AgentInIsland && AppHost.Agents != null && AppHost.Agents.AnyWorking) return "agent";
        if (Store.S.DownloadsPill && DownloadWatch.Active) return "download";
        if (AppHost.Media.Playing) return "music";
        return "none";
    }

    // ===================== Рисование =====================

    void Render(float dt, bool partial)
    {
        var tok = Themes.Current;
        var shape = ShapeRect;
        SKRect? clip = partial ? new SKRect(shape.Left - 24, 0, shape.Right + 24, shape.Bottom + 34) : null;
        var c = BeginDraw(clip);
        ui.BeginFrame(dt);
        Gfx.Alpha = shapeA;
        if (shapeA > 0.003f && sw.X > 2 && sh.X > 2)
        {
            using var path = ShapePath();
            if (blurOn) UpdateRegion(path);
            // у стекла тень и свечение только снаружи — иначе они просвечивают сквозь него и «пачкают»
            if (tok.Glass) { c.Save(); c.ClipPath(path, SKClipOperation.Difference, true); }
            if (shapeT > 0.02f) { Gfx.Alpha = shapeA * shapeT; Gfx.Shadow(c, path, tok.Shadow, tok.ShadowSigma, 4); Gfx.Alpha = shapeA; }
            if (tok.GlowSigma > 0 && State != IState.Idle) Gfx.Shadow(c, path, tok.Glow, tok.GlowSigma, 0);
            if (tok.Glass) c.Restore();

            if (tok.Glass && blurred != null)
            {
                c.Save();
                c.ClipPath(path, SKClipOperation.Intersect, true);
                using var p = new SKPaint { FilterQuality = SKFilterQuality.Medium, Color = SKColors.White.WithAlpha((byte)(255 * shapeA)) };
                c.DrawBitmap(blurred, new SKRect(0, 0, W / Scale, H / Scale), p);
                c.Restore();
            }
            Gfx.Path(c, path, tok.Bg);
            if (tok.Glass) GlassBlur.DrawLiquid(c, path, shape, shapeA * Math.Max(shapeT, 0.6f));
            else if (tok.Highlight && shapeT > 0.5f)
            {
                var hi = tok.AlbumGlow ? Themes.Album.WithAlpha(70) : new SKColor(255, 255, 255, 60);
                Gfx.Gradient(c, path, shape, hi, 0.5f);
            }
            if (shapeT > 0.02f && tok.Border.Alpha > 0 && !tok.Glass)
            {
                using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = Gfx.A(tok.Border, shapeT) };
                c.DrawPath(path, sp);
            }

            c.Save();
            c.ClipPath(path, SKClipOperation.Intersect, true);
            float baseA = shapeA;
            if (collA > 0.01f) { Gfx.Alpha = baseA * collA; DrawCollapsed(c, shape); }
            if (peekA > 0.01f) { Gfx.Alpha = baseA * peekA; DrawPeek(c, shape); }
            if (contentA > 0.01f) { Gfx.Alpha = baseA * contentA; DrawExpanded(c, dt); }
            c.Restore();
            // снаружи пилюли: жидкая волна под музыку, гирлянда и снег
            float outA = Math.Max(collA, peekA);
            if (outA > 0.01f) { Gfx.Alpha = baseA * outA; DrawOutside(c, shape); }
        }
        else if (blurOn) UpdateRegion(null);
        Gfx.Alpha = 1;
        EndDraw();
    }

    // ----- размытие стекла: Windows размывает фон под окном, а форма окна ограничивает его островком -----
    bool blurOn;
    string rgnKey;
    GlassBlur.Backing backing;

    void UpdateRegion(SKPath path)
    {
        if (backing == null) return;
        if (path == null || sleeping || hidden) { backing.Hide(); rgnKey = null; return; }
        var r = ShapeRect;
        float sc = Scale;
        bool notch = !Store.S.Pill && Top < 1;
        float rad = Math.Min(sr.X, Math.Min(r.Width, r.Height) / 2);
        string key = $"{r.Left:0.0}|{r.Top:0.0}|{r.Width:0.0}|{r.Height:0.0}|{rad:0.0}|{sc}|{X}|{Y}|{notch}";
        if (key == rgnKey) return;
        rgnKey = key;
        backing.Show(Hwnd, X + (int)Math.Round(r.Left * sc), Y + (int)Math.Round(r.Top * sc),
            (int)Math.Round(r.Width * sc), (int)Math.Round(r.Height * sc), rad * sc, notch ? rad * sc : 0);
    }

    /// <summary>Какой персонаж виден в свёрнутом островке (или null).</summary>
    Characters.Info CharVisible(string act)
    {
        if (string.IsNullOrEmpty(Store.S.Character) || Power.Sleeping) return null;
        if (act == "none" || (act == "music" && Store.S.CharacterMusic))
            return Characters.Today(Store.S.Character, Store.S.CharacterHolidays, Store.S.Birthday);
        return null;
    }

    void DrawCharacter(SKCanvas c, Characters.Info ch, SKRect box, double sec)
    {
        int mood = CurrentMood();
        bool flip = false;
        if (Native.GetCursorPos(out POINT cp)) flip = (cp.X - X) / Scale < box.MidX - 6;    // смотрит в сторону курсора
        Characters.Draw(c, ch, box, sec, mood, flip, ProgressBar.Live ? ProgressBar.Kick : 0, Gfx.Alpha);
    }

    int CurrentMood()
    {
        if (Now < moodUntil) return moodOverride;
        if (State == IState.Hover) return Characters.Hover;
        var jv = AppHost.Jarvis;
        if (AiChat.Busy || jv?.State == JState.Thinking) return Characters.Thinking;
        if (jv?.State == JState.Listening || jv?.Dictating == true) return Characters.Waiting;
        if (AppHost.Media.Playing && Activity() == "music") return Characters.Music;
        if (IdleTime.Seconds > 600 || DateTime.Now.Hour < 6) return Characters.Sleeping;
        return Characters.Idle;
    }

    // ----- снаружи пилюли -----
    float waveLv;

    void DrawOutside(SKCanvas c, SKRect s)
    {
        double sec = clock.Elapsed.TotalSeconds;
        float r = Math.Min(s.Height / 2, 14);
        // жидкий край: волна под пилюлей качается под музыку
        if (Store.S.WaveEdge && collA > 0.01f && Activity() == "music" && AppHost.Media.Playing)
        {
            float lv = ProgressBar.Live ? Math.Clamp(ProgressBar.Level * 1.4f + ProgressBar.Kick * 0.6f, 0, 1) : 0.35f + 0.15f * (float)Math.Sin(sec * 2.2);
            waveLv = Ease.To(waveLv, lv, 14f, 0.016f);
            float x0 = s.Left + r, x1 = s.Right - r, y = s.Bottom - 1;
            using var wp = new SKPath();
            wp.MoveTo(x0, y);
            for (float x = x0; x <= x1; x += 2)
            {
                float u = (x - x0) / (x1 - x0);
                float env = (float)Math.Sin(u * Math.PI);
                float wv = (float)(Math.Sin(u * 9 + sec * 4.2) * 0.6 + Math.Sin(u * 17 - sec * 6.1) * 0.4);
                wp.LineTo(x, y + env * (2 + waveLv * 7) * (0.65f + 0.35f * wv));
            }
            wp.LineTo(x1, y); wp.Close();
            var col = Themes.Album;
            using var fp = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(0, y), new SKPoint(0, y + 10), new[] { Gfx.A(col.WithAlpha(200)), Gfx.A(col.WithAlpha(40)) }, null, SKShaderTileMode.Clamp) };
            c.DrawPath(wp, fp);
        }
        if (!HolidayOn || Power.Sleeping) return;
        // гирлянда: провод провисает дугами вдоль нижнего края, лампочки мерцают
        {
            float x0 = s.Left + r * 0.7f, x1 = s.Right - r * 0.7f, y = s.Bottom + 1;
            int swags = Math.Max(2, (int)((x1 - x0) / 70));
            float seg = (x1 - x0) / swags;
            using var wire = new SKPath();
            wire.MoveTo(x0, y);
            for (int i = 0; i < swags; i++) wire.QuadTo(x0 + seg * (i + 0.5f), y + 9, x0 + seg * (i + 1), y);
            using (var wpn = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.1f, Color = Gfx.A(new SKColor(60, 90, 60, 220)) })
                c.DrawPath(wire, wpn);
            SKColor[] cols = { new(255, 69, 58), new(255, 214, 10), new(48, 209, 88), new(10, 132, 255), new(191, 90, 242) };
            int n = swags * 4;
            using var bp = new SKPaint { IsAntialias = true };
            using var gp = new SKPaint { IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3) };
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                int sw = Math.Min(swags - 1, (int)(t * swags));
                float u = t * swags - sw;
                float bx = x0 + seg * (sw + u);
                float by = y + 9 * 2 * u * (1 - u) + 2.6f;      // на дуге провода
                var col = cols[i % cols.Length];
                float tw = 0.45f + 0.55f * (float)Math.Max(0, Math.Sin(sec * 2.4 + i * 1.9));
                gp.Color = Gfx.A(col.WithAlpha((byte)(150 * tw)));
                c.DrawCircle(bx, by + 1, 4.2f, gp);
                bp.Color = Gfx.A(Gfx.Mix(col, SKColors.White, 0.25f * tw));
                c.DrawOval(new SKRect(bx - 1.9f, by - 1.2f, bx + 1.9f, by + 3.4f), bp);
            }
        }
        // снежинки падают рядом с островком
        using (var sp = new SKPaint { IsAntialias = true })
        {
            for (int i = 0; i < 9; i++)
            {
                double ph = (sec * (0.18 + (i % 3) * 0.05) + i * 0.137) % 1;
                float fx = s.Left - 14 + (float)((i * 0.618034) % 1) * (s.Width + 28) + (float)Math.Sin(sec * 1.3 + i) * 5;
                float fy = s.Top + 4 + (float)ph * (s.Height + 26);
                if (fx > s.Left + 2 && fx < s.Right - 2 && fy < s.Bottom + 2) continue;   // не поверх самой пилюли
                float a = (float)Math.Sin(ph * Math.PI);
                sp.Color = Gfx.A(new SKColor(255, 255, 255, (byte)(200 * a)));
                c.DrawCircle(fx, fy, 1.2f + (i % 3) * 0.5f, sp);
            }
        }
    }

    /// <summary>Кольцо прогресса вокруг значка (таймер, загрузка). spin ≥ 0 — бегущая дуга.</summary>
    static void Ring(SKCanvas c, float cx, float cy, float rad, float v, SKColor col, double spin = -1)
    {
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.2f, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(col.WithAlpha(60)) };
        var rr = new SKRect(cx - rad, cy - rad, cx + rad, cy + rad);
        c.DrawCircle(cx, cy, rad, p);
        p.Color = Gfx.A(col);
        if (spin >= 0) c.DrawArc(rr, (float)(spin * 300 % 360), 90, false, p);
        else c.DrawArc(rr, -90, 360 * Math.Clamp(v, 0.001f, 1), false, p);
    }

    void DrawCollapsed(SKCanvas c, SKRect s)
    {
        var tok = Themes.Current;
        string act = Activity();
        float h = s.Height, pad = Math.Max(10, h * 0.32f);
        var left = new SKRect(s.Left + pad, s.Top, s.Left + pad + h * 0.7f, s.Bottom);
        float rightEdge = s.Right - pad;
        double sec = clock.Elapsed.TotalSeconds;

        if (AppHost.MicMuted)
        {
            Gfx.Icon(c, "", new SKRect(rightEdge - 18, s.Top, rightEdge, s.Bottom), 13, new SKColor(255, 69, 58));
            rightEdge -= 24;
        }
        // камера (зелёная) и микрофон (оранжевая) заняты другой программой
        if (Store.S.PrivacyDots && (PrivacyDots.Cam || PrivacyDots.Mic))
        {
            if (PrivacyDots.Cam) { Gfx.Circle(c, rightEdge - 3.5f, s.MidY, 3.5f, new SKColor(48, 209, 88)); rightEdge -= 9; }
            if (PrivacyDots.Mic) { Gfx.Circle(c, rightEdge - 3.5f, s.MidY, 3.5f, new SKColor(255, 159, 10)); rightEdge -= 9; }
            rightEdge -= 6;
        }
        // на полке лежат файлы — значок с числом
        if (ShelfModule.Count > 0 && act is "none" or "music")
        {
            var br = new SKRect(rightEdge - 30, s.MidY - 9, rightEdge, s.MidY + 9);
            Gfx.Fill(c, br, 9, Themes.Accent.WithAlpha(60));
            Gfx.Icon(c, "", new SKRect(br.Left + 3, br.Top, br.Left + 15, br.Bottom), 10, Themes.Accent);
            Gfx.Text(c, ShelfModule.Count.ToString(), new SKRect(br.Left + 15, br.Top, br.Right - 3, br.Bottom), 11, Themes.Accent, true, Align.Center);
            rightEdge -= 36;
        }

        // волна голоса сверху во время звонка
        if (act == "call" && Store.S.VoiceWave)
        {
            float lvl = Math.Clamp(AppHost.Audio.MicLevel() * 3.2f, 0, 1);
            voice = Ease.To(voice, AppHost.MicMuted ? 0 : lvl, 14f, 0.04f);
            using var wv = new SKPath();
            float wy = s.Top + 3, x0w = s.Left + h * 0.6f, x1w = s.Right - h * 0.6f;
            wv.MoveTo(x0w, wy);
            for (float xx = x0w; xx <= x1w; xx += 3)
            {
                float u = (xx - x0w) / (x1w - x0w);
                float env = (float)Math.Sin(u * Math.PI);
                wv.LineTo(xx, wy + env * voice * 3.5f * (float)Math.Sin(u * 22 - sec * 9));
            }
            using var wp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(new SKColor(48, 209, 88, 210)) };
            c.DrawPath(wv, wp);
        }
        switch (act)
        {
            case "none":
                if (CharVisible(act) is { } chIdle)
                {
                    float cs0 = h - 5;
                    DrawCharacter(c, chIdle, new SKRect(s.Left + pad * 0.6f, s.MidY - cs0 / 2, s.Left + pad * 0.6f + cs0, s.MidY + cs0 / 2), sec);
                }
                {
                    int info = Store.S.IdleInfo;
                    string now = DateTime.Now.ToString("HH:mm");
                    bool chr = CharVisible(act) != null;
                    if (info == 1 && s.Width > 60)
                        Gfx.Text(c, now, s, 12.5f, tok.Text, true, Align.Center);
                    else if (info == 2 && s.Width > 90)
                    {
                        var W = AppHost.Weather;
                        Gfx.Text(c, now, new SKRect(s.Left + (chr ? h + 4 : pad), s.Top, s.MidX + 10, s.Bottom), 12.5f, tok.Text, true);
                        if (W != null && W.Ok)
                        {
                            var wr = new SKRect(rightEdge - 34, s.Top, rightEdge, s.Bottom);
                            Gfx.Text(c, $"{Math.Round(W.Temp):0}°", wr, 12.5f, tok.Text, true, Align.Right);
                            Gfx.Emoji(c, W.Emoji, new SKRect(wr.Left - 14, s.Top, wr.Left + 4, s.Bottom), 12);
                        }
                    }
                    else if (info == 3 && s.Width > 120)
                    {
                        var st = AppHost.Stats;
                        float bps = WidgetsModule.DownBps;
                        string net = bps >= 1 << 20 ? $"{bps / (1 << 20):0.0} МБ/с" : $"{bps / 1024:0} КБ/с";
                        var tr = new SKRect(s.Left + (chr ? h + 2 : pad), s.Top, rightEdge, s.Bottom);
                        Gfx.Text(c, $"CPU {st.Cpu}%  ·  {st.RamUsedGb:0.0} ГБ  ·  ↓{net}", tr, 11.5f, tok.Text, true, chr ? Align.Right : Align.Center);
                    }
                }
                break;
            case "dictation":
            {
                var jv = AppHost.Jarvis;
                var red = new SKColor(255, 69, 58);
                if (jv.DictBusy)
                {
                    Ring(c, left.Left + 8, s.MidY, 6.5f, 0, Jarvis.Cyan, sec);
                    Gfx.Text(c, L.T("Распознаю…"), new SKRect(left.Left + 22, s.Top, rightEdge, s.Bottom), 12.5f, Jarvis.Cyan, true, Align.Right);
                    break;
                }
                float pulse = 0.6f + 0.4f * (float)Math.Sin(sec * 5);
                Gfx.Circle(c, left.Left + 4, s.MidY, 3.5f, red.WithAlpha((byte)(255 * pulse)));
                Gfx.Icon(c, "", new SKRect(left.Left + 10, s.Top, left.Left + 26, s.Bottom), 13, tok.Text);
                // полоски громкости
                float lv = Math.Min(1, jv.Level * 14);
                float bx0 = left.Left + 34;
                for (int i = 0; i < 9; i++)
                {
                    float k = 0.25f + 0.75f * lv * (float)(0.55 + 0.45 * Math.Sin(sec * 11 + i * 1.3));
                    float bh = 3 + 13 * k;
                    Gfx.Fill(c, new SKRect(bx0 + i * 5, s.MidY - bh / 2, bx0 + i * 5 + 2.6f, s.MidY + bh / 2), 1.3f, tok.Text.WithAlpha(220));
                }
                Gfx.Text(c, Fmt(DateTime.Now - jv.DictStart), new SKRect(bx0 + 50, s.Top, rightEdge - 50, s.Bottom), 12.5f, tok.Dim, true);
                // × — отмена, ✓ — вставить текст
                var xr = new SKRect(rightEdge - 46, s.MidY - 10, rightEdge - 26, s.MidY + 10);
                var okr = new SKRect(rightEdge - 20, s.MidY - 10, rightEdge, s.MidY + 10);
                Gfx.Fill(c, xr, 10, tok.CardHover);
                Gfx.Icon(c, "", xr, 9, tok.Text);
                Gfx.Fill(c, okr, 10, red);
                Gfx.Icon(c, "", okr, 9, SKColors.White);
                ui.Add(xr, "pill:dcancel", () => jv.StopDictation(false));
                ui.Add(okr, "pill:dstop", () => jv.StopDictation(true));
                break;
            }
            case "download":
            {
                var d = DownloadWatch.Current;
                var blue = new SKColor(10, 132, 255);
                Ring(c, left.Left + 8, s.MidY, 6.5f, 0, blue, sec);
                Gfx.Icon(c, "", new SKRect(left.Left + 2, s.Top, left.Left + 14, s.Bottom), 8, blue);
                if (d != null)
                {
                    string info = DownloadWatch.Size(d.Size) + (d.Speed > 0 ? " · " + DownloadWatch.Size(d.Speed) + L.T("/с") : "");
                    var ir = new SKRect(rightEdge - 100, s.Top, rightEdge, s.Bottom);
                    Gfx.Text(c, info, ir, 11.5f, blue, true, Align.Right);
                    Gfx.Text(c, d.Name, new SKRect(left.Left + 22, s.Top, ir.Left - 6, s.Bottom), 12, tok.Text);
                }
                break;
            }

            case "call":
                Gfx.Circle(c, left.Left + 4, s.MidY, 4, new SKColor(48, 209, 88));
                Gfx.Icon(c, "", new SKRect(left.Left + 10, s.Top, left.Left + 28, s.Bottom), 13, new SKColor(48, 209, 88));
                Gfx.Text(c, Fmt(DateTime.Now - AppHost.Calls.Since), new SKRect(rightEdge - 70, s.Top, rightEdge, s.Bottom), 13, new SKColor(48, 209, 88), true, Align.Right);
                break;
            case "jarvis":
            {
                var jv = AppHost.Jarvis;
                var cyan = Jarvis.Cyan;
                float cxs = left.Left + 9, cys = s.MidY;
                // «реактор»: кольцо дышит от голоса, когда слушает; крутится, когда думает
                float lv = Math.Min(1, jv.Level * 14);
                float pulse = jv.State == JState.Listening ? 0.55f + lv * 0.9f : 0.7f + 0.15f * (float)Math.Sin(sec * 6);
                using (var glow = new SKPaint { IsAntialias = true, Color = Gfx.A(cyan.WithAlpha((byte)(70 * pulse))), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4) })
                    c.DrawCircle(cxs, cys, 7 + 3 * pulse, glow);
                using (var ring = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = Gfx.A(cyan) })
                {
                    if (jv.State == JState.Thinking) { ring.StrokeCap = SKStrokeCap.Round; c.DrawArc(new SKRect(cxs - 6.5f, cys - 6.5f, cxs + 6.5f, cys + 6.5f), (float)(sec * 420 % 360), 260, false, ring); }
                    else c.DrawCircle(cxs, cys, 5.5f + lv * 1.5f, ring);
                }
                using (var core = new SKPaint { IsAntialias = true, Color = Gfx.A(SKColors.White.WithAlpha(230)) })
                    c.DrawCircle(cxs, cys, 2.2f, core);
                string st = jv.State switch { JState.Listening => "Слушаю…", JState.Thinking => "Думаю…", _ => "Джарвис" };
                Gfx.Text(c, st, new SKRect(rightEdge - 120, s.Top, rightEdge, s.Bottom), 12.5f, cyan, true, Align.Right);
                break;
            }
            case "agent":
            {
                var ag = AppHost.Agents.Busy;
                var acol = new SKColor(217, 119, 87);
                float r0 = 6.5f, cxs = left.Left + 8, cys = s.MidY;
                using (var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.2f, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(acol) })
                    c.DrawArc(new SKRect(cxs - r0, cys - r0, cxs + r0, cys + r0), (float)(sec * 360 % 360), 250, false, sp);
                if (ag != null)
                {
                    string nm = ag.Name.Replace(" Code", "").Replace(" CLI", "");
                    Gfx.Text(c, nm + "  " + Fmt(DateTime.Now - ag.WorkStart), new SKRect(rightEdge - 120, s.Top, rightEdge, s.Bottom), 12.5f, acol, true, Align.Right);
                }
                break;
            }
            case "timer":
            {
                var orange = new SKColor(255, 159, 10);
                Ring(c, left.Left + 8, s.MidY, 6.5f, Widgets?.TimerProgress ?? 0, orange);
                string lbl = Widgets?.TimerLabel ?? "";
                var tr = new SKRect(rightEdge - 70, s.Top, rightEdge, s.Bottom);
                Gfx.Text(c, Widgets?.TimerText ?? "", tr, 13, orange, true, Align.Right);
                if (lbl.Length > 0) Gfx.Text(c, lbl, new SKRect(left.Left + 22, s.Top, tr.Left - 4, s.Bottom), 12.5f, tok.Text, true);
                break;
            }
            case "music":
                float cs = Math.Min(22, h - 10);
                var cr = new SKRect(left.Left, s.MidY - cs / 2, left.Left + cs, s.MidY + cs / 2);
                if (AppHost.Media.Cover != null) Gfx.Image(c, AppHost.Media.Cover, cr, 7);
                else Gfx.Icon(c, "", cr, 13, Themes.Album);
                // название трека или текущая строка песни
                if (Store.S.CollapsedText > 0)
                {
                    string txt = CollapsedMusicText();
                    float ta = ui.Anim("ctext", 1, 8f);
                    var tr = new SKRect(cr.Right + 10, s.Top, rightEdge - 30, s.Bottom);
                    float ba = Gfx.Alpha; Gfx.Alpha = ba * ta;
                    var col = Store.S.CollapsedText == 2 && AppHost.Lyrics.Lines != null ? Gfx.Mix(tok.Text, Themes.Album, tok.Light ? 0.5f : 0.3f) : tok.Text;
                    tr.Offset(0, (1 - ta) * 4);
                    Gfx.Text(c, txt, tr, 12.5f, col, Store.S.CollapsedText == 2, Align.Center);
                    Gfx.Alpha = ba;
                }
                // персонаж танцует вместо эквалайзера
                if (CharVisible(act) is { } chMus)
                {
                    float cs1 = h - 5;
                    DrawCharacter(c, chMus, new SKRect(rightEdge - cs1 + 2, s.MidY - cs1 / 2, rightEdge + 2, s.MidY + cs1 / 2), sec);
                    break;
                }
                // эквалайзер из 4 полосок в цвет обложки
                for (int i = 0; i < 4; i++)
                {
                    float k = Store.S.EqAnimation && AppHost.Media.Playing ? (float)(0.5 + 0.5 * Math.Sin(sec * (6.3 + i * 1.1) + i * 1.7)) : 0.35f;
                    float bh = 4 + 10 * k;
                    float bx = rightEdge - 22 + i * 5.5f;
                    Gfx.Fill(c, new SKRect(bx, s.MidY - bh / 2, bx + 3, s.MidY + bh / 2), 1.5f, Themes.Album);
                }
                break;
        }
    }

    string CollapsedMusicText()
    {
        var m = AppHost.Media;
        if (Store.S.CollapsedText == 2 && Store.S.Lyrics)
        {
            var L = AppHost.Lyrics;
            if (L.Lines != null)
            {
                int i = L.IndexAt(m.CurrentPosition);
                string line = i >= 0 ? L.Lines[i].text : "";
                return line.Length > 0 ? line : "• • •";
            }
        }
        return m.Artist.Length > 0 && Store.S.CollapsedText == 1 ? m.Title + " — " + m.Artist : m.Title;
    }

    string lastCText, lastLyricsSong, lastClock;
    float voice;

    static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    void DrawPeek(SKCanvas c, SKRect s)
    {
        var tok = Themes.Current;
        var r = new SKRect(Wc / 2 - PeekW / 2, s.Top, Wc / 2 + PeekW / 2, s.Top + PeekH);
        float slide = (1 - peekA) * 6;
        r.Offset(0, slide);
        var icon = new SKRect(r.Left + 14, r.MidY - 17, r.Left + 48, r.MidY + 17);
        if (peekCover != null) Gfx.Image(c, peekCover, icon, 9);
        else Gfx.Icon(c, peekGlyph, icon, 19, peekColor);
        var acts = peekActions;
        float actW = 0;
        if (acts != null) foreach (var a in acts) actW += (a.text.Length > 0 ? 18 + a.text.Length * 7.2f : 30) + 6;
        float textRight = acts != null ? r.Right - 14 - actW : peekBar >= 0 ? r.Right - 116 : r.Right - 18;
        if (acts != null)
        {
            float bx = r.Right - 14;
            for (int i = acts.Length - 1; i >= 0; i--)
            {
                var a = acts[i];
                float bw = a.text.Length > 0 ? 18 + a.text.Length * 7.2f : 30;
                var br = new SKRect(bx - bw, r.MidY - 15, bx, r.MidY + 15);
                bool primary = a.text.Length == 0;
                float hv = ui.Hov("pk:" + i);
                Gfx.Fill(c, br, 15, primary ? Gfx.Mix(peekColor, SKColors.White, hv * 0.15f) : Gfx.Mix(tok.CardHover, tok.Text.WithAlpha(60), hv * 0.5f));
                if (a.glyph.Length > 0) Gfx.Icon(c, a.glyph, br, 12, primary ? SKColors.White : tok.Text);
                else Gfx.Text(c, a.text, br, 12, tok.Text, true, Align.Center);
                ui.Add(br, "pk:" + i, a.act);
                bx -= bw + 6;
            }
        }

        if (string.IsNullOrEmpty(peekSub)) Gfx.Text(c, peekTitle, new SKRect(icon.Right + 12, r.Top, textRight, r.Bottom), 14, tok.Text, true);
        else
        {
            Gfx.Text(c, peekTitle, new SKRect(icon.Right + 12, r.Top + 9, textRight, r.MidY + 1), 14, tok.Text, true);
            Gfx.Text(c, peekSub, new SKRect(icon.Right + 12, r.MidY + 1, textRight, r.Bottom - 9), 12, tok.Dim);
        }
        if (peekBar >= 0)
        {
            float v = ui.Anim("peekbar", peekBar, 20f);
            var tr = new SKRect(r.Right - 106, r.MidY - 3, r.Right - 18, r.MidY + 3);
            Gfx.Fill(c, tr, 3, tok.CardHover);
            Gfx.Fill(c, new SKRect(tr.Left, tr.Top, tr.Left + Math.Max(6, tr.Width * v), tr.Bottom), 3, tok.Text);
        }
    }

    void DrawExpanded(SKCanvas c, float dt)
    {
        var tok = Themes.Current;
        float x0 = Wc / 2 - EW / 2, y0 = Top;
        float slideY = (1 - contentA) * -8;
        c.Save();
        c.Translate(0, slideY);

        // --- вкладки: подсветка плавно «переезжает» ---
        var tabs = Tabs;
        float tx = x0 + 16, ty = y0 + 10, tw = tabs.Count > 7 ? 36 : 42, tgap = tabs.Count > 7 ? 3 : 4;
        int ci = Math.Max(0, tabs.IndexOf(current));
        float px = ui.Anim("tabx", tx + ci * (tw + tgap), 18f);
        Gfx.Fill(c, new SKRect(px, ty, px + tw, ty + 30), 15, tok.CardHover);
        for (int i = 0; i < tabs.Count; i++)
        {
            var m = tabs[i];
            var r = new SKRect(tx + i * (tw + tgap), ty, tx + i * (tw + tgap) + tw, ty + 30);
            float sel = ui.Anim("tabsel:" + m.Id, m == current ? 1 : 0, 16f);
            float hv = ui.Hov("tab:" + m.Id);
            if (m != current && hv > 0.01f) Gfx.Fill(c, r, 15, tok.Card.WithAlpha((byte)(tok.Card.Alpha * hv)));
            Gfx.Icon(c, m.Glyph, r, 15, Gfx.Mix(tok.Dim, tok.Text, Math.Max(sel, hv * 0.6f)));
            string id = m.Id;
            var tz = ui.Add(r, "tab:" + id, () => Select(id));
            if (Store.S.TabWheel) tz.Wheel = d => { int k = Math.Clamp(tabs.IndexOf(current) + (d < 0 ? 1 : -1), 0, tabs.Count - 1); Select(tabs[k].Id); };
        }
        // --- справа: нагрузка и шестерёнка ---
        var st = AppHost.Stats;
        var bat = QuickSettings.Battery();
        float tabsEnd = tx + tabs.Count * (tw + tgap) + 8;
        float statsRight = x0 + EW - 54;
        string stats = $"CPU {st.Cpu}%  ·  RAM {st.RamUsedGb:0.0} ГБ" + (bat.present ? $"  ·  {bat.percent}%" + (bat.charging ? "⚡" : "") : "");
        if (statsRight - Gfx.Measure(stats, 11) < tabsEnd + 8) stats = $"CPU {st.Cpu}%  ·  {st.RamUsedGb:0.0} ГБ";   // мало места — короче
        float statsW = Gfx.Measure(stats, 11);
        if (statsRight - statsW >= tabsEnd + 8)
            Gfx.Text(c, stats, new SKRect(statsRight - statsW - 2, ty, statsRight, ty + 30), 11, tok.Dim, false, Align.Right);
        else statsW = -8;    // совсем тесно — нагрузку не показываем
        // название вкладки — только если помещается между вкладками и нагрузкой, без наложения
        float nameRight = statsRight - statsW - 14;
        if (current != null && nameRight - tabsEnd >= Gfx.Measure(current.Name, 13, true) + 4)
            Gfx.Text(c, current.Name, new SKRect(tabsEnd, ty, nameRight, ty + 30), 13, tok.Dim, true);
        if (Locked) Gfx.Icon(c, "\uE72E", new SKRect(x0 + EW - 72, ty, x0 + EW - 48, ty + 30), 12, Themes.Accent);
        ui.IconButton(c, "gear", new SKRect(x0 + EW - 46, ty, x0 + EW - 16, ty + 30), "", 14, tok.Dim, SKColors.Transparent, AppHost.OpenSettings);

        // --- содержимое вкладки: смена со сдвигом ---
        if (current != null)
        {
            var area = new SKRect(x0 + 16, y0 + 52, x0 + EW - 16, y0 + EH - 14);
            float a = Gfx.Alpha;
            Gfx.Alpha = a * tabA;
            c.Save();
            c.Translate((1 - tabA) * 22 * tabDir, 0);
            try { current.Draw(c, ui, area, dt); } catch (Exception ex) { Log.Write(ex); }
            c.Restore();
            Gfx.Alpha = a;
        }
        c.Restore();
    }

    public override void Destroy()
    {
        Frames.Remove(this);
        backing?.Destroy();
        try { W32.RevokeDragDrop(Hwnd); } catch { }
        base.Destroy();
    }
}
