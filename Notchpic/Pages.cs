using System.Diagnostics;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Страницы настроек: шапка, боковое меню с поиском, прокручиваемое содержимое.</summary>
public sealed partial class MainWindow
{
    record NavItem(string Id, string Glyph, string Name);
    static readonly NavItem[] Nav =
    {
        new("general", "", "Общие"),
        new("look", "", "Внешний вид"),
        new("island", "", "Вырез и островок"),
        new("alerts", "", "Уведомления и звонки"),
        new("dock", "", "Панель задач"),
        new("widgets", "", "Виджеты"),
        new("launch", "\uE721", "Быстрый запуск"),
        new("jarvis", "\uE99A", "Джарвис"),
        new("snap", "\uE8A9", "Лёгкая привязка окон"),
        new("wallpaper", "\uE91B", "Обои"),
        new("stream", "\uE714", "Стриминг"),
        new("games", "\uE7FC", "Игры"),
        new("agents", "\uE99A", "ИИ-агенты"),
        new("phone", "\uE8EA", "Телефон"),
        new("system", "", "Система"),
        new("keys", "", "Горячие клавиши"),
        new("access", "\uE776", "Доступность"),
        new("characters", "", "Персонажи"),
        new("diag", "", "Диагностика"),
        new("about", "", "О программе"),
    };

    static AppSettings S => Store.S;
    string page = "look";
    readonly TextField search = new() { Placeholder = "Поиск настроек" };
    readonly TextField city = new() { Placeholder = "Город" };
    readonly TextField exclField = new() { Placeholder = "Название программы, например Discord" };
    readonly TextField cdTitle = new() { Placeholder = "Название события" };
    readonly TextField cdDate = new() { Placeholder = "дд.мм.гггг чч:мм" };
    float scrollY, scrollTarget, contentH;
    bool ScrollMoving => Math.Abs(scrollY - scrollTarget) > 0.3f;
    readonly Spring previewT = new(0);
    bool previewOpen = true;
    bool running;
    long runningAt;

    static SKRect View => new(M + SideW + 1, M + TitleH, WD - M, HD - M);

    void InitPages()
    {
        city.Text = S.City ?? "";
        cdTitle.Text = S.CountdownTitle ?? "";
        cdDate.Text = S.CountdownDate.ToString("dd.MM.yyyy HH:mm");
        exclField.Submit = AddExcluded;
        cdTitle.Submit = SaveCountdown; cdDate.Submit = SaveCountdown;
        search.Changed = () => { scrollTarget = scrollY = 0; Invalidate(); };
        city.Submit = SaveCity;
        running = Bridge.Running();
    }

    void SaveCity()
    {
        S.City = city.Text.Trim(); S.HasCoords = false;
        Changed();
        Bridge.Send(Bridge.RefreshWeather);
    }

    void StepScroll(float dt)
    {
        float max = Math.Max(0, contentH - View.Height + 24);
        scrollTarget = Math.Clamp(scrollTarget, 0, max);
        scrollY = Ease.To(scrollY, scrollTarget, 18f, dt);
        if (Math.Abs(scrollY - scrollTarget) < 0.3f) scrollY = scrollTarget;
        if (previewT.Step(dt, 1f)) ui.Busy = true;
    }

    void Wheel(int delta)
    {
        if (dropId != null) { dropId = null; }
        if (mx > View.Left) { scrollTarget -= delta * 0.7f; Invalidate(); }
    }

    void Go(string id) { page = id; scrollTarget = scrollY = 0; dropId = null; BlurField(); search.Text = ""; search.Caret = 0; Invalidate(); }

    // ======================= Каркас окна =======================
    void Paint(SKCanvas c, float dt)
    {
        if (welcome) { PaintWelcome(c, dt); return; }
        if (Environment.TickCount64 - runningAt > 2000) { runningAt = Environment.TickCount64; running = Bridge.Running(); }
        var card = new SKRect(M, M, WD - M, HD - M);
        using (var p = new SKPath())
        {
            p.AddRoundRect(new SKRoundRect(card, 14, 14));
            Gfx.Shadow(c, p, new SKColor(0, 0, 0, 150), 12, 4);
            Gfx.Path(c, p, Bg);
        }
        Gfx.Stroke(c, card, 14, Line, 1);

        // --- содержимое страницы ---
        var view = View;
        c.Save();
        c.ClipRect(view);
        query = search.Text.Trim().Length > 0 ? search.Text.Trim() : null;
        py = 0; pc = c;
        if (query == null) RunPage(page, false);
        else
        {
            foreach (var n in Nav)
            {
                dry = true; matches = 0; float save = py;
                RunPage(n.Id, true);
                py = save; dry = false;
                if (matches == 0) continue;
                if (Visible(py, 40)) { Gfx.Text(c, n.Name.ToUpperInvariant(), R2(py + 8, 22), 11, Faint, true); }
                py += 38;
                RunPage(n.Id, true);
                py += 12;
            }
            if (py < 10) Gfx.Text(c, "Ничего не найдено", R2(20, 30), 14, Dim);
        }
        contentH = py + 40;
        c.Restore();
        // полоса прокрутки
        if (contentH > view.Height)
        {
            float vh = view.Height - 20, th = Math.Max(30, vh * view.Height / contentH);
            float ty = view.Top + 10 + (vh - th) * (scrollY / Math.Max(1, contentH - view.Height + 24));
            Gfx.Fill(c, new SKRect(view.Right - 7, ty, view.Right - 4, ty + th), 1.5f, new SKColor(255, 255, 255, 40));
        }

        // --- шапка ---
        Gfx.Line(c, M, M + TitleH, WD - M, M + TitleH, Line);
        Gfx.Fill(c, new SKRect(M + 18, M + 16, M + 38, M + 36), 6, new SKColor(110, 92, 255));
        Gfx.Fill(c, new SKRect(M + 21, M + 22, M + 35, M + 27), 2.5f, new SKColor(10, 10, 14));
        Gfx.Text(c, "Floe Studio", new SKRect(M + 48, M, M + 200, M + TitleH), 15, Txt, true);
        string ver = Bridge.MyNotchVersion();
        // версия — сразу после названия, с отступом по реальной ширине шрифта (иначе «Floe Studio» налезал на «Floe 4.x»)
        float vx = M + 48 + Gfx.Measure("Floe Studio", 15, true) + 10;
        Gfx.Text(c, "Floe " + (ver.Length > 0 ? ver : "—"), new SKRect(vx, M, vx + 190, M + TitleH), 11.5f, Faint);
        var closeR = new SKRect(WD - M - 46, M + 10, WD - M - 14, M + 42);
        float ch = ui.Hov("close");
        if (ch > 0.01f) Gfx.Fill(c, closeR, 8, new SKColor(232, 17, 35, (byte)(220 * ch)));
        Gfx.Icon(c, "", closeR, 12, ch > 0.5f ? SKColors.White : Dim);
        ui.Add(closeR, "close", Close);
        var minR = new SKRect(WD - M - 84, M + 10, WD - M - 52, M + 42);
        float mh = ui.Hov("min");
        if (mh > 0.01f) Gfx.Fill(c, minR, 8, CardHi.WithAlpha((byte)(255 * mh)));
        Gfx.Icon(c, "", minR, 11, Dim);
        ui.Add(minR, "min", Minimize);

        // --- боковое меню ---
        Gfx.Line(c, M + SideW, M + TitleH, M + SideW, HD - M, Line);
        Field(c, "search", new SKRect(M + 14, M + TitleH + 14, M + SideW - 14, M + TitleH + 48), search, "");
        float ny = M + TitleH + 58;
        foreach (var n in Nav)
        {
            var r = new SKRect(M + 10, ny, M + SideW - 10, ny + 25);
            bool sel = query == null && page == n.Id;
            float hv = ui.Hov("nav:" + n.Id);
            if (sel || hv > 0.01f) Gfx.Fill(c, r, 9, sel ? new SKColor(30, 30, 34) : new SKColor(255, 255, 255, (byte)(10 * hv)));
            Gfx.Icon(c, n.Glyph, new SKRect(r.Left + 10, r.Top, r.Left + 30, r.Bottom), 13, sel ? Txt : Dim);
            Gfx.Text(c, n.Name, new SKRect(r.Left + 40, r.Top, r.Right - 20, r.Bottom), 12, sel ? Txt : new SKColor(200, 200, 206), sel);
            if (sel) Gfx.Fill(c, new SKRect(r.Right - 14, r.MidY - 2.5f, r.Right - 9, r.MidY + 2.5f), 1, Txt);
            string id = n.Id;
            ui.Add(r, "nav:" + n.Id, () => Go(id));
            ny += 27f;
        }
        // состояние MyNotch
        var st = new SKRect(M + 14, HD - M - 56, M + SideW - 14, HD - M - 18);
        if (running)
        {
            Gfx.Fill(c, st, 19, new SKColor(22, 40, 28));
            Gfx.Circle(c, st.Left + 18, st.MidY, 4, Green);
            Gfx.Text(c, "Floe работает", new SKRect(st.Left + 30, st.Top, st.Right - 8, st.Bottom), 12, new SKColor(160, 230, 180), true);
        }
        else Button(c, "startmn", st, "Запустить Floe", () => { Bridge.Start(); runningAt = 0; }, true, "");

        DrawDropdownOverlay(c);
    }

    // ======================= Построитель страниц =======================
    SKCanvas pc;
    float py;
    bool dry;
    string query;
    int matches;

    float X0 => View.Left + 34;
    float CW => View.Width - 68;
    float Top(float y) => View.Top + 18 + y - scrollY;
    bool Visible(float y, float h) => Top(y) + h > View.Top - 4 && Top(y) < View.Bottom + 4;
    SKRect R2(float y, float h) => new(X0, Top(y), X0 + CW, Top(y) + h);

    bool Match(params string[] texts)
    {
        if (query == null) return true;
        foreach (var t in texts) if (t != null && (t.Contains(query, StringComparison.OrdinalIgnoreCase) || L.T(t).Contains(query, StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    }

    void Header(string title)
    {
        if (query != null) return;
        if (!dry && Visible(py, 66))
        {
            Gfx.Text(pc, "НАСТРОЙКИ", R2(py, 16), 10.5f, Faint, true);
            Gfx.Text(pc, title, R2(py + 18, 34), 24, Txt, true);
        }
        py += 70;
    }

    void Group(string label)
    {
        if (query != null) return;
        if (!dry && Visible(py, 34))
        {
            Gfx.Text(pc, label.ToUpperInvariant(), R2(py + 10, 16), 10.5f, Faint, true);
            var r = R2(py + 32, 1);
            Gfx.Line(pc, r.Left, r.Top, r.Right, r.Top, Line);
        }
        py += 36;
    }

    void Note(string text)
    {
        if (query != null) return;
        var lines = Wrap(text, CW, 11.5f);
        float h = lines.Count * 16 + 14;
        if (!dry && Visible(py, h))
            for (int i = 0; i < lines.Count; i++) Gfx.Text(pc, lines[i], R2(py + 6 + i * 16, 16), 11.5f, Dim);
        py += h;
    }

    /// <summary>Строка настройки: название и описание слева, элемент управления справа.</summary>
    void Row(string title, string desc, float ctlW, float ctlH, Action<SKRect> control)
    {
        if (!Match(title, desc)) return;
        matches++;
        float textW = CW - ctlW - 40;
        var lines = string.IsNullOrEmpty(desc) ? new List<string>() : Wrap(desc, textW, 11.5f);
        float textH = 20 + lines.Count * 16;
        float h = Math.Max(ctlH, textH) + 26;
        if (!dry && Visible(py, h))
        {
            float ty = py + (h - textH) / 2;
            Gfx.Text(pc, title, new SKRect(X0, Top(ty), X0 + textW, Top(ty) + 20), 13, Txt, true);
            for (int i = 0; i < lines.Count; i++)
                Gfx.Text(pc, lines[i], new SKRect(X0, Top(ty + 20 + i * 16), X0 + textW, Top(ty + 20 + i * 16) + 16), 11.5f, Dim);
            var cr = new SKRect(X0 + CW - ctlW, Top(py + (h - ctlH) / 2), X0 + CW, Top(py + (h - ctlH) / 2) + ctlH);
            control(cr);
            Gfx.Line(pc, X0, Top(py + h), X0 + CW, Top(py + h), new SKColor(255, 255, 255, 10));
        }
        py += h;
    }

    /// <summary>Свободный блок заданной высоты (превью, сетки тем и т. п.).</summary>
    void Block(float h, string keywords, Action<SKRect> draw)
    {
        if (!Match(keywords)) return;
        matches++;
        if (!dry && Visible(py, h)) draw(R2(py, h));
        py += h;
    }

    static List<string> Wrap(string text, float width, float size)
    {
        var res = new List<string>();
        if (string.IsNullOrEmpty(text)) return res;
        text = L.T(text);
        string line = "";
        foreach (var w in text.Split(' '))
        {
            string t = line.Length == 0 ? w : line + " " + w;
            if (Gfx.Measure(t, size) > width && line.Length > 0) { res.Add(line); line = w; }
            else line = t;
        }
        if (line.Length > 0) res.Add(line);
        return res;
    }

    // удобные обёртки для строк
    void RowToggle(string id, string title, string desc, bool on, Action<bool> set) =>
        Row(title, desc, 48, 26, r => Toggle(pc, id, r, on, v => { set(v); Changed(); }));

    void RowSlider(string id, string title, string desc, float v, float min, float max, float step, Func<float, string> fmt, Action<float> set) =>
        Row(title, desc, 300, 26, r => Slider(pc, id, r, v, min, max, step, fmt, set));

    void RowSeg(string id, string title, string desc, string[] items, int sel, Action<int> set, float w = 0) =>
        Row(title, desc, w > 0 ? w : Math.Min(CW * 0.55f, items.Length * 104), 34, r => Segmented(pc, id, r, items, sel, set));

    void RowDrop(string id, string title, string desc, string[] items, int sel, Action<int> set, float w = 260) =>
        Row(title, desc, w, 34, r => Dropdown(pc, id, r, items, sel, set));

    void RowKey(string id, string title, HotKey k, Action<HotKey> set) =>
        Row(title, null, 190, 32, r => KeyChip(pc, id, r, k, set));

    void RunPage(string id, bool searching)
    {
        switch (id)
        {
            case "general": PageGeneral(); break;
            case "look": PageLook(); break;
            case "island": PageIsland(); break;
            case "alerts": PageAlerts(); break;
            case "dock": PageDock(); break;
            case "widgets": PageWidgets(); break;
            case "system": PageSystem(); break;
            case "keys": PageKeys(); break;
            case "about": PageAbout(); break;
            case "diag": PageDiag(); break;
            case "characters": PageCharacters(); break;
            case "access": PageAccess(); break;
            case "launch": PageLauncher(); break;
            case "snap": PageSnap(); break;
            case "jarvis": PageJarvis(); break;
            case "wallpaper": PageWallpaper(); break;
            case "stream": PageStream(); break;
            case "games": PageGames(); break;
            case "agents": PageAgents(); break;
            case "phone": PagePhone(); break;
        }
    }
}
