using System.Diagnostics;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>Общая основа вкладок: каскадное появление элементов (задержка 45 мс, fade + scale 0.94→1).</summary>
public abstract class ModuleBase : IModule
{
    public abstract string Id { get; }
    public abstract string Glyph { get; }
    public abstract string Name { get; }
    protected bool busy;
    long shownMs = Environment.TickCount64;
    float appear;
    readonly Stack<float> alphas = new();

    public virtual bool Animating => busy;
    public virtual bool Ticking => false;
    protected static Tokens T => Themes.Current;
    protected static IslandWindow Host => AppHost.Island;

    public virtual void Shown() { shownMs = Environment.TickCount64; }
    public virtual void Hidden() { }
    public virtual bool Key(int vk) => false;
    public virtual void Char(char ch) { }
    public virtual bool Wheel(int delta) => false;
    public virtual void Blur() { }

    public void Draw(SKCanvas c, UiState ui, SKRect area, float dt)
    {
        appear = (Environment.TickCount64 - shownMs) / 1000f;
        busy = false;
        Paint(c, ui, area, dt);
    }

    protected abstract void Paint(SKCanvas c, UiState ui, SKRect a, float dt);

    protected void Push(SKCanvas c, int i, SKRect r)
    {
        float sp = Ease.Speed;
        float k = Ease.Clamp01((appear - 0.045f * i * sp - 0.06f) / (0.24f * sp));
        float e = 1 - (1 - k) * (1 - k) * (1 - k);
        if (k < 1) busy = true;
        alphas.Push(Gfx.Alpha);
        Gfx.Alpha *= e;
        float s = 0.94f + 0.06f * e;
        c.Save();
        c.Translate(r.MidX, r.MidY); c.Scale(s); c.Translate(-r.MidX, -r.MidY);
    }

    protected void Pop(SKCanvas c)
    {
        c.Restore();
        Gfx.Alpha = alphas.Count > 0 ? alphas.Pop() : 1;
    }

    protected static SKRect R(float x, float y, float w, float h) => new(x, y, x + w, y + h);
    protected static string When(DateTime t)
    {
        if (!Store.S.RelativeTime) return t.ToString("HH:mm");
        var d = DateTime.Now - t;
        return d.TotalMinutes < 1 ? "сейчас" : d.TotalHours < 1 ? $"{(int)d.TotalMinutes} мин назад" : d.TotalDays < 1 ? $"{(int)d.TotalHours} ч назад" : t.ToString("dd.MM");
    }
    protected static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}

// ============================================================================
// МУЗЫКА: обложка, тексты, прогресс с перемоткой, управление, источник звука
// ============================================================================
public sealed class MusicModule : ModuleBase
{
    string likedKey = "";
    bool rating;
    void Rate(bool like, string key)
    {
        if (rating) return;
        rating = true;
        string who = PlayerLikes.Name(PlayerLikes.Current);
        Task.Run(() => PlayerLikes.Rate(like)).ContinueWith(tk => AppHost.Dq.TryEnqueue(() =>
        {
            rating = false;
            string res = tk.IsCompletedSuccessfully ? tk.Result : "Не получилось";
            bool ok = res.Contains("♥") && !res.Contains("если");
            if (ok && like) likedKey = key;
            Host.ShowPeek(like ? "\uEB52" : "\uE8E0", who, L.T(res), like ? new SKColor(255, 80, 100) : Themes.Accent, -1, null, 2000);
            Host.Kick();
        }));
    }

    public override string Id => "music";
    public override string Glyph => "";
    public override string Name => "Сейчас играет";
    public override bool Ticking => AppHost.Media.Playing;

    bool devices;
    int lyricIdx = -2;
    long lastSeek;
    float scrub = -1;         // куда тянут полосу (0..1), −1 — не тянут
    bool seekWarned;

    void SeekTo(TimeSpan to)
    {
        _ = SeekToAsync(to);
    }

    async Task SeekToAsync(TimeSpan to)
    {
        bool ok = await AppHost.Media.SeekAsync(to);
        if (!ok && !seekWarned)
        {
            seekWarned = true;
            Host.ShowPeek("\uE916", L.T("Перемотка"), L.T("Этот плеер не даёт перематывать со стороны — только в нём самом"), Themes.Accent, -1, null, 3500);
        }
        else if (ok) seekWarned = false;
    }

    public MusicModule()
    {
        AppHost.Media.TrackChanged += () => { lyricIdx = -2; LoadLyrics(); };
    }

    public override void Shown() { base.Shown(); LoadLyrics(); AppHost.Audio.Refresh(true); devices = false; }

    void LoadLyrics()
    {
        var m = AppHost.Media;
        if (Store.S.Lyrics && m.Title.Length > 0 && Host?.State == IState.Expanded) _ = AppHost.Lyrics.LoadAsync(m.Artist, m.Title, m.Duration);
    }

    // ----- значок программы-источника (Chrome, Spotify, Яндекс Музыка…) на обложке -----
    static readonly Dictionary<string, SKBitmap> srcIcons = new();
    static SKBitmap SourceIcon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (srcIcons.TryGetValue(id, out var bmp)) return bmp;
        bmp = null;
        try
        {
            string name = id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? id[..^4] : id.Split('!')[0].Split('_')[0];
            if (name.Contains('.')) name = name[(name.LastIndexOf('.') + 1)..];
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(name))
            {
                using (p)
                {
                    IntPtr h = Native.OpenProcess(0x1000, false, (uint)p.Id);
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        var sb = new System.Text.StringBuilder(1024); int size = sb.Capacity;
                        if (Native.QueryFullProcessImageName(h, 0, sb, ref size)) { bmp = IconImages.ForApp(sb.ToString(), IntPtr.Zero, 32); break; }
                    }
                    finally { Native.CloseHandle(h); }
                }
            }
        }
        catch { }
        srcIcons[id] = bmp;
        return bmp;
    }

    bool lyricsOpen = true;

    float wavePhase;

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var M = AppHost.Media;
        var A = AppHost.Audio;
        var t = T;
        float x = a.Left, y = a.Top, w = a.Width;
        bool has = M.HasSession && M.Title.Length > 0;
        float cov = a.Height < 200 ? 64 : 76;

        // --- обложка со значком источника, название, кнопки справа ---
        Push(c, 0, R(x, y, w, cov));
        var cover = R(x, y, cov, cov);
        if (M.Cover != null) Gfx.Image(c, M.Cover, cover, 14);
        else { Gfx.Fill(c, cover, 14, t.Card); Gfx.Icon(c, "", cover, 26, t.Dim); }
        var src = has ? SourceIcon(M.SourceId) : null;
        if (src != null)
        {
            var b = R(cover.Right - 18, cover.Bottom - 18, 24, 24);
            Gfx.Circle(c, b.MidX, b.MidY, 12.5f, t.Light ? SKColors.White : new SKColor(20, 20, 24));
            Gfx.ImageFit(c, src, R(b.Left + 3, b.Top + 3, 18, 18));
        }
        float ix = cover.Right + 18, ctlW = 150, iw = w - (ix - x) - ctlW;
        Gfx.Text(c, has ? M.Title : "Ничего не играет", R(ix, y + cov / 2 - 24, iw, 24), 17, t.Text, true);
        Gfx.Text(c, has ? M.Artist : "Включите музыку в любом плеере", R(ix, y + cov / 2 + 2, iw, 20), 13, t.Dim);
        float cy = y + cov / 2, cxr = x + w - ctlW / 2;
        ui.IconButton(c, "prev", R(cxr - 66, cy - 20, 40, 40), "", 17, t.Text, SKColors.Transparent, M.Prev);
        ui.IconButton(c, "play", R(cxr - 22, cy - 24, 44, 48), M.Playing ? "" : "", 24, t.Text, SKColors.Transparent, M.PlayPause);
        ui.IconButton(c, "next", R(cxr + 26, cy - 20, 40, 40), "", 17, t.Text, SKColors.Transparent, M.Next);
        Pop(c);

        // --- волнистая полоска прогресса ---
        var pos = M.CurrentPosition;
        var dur = M.Duration;
        float frac = dur.TotalSeconds > 0 ? (float)Math.Clamp(pos.TotalSeconds / dur.TotalSeconds, 0, 1) : 0;
        float by = y + cov + 16;
        Push(c, 1, R(x, by - 10, w, 20));
        var bar = R(x, by - 10, w, 20);
        float hv = ui.Hov("seek");
        if (scrub >= 0) { frac = scrub; pos = TimeSpan.FromSeconds(dur.TotalSeconds * scrub); }
        float px = bar.Left + bar.Width * frac;
        if (M.Playing) wavePhase += dt * 6f;
        if (M.Playing && Store.S.BeatSync) ProgressBar.Feed(AppHost.Audio?.OutputLevel() ?? 0, dt);
        ProgressBar.Draw(c, bar, by, px, M.Playing, wavePhase, hv, t.Text);
        // перемотка: тянем — полоса и время идут за мышкой, отпустили — перематываем; колесо — ±5 с
        if (scrub >= 0 && ui.PressId != "seek")
        {
            var to = TimeSpan.FromSeconds(dur.TotalSeconds * scrub);
            scrub = -1;
            SeekTo(to);
        }
        var z = ui.Add(bar, "seek");
        z.Drag = (mx, my) => { if (dur.TotalSeconds > 0) scrub = Ease.Clamp01((mx - bar.Left) / bar.Width); };
        z.Wheel = d => { if (dur.TotalSeconds > 0 && Environment.TickCount64 - lastSeek > 120) { lastSeek = Environment.TickCount64; SeekTo(M.CurrentPosition + TimeSpan.FromSeconds(d > 0 ? 5 : -5)); } };
        if (scrub >= 0 || hv > 0.3f)
        {
            // подсказка со временем над полосой
            float tx = scrub >= 0 ? bar.Left + bar.Width * scrub : Math.Clamp(ui.Mx, bar.Left, bar.Right);
            var tip = TimeSpan.FromSeconds(dur.TotalSeconds * Ease.Clamp01((tx - bar.Left) / bar.Width));
            if (dur.TotalSeconds > 0)
            {
                var tr = R(Math.Clamp(tx - 22, bar.Left - 4, bar.Right - 40), by - 30, 44, 18);
                Gfx.Fill(c, tr, 9, t.Card.WithAlpha(235));
                Gfx.Text(c, Fmt(tip), tr, 11, t.Text, true);
            }
        }
        Pop(c);

        // --- строка: время, громкость, «Повтор», перемешать, текст, устройства, оставшееся время ---
        float ry = by + 14;
        Push(c, 2, R(x, ry, w, 30));
        Gfx.Text(c, Fmt(pos), R(x, ry, 40, 30), 12, t.Dim);
        float rx = x + 50;
        ui.IconButton(c, "mute", R(rx, ry + 1, 28, 28), A.Muted || A.Volume < 0.01f ? "" : "", 13, A.Muted ? new SKColor(255, 69, 58) : t.Text, SKColors.Transparent, () => { A.Muted = !A.Muted; });
        ui.Slider(c, "vol", R(rx + 30, ry, 86, 30), A.Muted ? 0 : A.Volume, v => { A.Volume = v; });
        rx += 126;
        bool repOn = M.Repeat != Windows.Media.MediaPlaybackAutoRepeatMode.None;
        string repText = M.Repeat == Windows.Media.MediaPlaybackAutoRepeatMode.Track ? "Трек" : "Повтор";
        ui.Button(c, "rep", R(rx, ry + 2, 84, 26), 13, repOn ? Themes.Accent.WithAlpha(70) : t.Card, t.CardHover, r =>
        {
            Gfx.Icon(c, M.Repeat == Windows.Media.MediaPlaybackAutoRepeatMode.Track ? "" : "", R(r.Left + 8, r.Top, 18, r.Height), 12, repOn ? Themes.Accent : t.Text);
            Gfx.Text(c, repText, R(r.Left + 28, r.Top, r.Width - 32, r.Height), 12, t.Text, true);
        }, M.CycleRepeat);
        rx += 92;
        ui.IconButton(c, "shuf", R(rx, ry + 1, 28, 28), "", 13, M.Shuffle ? Themes.Accent : t.Text, M.Shuffle ? Themes.Accent.WithAlpha(50) : t.Card, M.ToggleShuffle);
        rx += 34;
        ui.IconButton(c, "lyrbtn", R(rx, ry + 1, 28, 28), "", 13, lyricsOpen ? (t.Light ? SKColors.White : SKColors.Black) : t.Text, lyricsOpen ? t.Text : t.Card, () => { lyricsOpen = !lyricsOpen; if (lyricsOpen) LoadLyrics(); });
        rx += 34;
        ui.IconButton(c, "out", R(rx, ry + 1, 28, 28), "", 13, devices ? Themes.Accent : t.Text, devices ? t.CardHover : t.Card, () => { devices = !devices; A.Refresh(true); });
        // лайк и дизлайк — для Яндекс Музыки (приложение или вкладка браузера)
        var player = PlayerLikes.Current;
        if (player != PlayerLikes.Player.None && rx + 34 + 62 < x + w - 54)
        {
            rx += 34;
            string key = M.Artist + "|" + M.Title;
            bool liked = likedKey == key;
            var heart = new SKColor(255, 80, 100);
            ui.IconButton(c, "ymlike", R(rx, ry + 1, 28, 28), liked ? "\uEB52" : "\uEB51", 13, liked ? heart : t.Text, liked ? heart.WithAlpha(50) : t.Card, () => Rate(true, key));
            if (PlayerLikes.HasDislike(player))
            {
                rx += 34;
                ui.IconButton(c, "ymdis", R(rx, ry + 1, 28, 28), "\uE8E0", 13, t.Text, t.Card, () => Rate(false, key));
            }
        }
        var left = dur - pos; if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        Gfx.Text(c, "-" + Fmt(left), R(x + w - 48, ry, 48, 30), 12, t.Dim, false, Align.Right);
        Pop(c);

        // --- синхронный текст песни: прошлая строка, текущая (крупно), следующая ---
        float ly = ry + 40;
        if (lyricsOpen && Store.S.Lyrics && a.Bottom - ly >= 26)
        {
            Push(c, 3, R(x, ly, w, a.Bottom - ly));
            var L = AppHost.Lyrics;
            string prev = "", cur = "", next = "";
            if (has && L.Lines != null)
            {
                int i = L.IndexAt(pos);
                if (i != lyricIdx) { lyricIdx = i; ui.SetAnim("lyr", 0); }
                prev = i > 0 ? L.Lines[i - 1].text : "";
                cur = i >= 0 ? L.Lines[i].text : "• • •";
                if (cur.Length == 0) cur = "• • •";
                next = i + 1 < L.Lines.Count ? L.Lines[i + 1].text : "";
            }
            else if (has && L.Loading) cur = "Ищу текст песни…";
            else if (has) cur = "Текст песни не найден";
            float la = ui.Anim("lyr", 1, 9f);
            float sa = Gfx.Alpha;
            float room = a.Bottom - ly;
            bool three = room >= 70;
            float lh = three ? room / 3 : room;
            float off = (1 - la) * 10;
            if (three)
            {
                Gfx.Alpha = sa * (0.5f + 0.5f * la);
                Gfx.Text(c, prev, R(x, ly + off, w, lh), 12, t.Dim, false, Align.Center);
                Gfx.Text(c, next, R(x, ly + lh * 2 + off, w, lh), 12, t.Dim, false, Align.Center);
            }
            Gfx.Alpha = sa * (0.3f + 0.7f * la);
            Gfx.Text(c, cur, R(x, ly + (three ? lh : 0) + off, w, lh), 15, Gfx.Mix(t.Text, Themes.Album, t.Light ? 0.45f : 0.25f), true, Align.Center);
            Gfx.Alpha = sa;
            if (has && L.Lines != null && !L.Synced)
                Gfx.Text(c, "≈ без точного времени · " + L.Source, R(x, a.Bottom - 14, w, 14), 9.5f, t.Dim.WithAlpha(150), false, Align.Right);
            Pop(c);
        }

        // --- список устройств вывода ---
        if (devices)
        {
            var outs = A.Outputs;
            float lh = 34, lw = 280;
            var box = R(x + w - lw, ry - 8 - Math.Max(1, outs.Count) * lh - 12, lw, Math.Max(1, outs.Count) * lh + 12);
            if (box.Top < y) box = R(box.Left, y, lw, box.Height);
            ui.Add(a, "closeDev", () => devices = false).Cursor = 0;
            Gfx.Shadow(c, PathOf(box, 14), new SKColor(0, 0, 0, 90), 10, 4);
            Gfx.Fill(c, box, 14, t.Light ? SKColors.White : new SKColor(30, 30, 34));
            if (outs.Count == 0) Gfx.Text(c, "Устройства не найдены", R(box.Left + 14, box.Top + 6, lw - 28, lh), 13, t.Dim);
            for (int i = 0; i < outs.Count; i++)
            {
                var d = outs[i];
                var r = R(box.Left + 6, box.Top + 6 + i * lh, lw - 12, lh);
                bool sel = d.Id == A.DefaultOutId;
                string id = d.Id;
                ui.Button(c, "dev" + i, r, 10, sel ? Themes.Accent.WithAlpha(60) : SKColors.Transparent, t.CardHover, rr =>
                {
                    Gfx.Icon(c, sel ? "" : "", R(rr.Left + 4, rr.Top, 24, rr.Height), 13, sel ? Themes.Accent : t.Dim);
                    Gfx.Text(c, d.Name, R(rr.Left + 32, rr.Top, rr.Width - 40, rr.Height), 13, t.Text);
                }, () => { A.SetDefaultOutput(id); devices = false; Host.ShowPeek("", "Звук: " + A.DefaultOutName, null, Themes.Accent); });
            }
        }
    }

    static SKPath PathOf(SKRect r, float rad) { var p = new SKPath(); p.AddRoundRect(new SKRoundRect(r, rad, rad)); return p; }
}

// ============================================================================
// ВИДЖЕТЫ: погода, часы мира, фокус-таймер (помодоро), календарь, дела
// ============================================================================
public sealed class WidgetsModule : ModuleBase
{
    public override string Id => "widgets";
    public override string Glyph => "";
    public override string Name => "Виджеты";
    public override bool Ticking => true;

    static bool running, pomodoro, breakPhase;
    static DateTime end;
    static TimeSpan left = TimeSpan.FromMinutes(25), set = TimeSpan.FromMinutes(25);
    readonly TextField todoField = new() { Placeholder = "Новое дело…" };
    int dueIdx;
    static readonly string[] DueNames = { "без срока", "через 15 мин", "через 1 час", "через 3 часа" };
    static readonly int[] DueMins = { 0, 15, 60, 180 };
    float todoScroll;

    public WidgetsModule()
    {
        set = left = TimeSpan.FromMinutes(Store.S.FocusMinutes);
        todoField.Submit = AddTodo;
    }

    public bool TimerRunning => running;
    static string label = "";
    public string TimerLabel => label;
    public float TimerProgress => set.TotalSeconds > 0 ? (float)Math.Clamp(1 - Remaining.TotalSeconds / set.TotalSeconds, 0, 1) : 0;

    /// <summary>Таймер с подписью («Отчёт», «Пицца») — от Джарвиса или из виджета.</summary>
    public static void StartLabeled(int minutes, string lbl)
    {
        pomodoro = false; breakPhase = false; label = (lbl ?? "").Trim();
        set = left = TimeSpan.FromMinutes(minutes); running = false;
        StartPause();
    }
    static TimeSpan Remaining => running ? (end > DateTime.Now ? end - DateTime.Now : TimeSpan.Zero) : left;
    public string TimerText => Remaining.TotalHours >= 1 ? Remaining.ToString(@"h\:mm\:ss") : Remaining.ToString(@"mm\:ss");

    public override void Shown() { base.Shown(); _ = AppHost.Weather.RefreshAsync(); if (Store.S.SkiWeather && Store.S.SkiView) _ = AppHost.Ski.RefreshAsync(); }
    public override void Blur() { if (todoField.Focused) todoField.Blur(); }
    public override bool Key(int vk) => todoField.Key(vk);
    public override void Char(char ch) => todoField.Char(ch);
    public override bool Wheel(int d) { todoScroll = Math.Max(0, todoScroll - Math.Sign(d) * 28); return true; }

    // ---------- таймер ----------
    public void Tick()
    {
        if (running && DateTime.Now >= end) Finish();
    }

    static void SetTimer(int min) { label = ""; pomodoro = false; breakPhase = false; set = left = TimeSpan.FromMinutes(min); running = false; AppHost.Island.Kick(); }
    static void StartPomodoro() { label = ""; pomodoro = true; breakPhase = false; set = left = TimeSpan.FromMinutes(25); running = false; StartPause(); }

    static void StartPause()
    {
        if (running) { left = Remaining; running = false; }
        else { if (left <= TimeSpan.Zero) left = set; end = DateTime.Now + left; running = true; }
        AppHost.Island.Kick();
    }

    static void Reset() { running = false; left = set; AppHost.Island.Kick(); }

    static void Finish()
    {
        running = false; left = TimeSpan.Zero;
        string msg = pomodoro ? (breakPhase ? "Перерыв окончен — за работу!" : "Помодоро готово — перерыв 5 минут") : label.Length > 0 ? label : "Таймер завершён";
        var again = set;
        string mins = Math.Round(set.TotalMinutes) + " мин";
        AppHost.Notify("\uE916", msg, "Время вышло · " + mins, new SKColor(255, 159, 10), true);
        if (!pomodoro)
            AppHost.Island.ShowCard("\uE916", msg, "Время вышло · " + mins, new SKColor(255, 159, 10), 20000,
                ("Ещё раз", "", () => { set = left = again; running = false; StartPause(); }),
                ("", "\uE73E", () => { }));
        else AppHost.Island.ShowPeek("\uE916", msg, null, new SKColor(255, 159, 10));
        if (pomodoro) { breakPhase = !breakPhase; set = left = TimeSpan.FromMinutes(breakPhase ? 5 : 25); StartPause(); }
    }

    // ---------- дела ----------
    void AddTodo()
    {
        string s = todoField.Text.Trim();
        if (s.Length == 0) return;
        int m = DueMins[dueIdx];
        DateTime? due = m > 0 ? DateTime.Now.AddMinutes(m) : null;
        // «позвонить маме через 30 минут», «завтра в 9 встреча» — время понимаем прямо из текста
        if (due == null) { var (txt, d) = ReminderParser.Parse(s); if (d != null && txt.Length > 0) { s = txt; due = d; } }
        Store.S.Todos.Insert(0, new TodoItem { Text = s, Due = due });
        Store.SaveSoon();
        todoField.Text = ""; todoField.Caret = 0; dueIdx = 0;
    }

    public static void CheckTodos()
    {
        if (Power.Sleeping) return; // в игре не беспокоим — покажем потом
        bool any = false;
        foreach (var r in Store.S.Todos)
        {
            if (r.Done || r.Fired || r.Due == null || r.Due > DateTime.Now) continue;
            r.Fired = true; any = true;
            AppHost.Notify("", r.Text, "Напоминание", new SKColor(255, 159, 10), true);
            var item = r;
            AppHost.Island.ShowCard("", r.Text, "Напоминание", new SKColor(255, 159, 10), 30000,
                ("+10 мин", "", () => { item.Due = DateTime.Now.AddMinutes(10); item.Fired = false; Store.SaveSoon(); }),
                ("", "\uE73E", () => { item.Done = true; Store.SaveSoon(); }));
            if (Store.S.Jarvis && Store.S.JarvisSpeak) AppHost.Jarvis?.Say("Напоминаю: " + r.Text, false);   // голосом, если Джарвис включён
        }
        if (any) Store.SaveSoon();
    }

    // ----- скорость сети -----
    static long netRx = -1, netTx, netAt;
    static readonly Queue<float> netHist = new();
    static float downBps, upBps;
    public static float DownBps => downBps;

    public static void SampleNet()
    {
        long now = Environment.TickCount64;
        if (now - netAt < 1000) return;
        long rx = 0, tx = 0;
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                var st = ni.GetIPStatistics();
                rx += st.BytesReceived; tx += st.BytesSent;
            }
        }
        catch { return; }
        if (netRx >= 0 && now > netAt)
        {
            float sec = (now - netAt) / 1000f;
            downBps = Math.Max(0, (rx - netRx) / sec); upBps = Math.Max(0, (tx - netTx) / sec);
            netHist.Enqueue(downBps);
            while (netHist.Count > 30) netHist.Dequeue();
        }
        netRx = rx; netTx = tx; netAt = now;
    }

    static string Speed(float bps) => bps >= 1 << 20 ? (bps / 1048576f).ToString("0.0") + " МБ/с" : (bps / 1024f).ToString("0") + " КБ/с";

    void DrawNet(SKCanvas c, UiState ui, SKRect r)
    {
        SampleNet();
        busy = true;
        var t = T;
        Gfx.Text(c, "СЕТЬ", R(r.Left + 12, r.Top + 8, r.Width - 24, 14), 10, t.Dim, true);
        Gfx.Text(c, "↓ " + Speed(downBps), R(r.Left + 12, r.Top + 26, r.Width - 24, 20), 15, new SKColor(48, 209, 88), true);
        Gfx.Text(c, "↑ " + Speed(upBps), R(r.Left + 12, r.Top + 48, r.Width - 24, 16), 12, new SKColor(10, 132, 255));
        var g = R(r.Left + 12, r.Top + 70, r.Width - 24, r.Height - 80);
        if (netHist.Count > 1)
        {
            float max = Math.Max(1, netHist.Max());
            using var p = new SKPath();
            int i = 0, n = netHist.Count;
            foreach (var v in netHist)
            {
                float x = g.Left + g.Width * i / (n - 1), y = g.Bottom - g.Height * v / max;
                if (i++ == 0) p.MoveTo(x, y); else p.LineTo(x, y);
            }
            using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, Color = Gfx.A(new SKColor(48, 209, 88, 200)) };
            c.DrawPath(p, sp);
        }
    }

    // ----- обратный отсчёт -----
    void DrawCountdown(SKCanvas c, SKRect r)
    {
        var t = T;
        var left = Store.S.CountdownDate - DateTime.Now;
        Gfx.Text(c, "ОБРАТНЫЙ ОТСЧЁТ", R(r.Left + 12, r.Top + 8, r.Width - 24, 14), 10, t.Dim, true);
        Gfx.Text(c, Store.S.CountdownTitle, R(r.Left + 12, r.Top + 24, r.Width - 24, 18), 13, t.Text, true);
        string big = left.TotalSeconds <= 0 ? "Наступило!" : left.TotalDays >= 1 ? (L.Lang == "ru" ? $"{(int)left.TotalDays}д {left.Hours:00}ч {left.Minutes:00}м" : L.Lang == "uz" ? $"{(int)left.TotalDays}k {left.Hours:00}s {left.Minutes:00}d" : $"{(int)left.TotalDays}d {left.Hours:00}h {left.Minutes:00}m") : $"{left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
        Gfx.Text(c, big, R(r.Left + 12, r.Top + 48, r.Width - 24, 30), 18, Themes.Accent, true);
        Gfx.Text(c, Store.S.CountdownDate.ToString("ddd, d MMM · HH:mm", L.Culture), R(r.Left + 12, r.Top + 82, r.Width - 24, 16), 11, t.Dim);
        if (left.TotalDays < 1) busy = true;
    }

    // ----- цитата дня -----
    static readonly string[] Quotes =
    {
        "Маленькие шаги каждый день приводят к большим переменам.", "Лучшее время начать было вчера. Следующее лучшее — сейчас.",
        "Дисциплина — это мост между целями и результатом.", "Не сравнивай свою главу 1 с чужой главой 20.",
        "Сделано лучше, чем идеально.", "Устала — отдохни, но не сдавайся.", "Тот, кто хочет, ищет возможности.",
        "Секрет движения вперёд — начать.", "Каждый эксперт когда-то был новичком.", "Ошибка — это доказательство того, что ты пытаешься.",
        "Сила не в том, чтобы не падать, а в том, чтобы вставать.", "Мечты не работают, пока не работаешь ты.",
        "Сегодня — отличный день, чтобы стать чуть лучше вчерашней себя.", "Терпение и труд всё перетрут.", "Через тернии к звёздам.",
        "Кто рано встаёт, тому бог подаёт.", "Учиться никогда не поздно.", "Не бойся идти медленно, бойся стоять на месте.",
        "Верь в себя, даже когда никто не верит.", "Успех — это сумма небольших усилий, повторяемых изо дня в день."
    };
    static int quoteShift;

    void DrawQuote(SKCanvas c, UiState ui, SKRect r)
    {
        var t = T;
        string q = Quotes[(DateTime.Today.DayOfYear + quoteShift) % Quotes.Length];
        Gfx.Text(c, "“", R(r.Left + 10, r.Top + 4, 30, 30), 26, Themes.Accent, true);
        Gfx.Wrapped(c, q, R(r.Left + 12, r.Top + 32, r.Width - 24, r.Height - 50), 12, t.Text, false, 4);
        Gfx.Text(c, "щёлкните — следующая", R(r.Left + 12, r.Bottom - 20, r.Width - 24, 14), 9.5f, t.Dim, false, Align.Right);
        ui.Add(r, "quote", () => quoteShift++);
    }

    public static readonly string[] SmallWidgets = { "weather", "clock", "timer", "calendar", "net", "countdown", "quote" };

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        // раскладка: выбранные виджеты по два в столбце, «Дела» — высокой карточкой справа
        bool todoOn = Store.S.WidgetTodo;
        var list = Store.S.WidgetList.Where(w => SmallWidgets.Contains(w)).Distinct().ToList();
        int cols = Math.Max(1, todoOn ? 2 : 3);
        if (list.Count == 0 && !todoOn) { Gfx.Text(c, "Виджеты выключены — включите их в Floe Studio", a, 13, T.Dim, false, Align.Center); return; }
        list = list.Take(cols * 2).ToList();
        int usedCols = Math.Max(1, (list.Count + 1) / 2);
        int totalCols = usedCols + (todoOn ? 1 : 0);
        float gap = 8, cw = (a.Width - gap * (totalCols - 1)) / totalCols, ch = (a.Height - gap) / 2;
        for (int i = 0; i < list.Count; i++)
        {
            int col = i / 2, row = i % 2;
            bool tall = row == 0 && i == list.Count - 1;   // последний одинокий виджет — на всю высоту столбца
            var r = R(a.Left + col * (cw + gap), a.Top + row * (ch + gap), cw, tall ? a.Height : ch);
            switch (list[i])
            {
                case "weather": W_Weather(c, ui, r, i); break;
                case "clock": W_Clock(c, ui, r, i); break;
                case "timer": W_Timer(c, ui, r, i); break;
                case "calendar": W_Calendar(c, ui, r, i); break;
                case "net": Push(c, i, r); Gfx.Fill(c, r, 16, T.Card); DrawNet(c, ui, r); Pop(c); break;
                case "countdown": Push(c, i, r); Gfx.Fill(c, r, 16, T.Card); DrawCountdown(c, r); Pop(c); break;
                case "quote": Push(c, i, r); Gfx.Fill(c, r, 16, T.Card); DrawQuote(c, ui, r); Pop(c); break;
            }
        }
        if (todoOn) W_Todo(c, ui, R(a.Left + usedCols * (cw + gap), a.Top, cw, a.Height), 9);
    }


    void W_Weather(SKCanvas c, UiState ui, SKRect weather, int idx)
    {
        var t = T;
        // --- погода: город или курорт Амирсой (переключатель в углу карточки) ---
        Push(c, idx, weather);
        var W = AppHost.Weather;
        var S2 = AppHost.Ski;
        bool ski = Store.S.SkiWeather && Store.S.SkiView;
        ui.Button(c, "weather", weather, 16, t.Card, t.CardHover, r =>
        {
            if (ski)
            {
                Gfx.Emoji(c, S2.Emoji, R(r.Left + 10, r.Top + 10, 40, 40), 26);
                Gfx.Text(c, S2.Ok ? $"{Math.Round(S2.TopTemp):0}°" : "—°", R(r.Left + 56, r.Top + 10, r.Width - 90, 30), 24, t.Text, true);
                var rs = S2.Current;
                Gfx.Text(c, rs == null ? "Курорт не выбран" : $"{L.T(rs.Name)} · {L.T("верх")} {rs.Top} {L.T("м")}", R(r.Left + 56, r.Top + 38, r.Width - 64, 14), 10, t.Dim);
                Gfx.Text(c, S2.Ok && rs != null ? $"{L.T("Низ")} {rs.Base} {L.T("м")}: {Math.Round(S2.BaseTemp):0}°" : S2.Text, R(r.Left + 12, r.Top + 58, r.Width - 24, 16), 11, t.Text);
                Gfx.Text(c, S2.Ok ? $"Снег {Math.Round(S2.SnowDepthCm):0} см · за сутки +{S2.NewSnowCm:0.#} см" : "", R(r.Left + 12, r.Top + 75, r.Width - 24, 16), 11, new SKColor(120, 200, 255));
                Gfx.Text(c, S2.Ok ? $"Ветер {Math.Round(S2.WindKmh):0} км/ч · ощущ. {Math.Round(S2.TopFeels):0}°" : "", R(r.Left + 12, r.Top + 92, r.Width - 24, 16), 11, t.Dim);
            }
            else
            {
                Gfx.Emoji(c, W.Emoji, R(r.Left + 10, r.Top + 12, 52, 52), 34);
                Gfx.Text(c, W.Ok ? $"{Math.Round(W.Temp):0}°" : "—°", R(r.Left + 70, r.Top + 14, r.Width - 104, 34), 28, t.Text, true);
                Gfx.Text(c, W.Text, R(r.Left + 12, r.Top + 70, r.Width - 24, 18), 12, t.Text);
                Gfx.Text(c, W.Ok ? $"ощущается {Math.Round(W.Feels):0}°" : "", R(r.Left + 12, r.Top + 88, r.Width - 24, 16), 11, t.Dim);
                Gfx.Text(c, W.City, R(r.Left + 12, r.Top + 104, r.Width - 24, 16), 11, t.Dim);
            }
        }, () => { if (ski) _ = S2.RefreshAsync(true); else _ = W.RefreshAsync(true); });
        // несколько курортов — стрелка листает их
        if (ski && Store.S.Resorts.Count > 1)
            ui.Button(c, "skinext", R(weather.Right - 64, weather.Top + 8, 26, 26), 13, t.CardHover, t.Text.WithAlpha(40),
                r => Gfx.Icon(c, "\uE76C", r, 10, t.Text), () =>
            {
                Store.S.ResortIndex = (Store.S.ResortIndex + 1) % Store.S.Resorts.Count; Store.SaveSoon();
                _ = S2.RefreshAsync(true);
            });
        if (Store.S.SkiWeather)
            ui.Button(c, "skisw", R(weather.Right - 34, weather.Top + 8, 26, 26), 13, t.CardHover, t.Text.WithAlpha(40),
                r => Gfx.Emoji(c, ski ? "\U0001F3D9\uFE0F" : "\U0001F3D4\uFE0F", R(r.Left + 4, r.Top + 4, 18, 18), 13), () =>
            {
                Store.S.SkiView = !Store.S.SkiView; Store.SaveSoon();
                if (Store.S.SkiView) _ = S2.RefreshAsync();
            });
        Pop(c);
    }

    void W_Clock(SKCanvas c, UiState ui, SKRect clockR, int idx)
    {
        var t = T;
        // --- часы и часы мира ---
        Push(c, idx, clockR);
        Gfx.Fill(c, clockR, 16, t.Card);
        var now = DateTime.Now;
        Gfx.Text(c, now.ToString("HH:mm"), R(clockR.Left + 12, clockR.Top + 8, clockR.Width - 24, 34), 28, t.Text, true);
        Gfx.Text(c, L.Date(now), R(clockR.Left + 12, clockR.Top + 42, clockR.Width - 24, 16), 11, t.Dim);
        float wy = clockR.Top + 66;
        foreach (var wc in Store.S.Clocks.Take(3))
        {
            string time = "—";
            try { time = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(wc.Zone)).ToString("HH:mm"); } catch { }
            Gfx.Text(c, wc.Name, R(clockR.Left + 12, wy, clockR.Width - 70, 18), 12, t.Text);
            Gfx.Text(c, time, R(clockR.Right - 64, wy, 52, 18), 12, t.Dim, true, Align.Right);
            wy += 20;
        }
        Pop(c);
    }

    void W_Timer(SKCanvas c, UiState ui, SKRect timer, int idx)
    {
        var t = T;
        // --- фокус-таймер ---
        Push(c, idx, timer);
        Gfx.Fill(c, timer, 16, t.Card);
        var orange = new SKColor(255, 159, 10);
        float prog = set.TotalSeconds > 0 ? (float)(Remaining.TotalSeconds / set.TotalSeconds) : 0;
        float rcx = timer.Left + 46, rcy = timer.Top + 48;
        Gfx.Ring(c, rcx, rcy, 32, 6, ui.Anim("ring", prog, 10f), t.CardHover, running ? orange : t.Dim);
        Gfx.Text(c, TimerText, R(rcx - 30, rcy - 10, 60, 20), Remaining.TotalHours >= 1 ? 11 : 14, running ? orange : t.Text, true, Align.Center);
        ui.IconButton(c, "tplay", R(timer.Right - 52, timer.Top + 14, 40, 40), running ? "" : "", 15, Themes.AccentText, Themes.Accent, StartPause);
        ui.IconButton(c, "treset", R(timer.Right - 52, timer.Top + 58, 40, 32), "", 13, t.Dim, t.CardHover, Reset, false);
        float chx = timer.Left + 10, chy = timer.Bottom - 32;
        float chw = (timer.Width - 20 - 12) / 4;
        ui.Chip(c, "t5", R(chx, chy, chw, 24), "5", !pomodoro && set.TotalMinutes == 5, () => SetTimer(5));
        ui.Chip(c, "t15", R(chx + chw + 4, chy, chw, 24), "15", !pomodoro && set.TotalMinutes == 15, () => SetTimer(15));
        ui.Chip(c, "t25", R(chx + 2 * (chw + 4), chy, chw, 24), "25", !pomodoro && set.TotalMinutes == 25, () => SetTimer(25));
        ui.Chip(c, "tpom", R(chx + 3 * (chw + 4), chy, chw, 24), "🍅", pomodoro, StartPomodoro);
        Pop(c);
    }

    void W_Calendar(SKCanvas c, UiState ui, SKRect today, int idx)
    {
        var t = T;
        var now = DateTime.Now;
        // --- четвёртая карточка: календарь, скорость сети, обратный отсчёт или цитата дня ---
        Push(c, idx, today);
        Gfx.Fill(c, today, 16, t.Card);
        // «LLLL» .NET не понимает (печатал «LLLL 2026») — берём название месяца в именительном падеже
        var cul = new System.Globalization.CultureInfo(L.Lang == "en" ? "en-US" : L.Lang == "uz" ? "uz-Latn-UZ" : "ru-RU");
        string month = cul.DateTimeFormat.MonthNames[now.Month - 1] + " " + now.Year;
        if (month.Length > 0) month = char.ToUpper(month[0]) + month[1..];
        Gfx.Text(c, month, R(today.Left + 12, today.Top + 6, today.Width - 24, 18), 12, t.Text, true);
        string[] wd = { "пн", "вт", "ср", "чт", "пт", "сб", "вс" };
        float cellW = (today.Width - 16) / 7f, cellH = 13.5f;
        for (int i = 0; i < 7; i++) Gfx.Text(c, wd[i], R(today.Left + 8 + i * cellW, today.Top + 26, cellW, 12), 9, t.Dim, false, Align.Center);
        var first = new DateTime(now.Year, now.Month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7, days = DateTime.DaysInMonth(now.Year, now.Month);
        for (int d = 1; d <= days; d++)
        {
            int di = offset + d - 1, row = di / 7, col = di % 7;
            var cell = R(today.Left + 8 + col * cellW, today.Top + 40 + row * cellH, cellW, cellH);
            if (d == now.Day) Gfx.Circle(c, cell.MidX, cell.MidY, 7, Themes.Accent);
            Gfx.Text(c, d.ToString(), cell, 9.5f, d == now.Day ? Themes.AccentText : (col >= 5 ? t.Dim : t.Text), d == now.Day, Align.Center);
        }
        Pop(c);
    }

    void W_Todo(SKCanvas c, UiState ui, SKRect todo, int idx)
    {
        var t = T;
        // --- дела и напоминания ---
        Push(c, idx, todo);
        Gfx.Fill(c, todo, 16, t.Card);
        Gfx.Icon(c, "", R(todo.Left + 10, todo.Top + 8, 18, 20), 13, Themes.Accent);
        Gfx.Text(c, "Дела", R(todo.Left + 32, todo.Top + 8, 80, 20), 13, t.Text, true);
        todoField.Draw(c, ui, "todoField", R(todo.Left + 8, todo.Top + 34, todo.Width - 16, 30), () => { todoField.Focus(); Host.RequestKeyboard(); });
        ui.Chip(c, "due", R(todo.Left + 8, todo.Top + 70, todo.Width - 56, 22), "⏰ " + DueNames[dueIdx], dueIdx > 0, () => dueIdx = (dueIdx + 1) % DueNames.Length);
        ui.IconButton(c, "addTodo", R(todo.Right - 44, todo.Top + 68, 36, 26), "", 12, Themes.AccentText, Themes.Accent, AddTodo, false);
        var list = R(todo.Left + 6, todo.Top + 100, todo.Width - 12, todo.Height - 106);
        c.Save();
        c.ClipRect(list);
        float ry = list.Top - todoScroll;
        var todos = Store.S.Todos;
        if (todos.Count == 0) Gfx.Text(c, "Пока пусто", R(list.Left + 6, list.Top + 4, list.Width, 20), 12, t.Dim);
        foreach (var item in todos.Take(40).ToList())
        {
            var row = R(list.Left, ry, list.Width, 30);
            ry += 32;
            if (row.Bottom < list.Top || row.Top > list.Bottom) continue;
            var it = item;
            string rid = "todo" + it.GetHashCode();
            float hv = ui.Hov(rid);
            Gfx.Fill(c, row, 8, t.CardHover.WithAlpha((byte)(t.CardHover.Alpha * hv)));
            var box = R(row.Left + 6, row.MidY - 8, 16, 16);
            if (it.Done) { Gfx.Circle(c, box.MidX, box.MidY, 8, Themes.Accent); Gfx.Icon(c, "", box, 10, Themes.AccentText); }
            else Gfx.Stroke(c, box, 8, t.Dim, 1.5f);
            ui.Add(R(row.Left, row.Top, 28, row.Height), rid + "c", () => { it.Done = !it.Done; Store.SaveSoon(); });
            var tr = R(row.Left + 30, row.Top + (it.Due != null && !it.Done ? 2 : 0), row.Width - 58, it.Due != null && !it.Done ? 16 : row.Height);
            Gfx.Text(c, it.Text, tr, 12, it.Done ? t.Dim : t.Text);
            if (it.Done) Gfx.Line(c, tr.Left, tr.MidY, tr.Left + Math.Min(tr.Width, Gfx.Measure(it.Text, 12)), tr.MidY, t.Dim, 1);
            if (it.Due != null && !it.Done) Gfx.Text(c, ReminderParser.When(it.Due.Value), R(row.Left + 30, row.Top + 16, 140, 12), 10, it.Fired ? new SKColor(255, 159, 10) : t.Dim);
            ui.Add(row, rid);
            if (hv > 0.05f) ui.IconButton(c, rid + "x", R(row.Right - 26, row.MidY - 11, 22, 22), "", 9, t.Dim, SKColors.Transparent, () => { Store.S.Todos.Remove(it); Store.SaveSoon(); });
        }
        c.Restore();
        float maxScroll = Math.Max(0, todos.Count * 32 - list.Height);
        todoScroll = Math.Min(todoScroll, maxScroll);
        Pop(c);
    }

}

// ============================================================================
// БУФЕР ОБМЕНА: категории, поиск, закрепление, картинки, «Скопировано!»
// ============================================================================
public sealed class ClipboardModule : ModuleBase
{
    public override string Id => "clipboard";
    public override string Glyph => "";
    public override string Name => "Буфер обмена";

    sealed class Entry
    {
        public string Text;
        public byte[] Dib;
        public SKBitmap Thumb;
        public ClipItem Saved;
        public long CopiedAt;
        public DateTime Time = DateTime.Now;
        public bool Pinned => Saved != null;
    }

    static readonly List<Entry> recent = new();
    static readonly List<Entry> pinned = new();
    static string suppressText;
    static int suppressImage;
    int cat;
    float scroll;
    readonly TextField search = new() { Placeholder = "Поиск в буфере…" };

    public ClipboardModule()
    {
        if (pinned.Count == 0) foreach (var p in Store.S.Pinned) pinned.Add(new Entry { Text = p.Text, Saved = p, Time = p.Time });
        search.Changed = () => scroll = 0;
    }

    public override bool Key(int vk) => search.Key(vk);
    public override void Char(char ch) => search.Char(ch);
    public override void Blur() { if (search.Focused) search.Blur(); }
    public override bool Wheel(int d) { scroll = Math.Max(0, scroll - Math.Sign(d) * 40); return true; }

    public void FocusSearch() { search.Focus(); Host.RequestKeyboard(); }

    public static void AddText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text == suppressText) { suppressText = null; return; }
        if (pinned.Any(p => p.Text == text)) return;
        recent.RemoveAll(e => e.Text == text);
        recent.Insert(0, new Entry { Text = text });
        Trim();
    }

    public static void AddImage(byte[] dib, SKBitmap thumb)
    {
        if (dib == null || thumb == null) return;
        int hash = dib.Length ^ BitConverter.ToInt32(dib, Math.Min(dib.Length - 4, 64));
        if (hash == suppressImage) { suppressImage = 0; return; }
        recent.Insert(0, new Entry { Dib = dib, Thumb = thumb });
        // картинки занимают много памяти — храним не больше 15
        var imgs = recent.Where(e => e.Dib != null).Skip(15).ToList();
        foreach (var e in imgs) recent.Remove(e);
        Trim();
    }

    static void Trim()
    {
        while (recent.Count > Store.S.ClipMax) recent.RemoveAt(recent.Count - 1);
        AppHost.Island?.Kick();
    }

    static bool IsLink(string s) => s != null && Uri.TryCreate(s.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https");

    void Copy(Entry e)
    {
        if (e.Dib != null)
        {
            suppressImage = e.Dib.Length ^ BitConverter.ToInt32(e.Dib, Math.Min(e.Dib.Length - 4, 64));
            ClipboardImages.Write(Host.Hwnd, e.Dib);
        }
        else
        {
            suppressText = e.Text;
            ClipboardIO.WriteText(Host.Hwnd, e.Text);
        }
        e.CopiedAt = Environment.TickCount64;
    }

    void TogglePin(Entry e)
    {
        if (e.Dib != null) return; // картинки не закрепляются (слишком тяжёлые для файла настроек)
        if (e.Pinned)
        {
            Store.S.Pinned.Remove(e.Saved); e.Saved = null;
            pinned.Remove(e); recent.Insert(0, e);
        }
        else
        {
            e.Saved = new ClipItem { Text = e.Text, Pinned = true, Time = e.Time };
            Store.S.Pinned.Insert(0, e.Saved);
            recent.Remove(e); pinned.Insert(0, e);
        }
        Store.SaveSoon();
    }

    void Remove(Entry e)
    {
        if (e.Pinned) { Store.S.Pinned.Remove(e.Saved); pinned.Remove(e); Store.SaveSoon(); }
        else recent.Remove(e);
    }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        if (StreamMode.Active && Store.S.StreamHideClipboard)
        {
            Gfx.Icon(c, "\uE714", R(a.Left, a.Top + 40, a.Width, 40), 28, t.Dim);
            Gfx.Text(c, "Буфер скрыт на время стрима", R(a.Left, a.Top + 86, a.Width, 22), 14, t.Text, true, Align.Center);
            Gfx.Text(c, "Вставка Ctrl+V работает как обычно", R(a.Left, a.Top + 110, a.Width, 20), 12, t.Dim, false, Align.Center);
            return;
        }
        // --- категории и поиск ---
        Push(c, 0, R(a.Left, a.Top, a.Width, 32));
        string[] cats = { "Все", "Текст", "Картинки", "Закреплённые" };
        float cx = a.Left;
        for (int i = 0; i < cats.Length; i++)
        {
            float w = Gfx.Measure(cats[i], 12, true) + 24;
            int ci = i;
            ui.Chip(c, "cat" + i, R(cx, a.Top + 2, w, 28), cats[i], cat == i, () => { cat = ci; scroll = 0; });
            cx += w + 6;
        }
        search.Draw(c, ui, "search", R(Math.Max(cx + 6, a.Right - 210), a.Top + 1, Math.Min(210, a.Right - cx - 6), 30), () => { search.Focus(); Host.RequestKeyboard(); });
        Pop(c);

        // --- список ---
        var list = R(a.Left, a.Top + 42, a.Width, a.Height - 42);
        string q = search.Text ?? "";
        IEnumerable<Entry> src = cat switch
        {
            1 => pinned.Concat(recent).Where(e => e.Text != null),
            2 => recent.Where(e => e.Dib != null),
            3 => pinned,
            _ => pinned.Concat(recent)
        };
        var items = src.Where(e => q.Length == 0 || (e.Text != null && e.Text.Contains(q, StringComparison.OrdinalIgnoreCase))).Take(60).ToList();
        Push(c, 1, list);
        c.Save();
        c.ClipRect(list);
        if (items.Count == 0)
        {
            Gfx.Icon(c, "", R(list.Left, list.Top + 40, list.Width, 40), 28, t.Dim);
            Gfx.Text(c, q.Length > 0 ? "Ничего не найдено" : cat == 2 ? "Скопируйте картинку — она появится здесь" : "Скопируйте что-нибудь — оно появится здесь", R(list.Left, list.Top + 84, list.Width, 22), 13, t.Dim, false, Align.Center);
        }
        float y = list.Top - scroll;
        long now = Environment.TickCount64;
        int n = 0;
        foreach (var e in items)
        {
            float h = e.Dib != null ? 66 : 36;
            var row = R(list.Left, y, list.Width, h);
            y += h + 6;
            if (row.Bottom < list.Top || row.Top > list.Bottom) { n++; continue; }
            string id = "clip" + e.GetHashCode();
            bool copied = now - e.CopiedAt < 1300;
            if (copied) busy = true;
            float hv = ui.Hov(id), ok = ui.Anim("ok" + id, copied ? 1 : 0, 18f);
            Gfx.Fill(c, row, 12, Gfx.Mix(Gfx.Mix(t.Card, t.CardHover, hv), new SKColor(48, 209, 88, 70), ok));
            float ix = row.Left + 12;
            if (e.Dib != null)
            {
                var th = R(ix, row.Top + 6, Math.Min(110, 54f * e.Thumb.Width / Math.Max(1, e.Thumb.Height)), 54);
                Gfx.Image(c, e.Thumb, th, 8);
                Gfx.Text(c, copied ? "Скопировано!" : $"Картинка · {e.Time:HH:mm}", R(th.Right + 12, row.Top, row.Width - th.Width - 100, h), 13, copied ? new SKColor(48, 209, 88) : t.Text, copied);
            }
            else
            {
                Gfx.Icon(c, copied ? "" : IsLink(e.Text) ? "" : e.Pinned ? "" : "", R(ix, row.Top, 20, h), 13, copied ? new SKColor(48, 209, 88) : e.Pinned ? Themes.Accent : t.Dim);
                string one = e.Text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
                if (one.Length > 200) one = one[..200];
                Gfx.Text(c, copied ? "Скопировано!" : one, R(ix + 28, row.Top, row.Width - 120, h), 13, copied ? new SKColor(48, 209, 88) : t.Text, copied);
            }
            var entry = e;
            ui.Add(row, id, () => Copy(entry));
            if (hv > 0.05f || e.Pinned)
            {
                float ba = Gfx.Alpha;
                Gfx.Alpha = ba * Math.Max(hv, e.Pinned ? 1 : 0);
                if (e.Dib == null) ui.IconButton(c, id + "p", R(row.Right - 66, row.MidY - 14, 28, 28), e.Pinned ? "" : "", 12, e.Pinned ? Themes.Accent : t.Dim, SKColors.Transparent, () => TogglePin(entry));
                Gfx.Alpha = ba * hv;
                if (hv > 0.05f) ui.IconButton(c, id + "x", R(row.Right - 34, row.MidY - 14, 28, 28), "", 11, t.Dim, SKColors.Transparent, () => Remove(entry));
                Gfx.Alpha = ba;
            }
            n++;
        }
        float total = items.Sum(e => (e.Dib != null ? 66 : 36) + 6f);
        scroll = Math.Clamp(scroll, 0, Math.Max(0, total - list.Height));
        c.Restore();
        Pop(c);
    }
}

// ============================================================================
// ПОЛКА ФАЙЛОВ: перетащить сюда → вытащить куда угодно
// ============================================================================
public sealed class ShelfModule : ModuleBase
{
    public override string Id => "shelf";
    public override string Glyph => "";
    public override string Name => "Полка файлов";

    static readonly List<string> files = new();
    public static int Count => files.Count;
    static readonly Dictionary<string, SKBitmap> thumbs = new();
    bool dragOver;
    float scroll;

    public void SetDragOver(bool on) { dragOver = on; }
    public override bool Wheel(int d) { scroll = Math.Max(0, scroll - Math.Sign(d) * 40); return true; }

    public void Add(string[] paths)
    {
        if (paths == null) return;
        int added = 0;
        foreach (var p in paths) if (!files.Contains(p, StringComparer.OrdinalIgnoreCase)) { files.Insert(0, p); added++; }
        if (added > 0) AppHost.Island?.Mood(MyNotch.Render.Characters.Eating, 2.5);   // персонаж «ест» файл
        if (added > 0) AppHost.Notify("", added == 1 ? "Файл на полке" : $"{added} файла на полке", System.IO.Path.GetFileName(paths[0]), Themes.Accent, quiet: Host.State == IState.Expanded);
    }

    public bool TryDragOut(string zoneId)
    {
        if (zoneId == null || !zoneId.StartsWith("file:")) return false;
        if (!int.TryParse(zoneId[5..], out int i) || i < 0 || i >= files.Count) return false;
        DragOut.File(files[i]);
        return true;
    }

    static SKBitmap Thumb(string path)
    {
        if (thumbs.TryGetValue(path, out var b)) return b;
        SKBitmap bmp = null;
        try
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            var fi = new FileInfo(path);
            if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" && fi.Exists && fi.Length < 25_000_000)
            {
                using var full = SKBitmap.Decode(path);
                if (full != null)
                {
                    float k = 96f / Math.Max(full.Width, full.Height);
                    bmp = full.Resize(new SKImageInfo(Math.Max(1, (int)(full.Width * k)), Math.Max(1, (int)(full.Height * k))), SKFilterQuality.Medium);
                }
            }
        }
        catch { }
        bmp ??= IconImages.ForFile(path);
        thumbs[path] = bmp;
        return bmp;
    }

    static string Size(string p)
    {
        try
        {
            if (Directory.Exists(p)) return "папка";
            long b = new FileInfo(p).Length;
            return b < 1024 ? $"{b} {L.T("Б")}" : b < 1048576 ? $"{b / 1024.0:0} {L.T("КБ")}" : b < 1073741824 ? $"{b / 1048576.0:0.0} {L.T("МБ")}" : $"{b / 1073741824.0:0.00} {L.T("ГБ")}";
        }
        catch { return "нет доступа"; }
    }

    static void Open(string p) { try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch (Exception ex) { Log.Write(ex); } }
    static void ShowInFolder(string p) { try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch { } }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        float d = ui.Anim("drag", dragOver ? 1 : 0, 14f);
        if (files.Count == 0 || dragOver)
        {
            Push(c, 0, a);
            float s = 1 + 0.02f * d;
            c.Save(); c.Translate(a.MidX, a.MidY); c.Scale(s); c.Translate(-a.MidX, -a.MidY);
            if (d > 0.01f) Gfx.Fill(c, a, 18, Themes.Accent.WithAlpha((byte)(40 * d)));
            Gfx.Dashed(c, a, 18, Gfx.Mix(t.Dim, Themes.Accent, d), 1.5f + d);
            Gfx.Icon(c, "", R(a.Left, a.MidY - 52 - 6 * d, a.Width, 44), 30, Gfx.Mix(t.Dim, Themes.Accent, d));
            Gfx.Text(c, dragOver ? "Отпустите, чтобы положить на полку" : "Перетащите файлы сюда", R(a.Left, a.MidY - 4, a.Width, 24), 15, Gfx.Mix(t.Dim, t.Text, d), true, Align.Center);
            if (!dragOver) Gfx.Text(c, "потом вытащите их в любую папку, браузер или чат", R(a.Left, a.MidY + 22, a.Width, 18), 12, t.Dim, false, Align.Center);
            c.Restore();
            Pop(c);
            return;
        }

        // --- заголовок ---
        Push(c, 0, R(a.Left, a.Top, a.Width, 30));
        int n = files.Count;
        string word = L.Lang == "en" ? (n == 1 ? "file" : "files") : L.Lang == "uz" ? "fayl" : n % 10 == 1 && n % 100 != 11 ? "файл" : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? "файла" : "файлов";
        Gfx.Text(c, $"{n} {word} на полке · тяните, чтобы перенести · правая кнопка — показать в папке", R(a.Left, a.Top, a.Width - 100, 30), 12, t.Dim);
        ui.Button(c, "clearShelf", R(a.Right - 92, a.Top + 1, 92, 28), 14, t.Card, t.CardHover, r => Gfx.Text(c, "Очистить", r, 12, t.Text, false, Align.Center), () => { files.Clear(); });
        Pop(c);

        // --- плитки ---
        var grid = R(a.Left, a.Top + 38, a.Width, a.Height - 38);
        c.Save(); c.ClipRect(grid);
        int cols = 4;
        float gap = 8, tw = (grid.Width - gap * (cols - 1)) / cols, th = 104;
        for (int i = 0; i < files.Count; i++)
        {
            int row = i / cols, col = i % cols;
            var r = R(grid.Left + col * (tw + gap), grid.Top + row * (th + gap) - scroll, tw, th);
            if (r.Bottom < grid.Top || r.Top > grid.Bottom) continue;
            string path = files[i];
            string id = "file:" + i;
            Push(c, 1 + Math.Min(i, 8), r);
            float hv = ui.Hov(id);
            Gfx.Fill(c, r, 14, Gfx.Mix(t.Card, t.CardHover, hv));
            Gfx.ImageFit(c, Thumb(path), R(r.MidX - 24, r.Top + 12, 48, 48));
            Gfx.Text(c, System.IO.Path.GetFileName(path), R(r.Left + 8, r.Top + 66, r.Width - 16, 18), 12, t.Text, false, Align.Center);
            Gfx.Text(c, Size(path), R(r.Left + 8, r.Top + 84, r.Width - 16, 14), 10, t.Dim, false, Align.Center);
            string p = path;
            ui.Add(r, id, () => Open(p), () => ShowInFolder(p));
            if (hv > 0.05f)
            {
                float ba = Gfx.Alpha; Gfx.Alpha = ba * hv;
                ui.IconButton(c, id + "x", R(r.Right - 28, r.Top + 4, 24, 24), "", 9, t.Dim, t.Card, () => { files.Remove(p); });
                Gfx.Alpha = ba;
            }
            Pop(c);
        }
        int rows = (files.Count + cols - 1) / cols;
        scroll = Math.Clamp(scroll, 0, Math.Max(0, rows * (th + gap) - grid.Height));
        c.Restore();
    }
}

// ============================================================================
// УПРАВЛЕНИЕ: Wi-Fi, Bluetooth, микрофон, звук, яркость, устройства, звонок
// ============================================================================
public sealed class ControlsModule : ModuleBase
{
    public override string Id => "controls";
    public override string Glyph => "";
    public override string Name => "Управление";
    public override bool Ticking => AppHost.Calls.Active;

    int brightness = -1;
    bool brightnessBusy;
    long lastSetBright;
    float level;

    public override void Shown()
    {
        base.Shown();
        AppHost.Audio.Refresh(true);
        if (!brightnessBusy)
        {
            brightnessBusy = true;
            var mon = Host.Monitor?.Handle ?? IntPtr.Zero;
            Task.Run(() => AppHost.Quick.GetBrightness(mon)).ContinueWith(tk =>
            {
                AppHost.Dq.TryEnqueue(() => { brightness = tk.IsCompletedSuccessfully ? tk.Result : -1; brightnessBusy = false; Host.Kick(); });
            });
        }
    }

    void Tile(SKCanvas c, UiState ui, string id, SKRect r, string glyph, string title, string state, bool on, bool available, Action click)
    {
        var t = T;
        float k = ui.Anim("tile" + id, on ? 1 : 0, 14f);
        ui.Button(c, id, r, 16, Gfx.Mix(t.Card, Themes.Accent, k * 0.9f), Gfx.Mix(t.CardHover, Themes.Accent, k), rr =>
        {
            var fg = Gfx.Mix(t.Text, Themes.AccentText, k);
            float ia = available ? 1 : 0.4f;
            Gfx.Icon(c, glyph, R(rr.Left + 12, rr.Top + 10, 24, 24), 16, fg.WithAlpha((byte)(255 * ia)));
            Gfx.Text(c, title, R(rr.Left + 12, rr.Top + 36, rr.Width - 20, 18), 13, fg, true);
            Gfx.Text(c, state, R(rr.Left + 12, rr.Top + 54, rr.Width - 20, 14), 11, Gfx.Mix(t.Dim, Themes.AccentText.WithAlpha(200), k));
        }, available ? click : null);
    }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        var Q = AppHost.Quick;
        var A = AppHost.Audio;
        float gap = 8, tw = (a.Width - 3 * gap) / 4;

        Push(c, 0, R(a.Left, a.Top, a.Width, 76));
        Tile(c, ui, "wifi", R(a.Left, a.Top, tw, 76), "", "Wi-Fi", !Q.HasWifi ? "нет адаптера" : Q.WifiOn ? "включён" : "выключен", Q.WifiOn, Q.HasWifi, Q.ToggleWifi);
        Tile(c, ui, "bt", R(a.Left + tw + gap, a.Top, tw, 76), "", "Bluetooth", !Q.HasBluetooth ? "нет адаптера" : Q.BluetoothOn ? "включён" : "выключен", Q.BluetoothOn, Q.HasBluetooth, Q.ToggleBluetooth);
        bool mm = AppHost.MicMuted;
        Tile(c, ui, "micT", R(a.Left + 2 * (tw + gap), a.Top, tw, 76), mm ? "" : "", "Микрофон", mm ? "выключен везде" : "включён", !mm, true, AppHost.ToggleMic);
        Tile(c, ui, "snd", R(a.Left + 3 * (tw + gap), a.Top, tw, 76), A.Muted ? "" : "", "Звук", A.Muted ? "без звука" : (int)Math.Round(A.Volume * 100) + "%", !A.Muted, true, () => A.Muted = !A.Muted);
        Pop(c);

        // --- ползунки ---
        float sy = a.Top + 88;
        Push(c, 1, R(a.Left, sy, a.Width, 80));
        Gfx.Fill(c, R(a.Left, sy, a.Width, 80), 16, t.Card);
        Gfx.Icon(c, "", R(a.Left + 10, sy + 4, 28, 36), 15, t.Text);
        ui.Slider(c, "qvol", R(a.Left + 46, sy + 4, a.Width - 110, 36), A.Muted ? 0 : A.Volume, v => A.Volume = v);
        Gfx.Text(c, (int)Math.Round(A.Volume * 100) + "%", R(a.Right - 58, sy + 4, 48, 36), 12, t.Dim, false, Align.Center);
        Gfx.Icon(c, "", R(a.Left + 10, sy + 40, 28, 36), 15, brightness >= 0 ? t.Text : t.Dim);
        if (brightness >= 0)
        {
            ui.Slider(c, "qbr", R(a.Left + 46, sy + 40, a.Width - 110, 36), brightness / 100f, v =>
            {
                brightness = (int)Math.Round(v * 100);
                if (Environment.TickCount64 - lastSetBright < 120) return;
                lastSetBright = Environment.TickCount64;
                int val = brightness; var mon = Host.Monitor?.Handle ?? IntPtr.Zero;
                Task.Run(() => AppHost.Quick.SetBrightness(mon, val));
            });
            Gfx.Text(c, brightness + "%", R(a.Right - 58, sy + 40, 48, 36), 12, t.Dim, false, Align.Center);
        }
        else Gfx.Text(c, brightnessBusy ? "Яркость: проверяю…" : "Яркость этого монитора нельзя менять программно", R(a.Left + 46, sy + 40, a.Width - 60, 36), 12, t.Dim);
        Pop(c);

        // --- устройства вывода и звонок ---
        float by = sy + 92;
        var bottom = R(a.Left, by, a.Width, a.Bottom - by);
        Push(c, 2, bottom);
        var call = AppHost.Calls;
        float listW = call.Active ? a.Width * 0.55f : a.Width;
        Gfx.Text(c, "Вывод звука", R(a.Left + 4, by, 200, 18), 11, t.Dim);
        float dx = a.Left, dy = by + 22;
        foreach (var d in A.Outputs.Take(4))
        {
            bool sel = d.Id == A.DefaultOutId;
            float w = Math.Min(listW - (dx - a.Left), Math.Min(220, Gfx.Measure(d.Name, 12) + 44));
            if (w < 60) break;
            string id = d.Id;
            ui.Chip(c, "o" + d.Id.GetHashCode(), R(dx, dy, w, 28), d.Name, sel, () => A.SetDefaultOutput(id));
            dx += w + 6;
            if (dx > a.Left + listW - 60) { dx = a.Left; dy += 34; }
            if (dy > a.Bottom - 28) break;
        }
        if (call.Active)
        {
            var cr = R(a.Left + listW + 8, by, a.Width - listW - 8, Math.Max(30, a.Bottom - by - 2));
            var green = new SKColor(48, 209, 88);
            Gfx.Fill(c, cr, Math.Min(16, cr.Height / 2), new SKColor(48, 209, 88, 40));
            level = Math.Max(mm ? 0 : A.MicLevel(), level * 0.82f);
            string time = Fmt(DateTime.Now - call.Since);
            if (cr.Height >= 84)
            {
                // высокая карточка: заголовок, крупный таймер, уровень микрофона
                Gfx.Icon(c, "", R(cr.Left + 10, cr.Top + 8, 24, 24), 15, green);
                Gfx.Text(c, "Звонок · " + call.App, R(cr.Left + 40, cr.Top + 8, cr.Width - 50, 24), 13, t.Text, true);
                float tz = Math.Clamp(cr.Height - 62, 16, 26);
                Gfx.Text(c, time, R(cr.Left + 12, cr.Top + 34, cr.Width - 24, tz + 6), tz, green, true);
            }
            else
            {
                // низкая карточка: всё в одну строку, таймер справа
                float rowH = cr.Height - 14;
                float tmw = Gfx.Measure(time, 15, true) + 4;
                Gfx.Icon(c, "", R(cr.Left + 8, cr.Top + 4, 22, rowH), 14, green);
                Gfx.Text(c, call.App, R(cr.Left + 32, cr.Top + 4, cr.Width - 44 - tmw, rowH), 12.5f, t.Text, true);
                Gfx.Text(c, time, R(cr.Right - 10 - tmw, cr.Top + 4, tmw, rowH), 15, green, true, Align.Right);
            }
            var lv = R(cr.Left + 12, cr.Bottom - 10, cr.Width - 24, 4);
            Gfx.Fill(c, lv, 2, t.CardHover);
            Gfx.Fill(c, new SKRect(lv.Left, lv.Top, lv.Left + lv.Width * Math.Min(1, level * 1.6f), lv.Bottom), 2, green);
            busy = true;
        }
        Pop(c);
    }
}

// ============================================================================
// УВЕДОМЛЕНИЯ: журнал событий MyNotch и (если Windows разрешит) уведомлений системы
// ============================================================================
public sealed class AlertsModule : ModuleBase
{
    public override string Id => "alerts";
    public override string Glyph => "";
    public override string Name => "Уведомления";
    float scroll;

    public override bool Wheel(int d) { scroll = Math.Max(0, scroll - Math.Sign(d) * 40); return true; }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        var center = AppHost.Alerts;
        Push(c, 0, R(a.Left, a.Top, a.Width, 30));
        Gfx.Text(c, center.ToastStatus, R(a.Left, a.Top, a.Width - 100, 30), 11, t.Dim);
        if (center.Items.Count > 0)
            ui.Button(c, "clearAlerts", R(a.Right - 92, a.Top + 1, 92, 28), 14, t.Card, t.CardHover, r => Gfx.Text(c, "Очистить", r, 12, t.Text, false, Align.Center), () => center.Items.Clear());
        Pop(c);

        var list = R(a.Left, a.Top + 38, a.Width, a.Height - 38);
        c.Save(); c.ClipRect(list);
        if (center.Items.Count == 0)
        {
            Gfx.Icon(c, "", R(list.Left, list.Top + 40, list.Width, 40), 28, t.Dim);
            Gfx.Text(c, "Новых уведомлений нет", R(list.Left, list.Top + 84, list.Width, 22), 13, t.Dim, false, Align.Center);
        }
        float y = list.Top - scroll;
        int i = 0;
        foreach (var it in center.Items.ToList())
        {
            float h = string.IsNullOrEmpty(it.Text) ? 44 : 60;
            var r = R(list.Left, y, list.Width, h);
            y += h + 6;
            if (r.Bottom < list.Top || r.Top > list.Bottom) { i++; continue; }
            Push(c, 1 + Math.Min(i, 8), r);
            string id = "al" + it.GetHashCode();
            float hv = ui.Hov(id);
            Gfx.Fill(c, r, 14, Gfx.Mix(t.Card, t.CardHover, hv));
            Gfx.Circle(c, r.Left + 24, r.Top + 22, 15, t.CardHover);
            Gfx.Icon(c, it.Glyph, R(r.Left + 9, r.Top + 7, 30, 30), 14, Themes.Accent);
            string title = string.IsNullOrEmpty(it.App) || it.App == it.Title ? it.Title : it.App + " · " + it.Title;
            Gfx.Text(c, title, R(r.Left + 48, r.Top + 6, r.Width - 120, 20), 13, t.Text, true);
            Gfx.Text(c, When(it.Time), R(r.Right - 84, r.Top + 6, 72, 20), 11, t.Dim, false, Align.Right);
            if (!string.IsNullOrEmpty(it.Text)) Gfx.Text(c, it.Text, R(r.Left + 48, r.Top + 28, r.Width - 60, 22), 12, t.Dim);
            var item = it;
            ui.Add(r, id, null, () => center.Items.Remove(item));
            Pop(c);
            i++;
        }
        float total = center.Items.Sum(it => (string.IsNullOrEmpty(it.Text) ? 44 : 60) + 6f);
        scroll = Math.Clamp(scroll, 0, Math.Max(0, total - list.Height));
        c.Restore();
    }
}


// ============================================================================
// СИСТЕМА: очистка памяти и диска
// ============================================================================
public sealed class SystemModule : ModuleBase
{
    public override string Id => "system";
    public override string Glyph => "\uE945";
    public override string Name => "Система";
    public override bool Ticking => true;

    public SystemModule() { Cleaner.Changed += () => Host?.Kick(); }

    public override void Shown()
    {
        base.Shown();
        Cleaner.RefreshTop();
        if (Cleaner.DiskBytes < 0) Cleaner.Scan();
    }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        Cleaner.RefreshTop();
        var (used, total, free, load) = Cleaner.Memory();
        float x = a.Left, y = a.Top, w = a.Width;
        float lw = w * 0.47f, rx = x + lw + 16, rw = w - lw - 16;
        var green = new SKColor(48, 209, 88);
        var orange = new SKColor(255, 159, 10);

        // --- память: кольцо и цифры ---
        Push(c, 0, R(x, y, lw, 82));
        float rcx = x + 38, rcy = y + 38;
        var ringCol = load >= 85 ? new SKColor(255, 69, 58) : load >= 70 ? orange : green;
        Gfx.Ring(c, rcx, rcy, 32, 7, load / 100f, t.Card, ringCol);
        Gfx.Text(c, load + "%", R(rcx - 30, rcy - 14, 60, 18), 15, t.Text, true, Align.Center);
        Gfx.Text(c, "RAM", R(rcx - 30, rcy + 4, 60, 14), 10, t.Dim, false, Align.Center);
        float tx = x + 88;
        Gfx.Text(c, "Память", R(tx, y + 4, lw - 88, 20), 14, t.Text, true);
        Gfx.Text(c, $"{used:0.00} ГБ / {total:0.0} ГБ", R(tx, y + 24, lw - 88, 18), 12, t.Dim);
        Gfx.Text(c, $"{free:0.00} ГБ свободно", R(tx, y + 42, lw - 88, 18), 12, green);
        if (Cleaner.LastFreed >= 0) Gfx.Text(c, "Освобождено " + Cleaner.Size(Cleaner.LastFreed), R(tx, y + 60, lw - 88, 18), 12, green.WithAlpha(200));
        Pop(c);

        // --- кнопки очистки и «держать свободной» ---
        float by = y + 88;
        Push(c, 1, R(x, by, lw, 80));
        bool busy = Cleaner.Busy;
        ui.Button(c, "cleanram", R(x, by, lw * 0.56f, 36), 12, Themes.Accent.WithAlpha(busy ? (byte)90 : (byte)200), Themes.Accent, r =>
            Gfx.Text(c, busy ? "Очищаю…" : "Очистить RAM", r, 13, SKColors.White, true, Align.Center), () => Cleaner.CleanRam(false));
        ui.Button(c, "deep", R(x + lw * 0.56f + 8, by, lw * 0.44f - 8, 36), 12, t.Card, t.CardHover, r =>
        {
            Gfx.Icon(c, "\uEA18", R(r.Left + 10, r.Top, 18, r.Height), 13, t.Text);
            Gfx.Text(c, "Глубоко", R(r.Left + 30, r.Top, r.Width - 34, r.Height), 13, t.Text, true);
        }, () => Cleaner.CleanRam(true));
        var kr = R(x, by + 44, lw, 34);
        Gfx.Fill(c, kr, 12, t.Card);
        Gfx.Text(c, "Держать RAM свободной", R(kr.Left + 12, kr.Top, kr.Width - 70, kr.Height), 12, t.Text);
        ui.Toggle(c, "keeplow", R(kr.Right - 52, kr.Top + 7, 42, 20), Store.S.KeepRamLow, () => { Store.S.KeepRamLow = !Store.S.KeepRamLow; Store.SaveSoon(); });
        Pop(c);

        // --- больше всего памяти ---
        Push(c, 2, R(rx, y, rw, 168));
        Gfx.Text(c, "БОЛЬШЕ ВСЕГО ПАМЯТИ", R(rx, y, rw - 70, 18), 11, t.Dim, true);
        Gfx.Text(c, "безопасно", R(rx + rw - 80, y, 80, 18), 11, t.Dim, false, Align.Right);
        var top = Cleaner.Top;
        for (int i = 0; i < 3; i++)
        {
            var row = R(rx, y + 24 + i * 46, rw, 40);
            Gfx.Fill(c, row, 12, t.Card);
            if (i >= top.Count) continue;
            var app = top[i];
            Gfx.Text(c, app.Count > 1 ? $"{app.Name} ({app.Count})" : app.Name, R(row.Left + 12, row.Top + 3, row.Width - 80, 20), 13, t.Text, true);
            Gfx.Text(c, Cleaner.Size(app.Bytes), R(row.Left + 12, row.Top + 20, row.Width - 80, 16), 11, t.Dim);
            var am = app;
            ui.Button(c, "trim" + i, R(row.Right - 62, row.Top + 7, 54, 26), 9, t.CardHover, t.Text.WithAlpha(40), r =>
                Gfx.Text(c, "Сжать", r, 11, t.Text, true, Align.Center), () => Cleaner.TrimApp(am));
        }
        Pop(c);

        // --- оптимизатор диска ---
        float dy = y + 176;
        if (a.Bottom - dy >= 50)
        {
            Push(c, 3, R(x, dy, w, a.Bottom - dy));
            var card = R(x, dy, w, Math.Min(66, a.Bottom - dy));
            Gfx.Fill(c, card, 14, t.Card);
            Gfx.Text(c, $"Оптимизатор диска · {Cleaner.FreeDiskGb():0.00} ГБ свободно", R(card.Left + 14, card.Top + 6, card.Width - 200, 18), 12, t.Text, true);
            string info = Cleaner.DiskBusy ? "Считаю…" : Cleaner.DiskBytes < 0 ? "Нажмите «Найти»" : $"{Cleaner.Size(Cleaner.DiskBytes)} можно освободить ({Cleaner.DiskFiles} файлов)";
            Gfx.Text(c, info, R(card.Left + 14, card.Top + 24, card.Width - 200, 18), 12, orange);
            if (card.Height >= 60) Gfx.Text(c, "Временные файлы, отчёты о сбоях, кэш шейдеров (старше суток)", R(card.Left + 14, card.Top + 42, card.Width - 200, 16), 10, t.Dim);
            ui.Button(c, "scan", R(card.Right - 186, card.MidY - 17, 76, 34), 11, t.CardHover, t.Text.WithAlpha(40), r => Gfx.Text(c, "Найти", r, 12, t.Text, true, Align.Center), Cleaner.Scan);
            ui.Button(c, "cleandisk", R(card.Right - 104, card.MidY - 17, 94, 34), 11, green.WithAlpha(210), green, r => Gfx.Text(c, "Очистить", r, 12, SKColors.Black, true, Align.Center), Cleaner.CleanDisk);
            Pop(c);
        }
    }
}
