using System.Diagnostics;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

public sealed partial class MainWindow
{
    static readonly string[] Accents = { "#0A84FF", "#30D158", "#FF9F0A", "#FF375F", "#BF5AF2", "#64D2FF", "#FFD60A", "#FFFFFF" };
    static readonly string[] Fonts = { "Geist", "Inter", "Roboto", "Noto Sans", "Manrope", "Nunito", "Segoe UI Variable Text", "Segoe UI", "Bahnschrift", "Consolas" };
    static bool Bundled(string f) => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", f.Replace(" ", "") + "-Regular.ttf"));
    static readonly (string name, string zone)[] Zones =
    {
        ("Москва", "Europe/Moscow"), ("Рим", "Europe/Rome"), ("Лондон", "Europe/London"), ("Берлин", "Europe/Berlin"), ("Париж", "Europe/Paris"),
        ("Стамбул", "Europe/Istanbul"), ("Дубай", "Asia/Dubai"), ("Ташкент", "Asia/Tashkent"), ("Алматы", "Asia/Almaty"), ("Сеул", "Asia/Seoul"),
        ("Токио", "Asia/Tokyo"), ("Пекин", "Asia/Shanghai"), ("Нью-Йорк", "America/New_York"), ("Лос-Анджелес", "America/Los_Angeles")
    };
    static readonly Dictionary<string, (string name, string desc)> Modules = new()
    {
        ["music"] = ("Сейчас играет", "Обложка, волнистая полоска, тексты песен, колонки"),
        ["widgets"] = ("Виджеты", "Погода и Амирсой, часы мира, таймер, календарь, дела"),
        ["weather"] = ("Погода", "Сейчас, по часам и на неделю, ветер, давление, солнце, осадки, УФ"),
        ["launcher"] = ("Быстрый запуск", "Программы, команды, калькулятор, поиск"),
        ["chat"] = ("ИИ-чат", "Вопросы и файлы: картинки, PDF, Word, Excel, PowerPoint"),
        ["clipboard"] = ("Буфер обмена", "История, ссылки, картинки, закреплённые"),
        ["shelf"] = ("Полка файлов", "Перетаскивание файлов в обе стороны"),
        ["controls"] = ("Управление", "Звук, яркость, Wi-Fi, Bluetooth, микрофон"),
        ["system"] = ("Система", "Очистка памяти и диска, тяжёлые программы"),
        ["alerts"] = ("Уведомления", "Журнал событий островка"),
        ["agents"] = ("ИИ-агенты", "Claude Code, Codex и другие: кто работает и кто закончил"),
    };
    static string[] installedFonts;

    static string Px(float v) => Math.Round(v) + " px";
    static string Pct(float v) => Math.Round(v) + "%";
    static string Ms(float v) => Math.Round(v) + " мс";

    // ---------------- Общие ----------------
    void PageGeneral()
    {
        Header("Общие");
        Group("Язык");
        RowSeg("lang", "Язык", "Язык интерфейса Floe и Floe Studio. «Системный» — как в Windows.", L.Names, Math.Max(0, Array.IndexOf(L.Codes, S.Language)), i => S.Language = L.Codes[i], Math.Min(CW * 0.6f, 420));
        Group("Запуск");
        RowToggle("autostart", "Запускать вместе с Windows", "Floe стартует при входе в систему. Floe Studio при этом не запускается — его открывают только когда нужно что-то поменять.", Store.Autostart, v => Store.Autostart = v);
        RowToggle("watchdog", "Сторож восстановления", "Если Floe закроется с ошибкой, сторож вернёт панель задач Windows и перезапустит программу (не чаще 3 раз за 10 минут).", S.Watchdog, v => S.Watchdog = v);
        RowToggle("autoupdgh", "Обновляться автоматически", "При запуске Floe и раз в 6 часов проверяет релизы на GitHub; новая версия ставится сама и Floe перезапускается. Настройки сохраняются", S.AutoUpdateGitHub, v => S.AutoUpdateGitHub = v);
        Row("Проверить обновления", "Сейчас: Floe " + (Bridge.MyNotchVersion() is { Length: > 0 } vv ? vv : "—"), 170, 34, r => Button(pc, "chkupd", r, "Проверить", () => Bridge.Send(Bridge.CheckUpdate), false, "\uE895"));
        Row("Знакомство с островком", "Подсказки прямо на островке: что он умеет и куда нажимать", 200, 34, r => Button(pc, "tour", r, "Показать", () => Bridge.Send(Bridge.Tour), false, "\uE897"));
        Row("Приветствие", "Короткая настройка в несколько шагов, как при первом запуске", 200, 34, r => Button(pc, "welcome", r, "Запустить снова", () => { welcome = true; wstep = 0; Invalidate(); }));
        Group("Экономия");
        RowToggle("sleep", "Засыпать в играх и полноэкранном видео", "Островок и панель исчезают, опросы останавливаются, приоритет — самый низкий. Развёрнутые окна, Alt+Tab и «Ножницы» сном не считаются.", S.SleepInFullscreen, v => S.SleepInFullscreen = v);
        Group("Floe");
        Row("Программа", running ? "Floe сейчас работает" : "Floe не запущен", 330, 36, r =>
        {
            float bw = (r.Width - 8) / 2;
            if (running)
            {
                Button(pc, "restart", new SKRect(r.Left, r.Top, r.Left + bw, r.Bottom), "Перезапустить", () => { Bridge.Send(Bridge.Exit); Task.Delay(1500).ContinueWith(_ => Bridge.Start()); }, false, "");
                Button(pc, "quit", new SKRect(r.Left + bw + 8, r.Top, r.Right, r.Bottom), "Выйти из Floe", () => Bridge.Send(Bridge.Exit));
            }
            else Button(pc, "start2", r, "Запустить Floe", Bridge.Start, true, "");
        });
    }

    // ---------------- Внешний вид ----------------
    void PageLook()
    {
        Block(186, "превью внешний вид", DrawPreview);
        py += 8;
        Header("Внешний вид");
        Group("Форма");
        RowSeg("shape", "Форма", "Капсула парит с отступом от края; вырез приклеен к верхнему краю и имеет вогнутые «ушки».", new[] { "Островок", "Вырез" }, S.Pill ? 0 : 1, i => S.Pill = i == 0, 260);
        RowSlider("scale", "Размер островка", "Весь островок целиком — и в покое, и открытый", S.IslandScalePct, 80, 130, 5, Pct, v => S.IslandScalePct = (int)v);
        RowSlider("rw", "Ширина в покое", null, (float)S.RestW, 110, 320, 2, Px, v => S.RestW = v);
        RowSlider("rh", "Высота в покое", null, (float)S.RestH, 24, 44, 1, Px, v => S.RestH = v);
        RowSlider("ew", "Ширина открытого островка", "Только ширина; высота настраивается отдельно", S.ExpandedWidthPct, 80, 110, 5, Pct, v => S.ExpandedWidthPct = (int)v);
        RowSlider("eh", "Высота открытого островка", "Уменьшается только снизу, вкладки подстраиваются", S.ExpandedHeight, 250, 400, 10, Px, v => S.ExpandedHeight = (int)v);
        RowSlider("idle", "Видимость в покое", "0% — островок спрятан и появляется, когда подводите курсор к центру верхнего края", S.IdleWidthPercent, 0, 100, 5, Pct, v => S.IdleWidthPercent = (int)v);
        RowSlider("top", "Отступ сверху", "Только для формы «Островок»", (float)S.TopOffset, 2, 20, 1, Px, v => S.TopOffset = v);

        Group("Полоса музыки");
        Block(64, "полоса музыки прогресс волна линия точки столбики", DrawProgressPreview);
        Block(((ProgressBar.Names.Length + 2) / 3) * 58, "стиль полосы волна линия точки столбики комета сердечки неон пульс звёзды бит", DrawProgressStyles);
        RowSeg("pcolor", "Цвет", null, new[] { "Белый", "Акцент", "Обложка" }, S.ProgressColor, i => S.ProgressColor = i, 330);
        RowToggle("pbeat", "Под бит", "Полоса двигается в такт тому, что играет: громче музыка — выше волна, на ударах — всплески", S.BeatSync, v => S.BeatSync = v);
        RowSlider("pthick", "Толщина", null, S.ProgressThickness, 2, 6, 0.5f, v => v.ToString("0.#") + " px", v => S.ProgressThickness = v);

        Group("Тема");
        Block(((Themes.Ids.Length + 3) / 4) * 78, "тема obsidian чёрный графит стекло белый лаванда роза обложка", DrawThemes);
        RowSlider("tint", "Тонировка стекла", "Для «Жидкого стекла»: меньше — прозрачнее", (float)S.GlassOpacity * 100, 20, 100, 1, Pct, v => S.GlassOpacity = v / 100.0);
        RowToggle("blur", "Размытие фона", "Для «Жидкого стекла»: фон под островком и панелью размывает сама Windows. Нужны включённые «Эффекты прозрачности» в Параметрах.", S.GlassBlur, v => S.GlassBlur = v);

        Group("Цвет и шрифт");
        Row("Акцентный цвет", "«Тема» — цвет обложки, пастели темы или акцентный цвет Windows", Accents.Length * 30 + 74, 28, DrawAccents);
        installedFonts ??= Fonts.Where(f => Bundled(f) || SKFontManager.Default.MatchFamily(f) is SKTypeface tf && string.Equals(tf.FamilyName, f, StringComparison.OrdinalIgnoreCase)).DefaultIfEmpty("Segoe UI").ToArray();
        Block(48 + (installedFonts.Length + 3) / 4 * 40, "шрифт", DrawFonts);
        RowSlider("font", "Размер шрифта", "Весь текст на островке и панели", S.FontScalePct, 80, 120, 5, Pct, v => S.FontScalePct = (int)v);

        Group("Монитор");
        var mons = Monitors.All();
        var names = new List<string> { "Основной", "Где курсор" };
        foreach (var m in mons) names.Add($"Монитор {m.Index + 1}{(m.Primary ? " (осн.)" : "")}");
        int sel = S.Monitor == -1 ? 0 : S.Monitor == -2 ? 1 : S.Monitor + 2;
        if (names.Count <= 4) RowSeg("mon", "Где показывать островок", "Нижняя панель всегда на выбранном или основном мониторе", names.ToArray(), sel, i => S.Monitor = i == 0 ? -1 : i == 1 ? -2 : i - 2, names.Count * 110);
        else RowDrop("mon", "Где показывать островок", null, names.ToArray(), sel, i => S.Monitor = i == 0 ? -1 : i == 1 ? -2 : i - 2);
    }

    void DrawPreview(SKRect r)
    {
        var c = pc;
        using (var bg = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Right, r.Bottom),
            new[] { new SKColor(48, 56, 140), new SKColor(96, 44, 140), new SKColor(150, 50, 110) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { IsAntialias = true, Shader = bg })
            c.DrawRoundRect(new SKRoundRect(r, 16, 16), p);

        previewT.Target = previewOpen ? 1 : 0;
        float t = Ease.Clamp01(previewT.X);
        var tok = Themes.Current;
        float w = Ease.Lerp((float)S.RestW * 0.95f, 400, t), h = Ease.Lerp((float)S.RestH, 118, t);
        float top = r.Top + (S.Pill ? 14 : 0);
        var isl = new SKRect(r.MidX - w / 2, top, r.MidX + w / 2, top + h);
        float rad = Ease.Lerp(h / 2, 24, t);
        using (var path = new SKPath())
        {
            if (S.Pill) path.AddRoundRect(new SKRoundRect(isl, rad, rad));
            else
            {
                // вырез: верх прямой (у края карточки), низ скруглён
                path.AddRoundRect(new SKRoundRect(new SKRect(isl.Left, isl.Top - rad, isl.Right, isl.Bottom), rad, rad));
            }
            c.Save();
            c.ClipRoundRect(new SKRoundRect(r, 16, 16), SKClipOperation.Intersect, true);
            Gfx.Shadow(c, path, new SKColor(0, 0, 0, 120), 10, 4);
            var fill = tok.Glass ? new SKColor(255, 255, 255, 40) : tok.Bg.WithAlpha((byte)Math.Max(220, (int)tok.Bg.Alpha));
            Gfx.Path(c, path, fill);
            using (var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = tok.Glass ? new SKColor(255, 255, 255, 120) : tok.Border })
                c.DrawPath(path, sp);
            c.ClipPath(path, SKClipOperation.Intersect, true);

            // свёрнутый вид: обложка и эквалайзер
            float ca = 1 - Ease.Clamp01(t * 2.2f);
            if (ca > 0.01f)
            {
                Gfx.Alpha = ca;
                float s = isl.Height - 10;
                DrawCover(c, new SKRect(isl.Left + 6, isl.Top + 5, isl.Left + 6 + s, isl.Top + 5 + s), 6);
                Gfx.Text(c, "Название трека — Исполнитель", new SKRect(isl.Left + 14 + s, isl.Top, isl.Right - 34, isl.Bottom), 11, tok.Text, false, Align.Center);
                for (int i = 0; i < 4; i++)
                {
                    float bh = 5 + 7 * (float)Math.Abs(Math.Sin(Environment.TickCount64 / 260.0 + i * 1.3));
                    Gfx.Fill(c, new SKRect(isl.Right - 28 + i * 5, isl.MidY - bh / 2, isl.Right - 25 + i * 5, isl.MidY + bh / 2), 1.5f, Themes.Accent);
                }
                Gfx.Alpha = 1;
                ui.Busy = true;
            }
            // открытый вид: вкладки, обложка, название, кнопки, волна
            float oa = Ease.Clamp01((t - 0.45f) * 2.2f);
            if (oa > 0.01f)
            {
                Gfx.Alpha = oa;
                string[] tabs = { "", "", "", "", "", "", "" };
                for (int i = 0; i < tabs.Length; i++)
                    Gfx.Icon(c, tabs[i], new SKRect(isl.Left + 14 + i * 26, isl.Top + 8, isl.Left + 34 + i * 26, isl.Top + 28), 10, i == 0 ? tok.Text : tok.Dim);
                var cov = new SKRect(isl.Left + 14, isl.Top + 36, isl.Left + 66, isl.Top + 88);
                DrawCover(c, cov, 10);
                Gfx.Text(c, "Название трека", new SKRect(cov.Right + 12, cov.Top + 6, isl.Right - 110, cov.Top + 26), 13, tok.Text, true);
                Gfx.Text(c, "Исполнитель", new SKRect(cov.Right + 12, cov.Top + 26, isl.Right - 110, cov.Top + 44), 11, Themes.Accent);
                float bx = isl.Right - 96;
                Gfx.Icon(c, "", new SKRect(bx, cov.Top + 8, bx + 24, cov.Top + 36), 12, tok.Text);
                Gfx.Icon(c, "", new SKRect(bx + 30, cov.Top + 6, bx + 56, cov.Top + 38), 15, tok.Text);
                Gfx.Icon(c, "", new SKRect(bx + 62, cov.Top + 8, bx + 86, cov.Top + 36), 12, tok.Text);
                float wy = isl.Bottom - 16, x0 = isl.Left + 16, x1 = isl.Right - 16, px = x0 + (x1 - x0) * 0.42f;
                ProgressLine(c, new SKRect(x0, wy - 10, x1, wy + 10), wy, px, Environment.TickCount64 / 160f, Themes.Accent);
                Gfx.Alpha = 1;
                ui.Busy = true;
            }
            c.Restore();
        }
        ui.Add(isl, "pv:island", () => { previewOpen = !previewOpen; Invalidate(); });

        Gfx.Text(c, "Живое превью — щёлкните по островку", new SKRect(r.Left + 16, r.Bottom - 40, r.Right - 220, r.Bottom - 12), 11.5f, new SKColor(255, 255, 255, 190));
        var seg = new SKRect(r.Right - 190, r.Bottom - 44, r.Right - 14, r.Bottom - 12);
        Segmented(pc, "pvseg", seg, new[] { "Покой", "Открыт" }, previewOpen ? 1 : 0, i => { previewOpen = i == 1; });
    }

    static void DrawCover(SKCanvas c, SKRect r, float rad)
    {
        using var sh = SKShader.CreateLinearGradient(new SKPoint(r.Left, r.Top), new SKPoint(r.Right, r.Bottom),
            new[] { new SKColor(255, 140, 90), new SKColor(220, 60, 130) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        using var p = new SKPaint { IsAntialias = true, Shader = sh, Color = SKColors.White.WithAlpha((byte)(255 * Gfx.Alpha)) };
        c.DrawRoundRect(new SKRoundRect(r, rad, rad), p);
    }

    void DrawThemes(SKRect r)
    {
        int cols = 4;
        float gap = 10, cw = (r.Width - gap * (cols - 1)) / cols, chh = 68;
        for (int i = 0; i < Themes.Ids.Length; i++)
        {
            string id = Themes.Ids[i];
            var cr = new SKRect(r.Left + (i % cols) * (cw + gap), r.Top + (i / cols) * (chh + 10), r.Left + (i % cols) * (cw + gap) + cw, r.Top + (i / cols) * (chh + 10) + chh);
            bool sel = S.Theme == id;
            float hv = ui.Hov("th:" + id);
            Gfx.Fill(pc, cr, 12, Gfx.Mix(Card, CardHi, hv));
            Gfx.Stroke(pc, cr, 12, sel ? SKColors.White : Line, sel ? 1.6f : 1);
            var tk = Themes.Build(id, Themes.Accent);
            var pill = new SKRect(cr.MidX - 44, cr.Top + 12, cr.MidX + 44, cr.Top + 32);
            if (tk.Glass) Gfx.Fill(pc, pill, 10, new SKColor(255, 255, 255, 50));
            Gfx.Fill(pc, pill, 10, id == "album" ? new SKColor(60, 30, 80) : tk.Bg.WithAlpha((byte)Math.Max(200, (int)tk.Bg.Alpha)));
            Gfx.Stroke(pc, pill, 10, tk.Light ? new SKColor(0, 0, 0, 40) : new SKColor(255, 255, 255, 40), 1);
            Gfx.Circle(pc, pill.Left + 10, pill.MidY, 5, id == "album" ? new SKColor(255, 120, 90) : Themes.Accent);
            string nm = Themes.Names[i].Split('—')[0].Trim();
            Gfx.Text(pc, nm, new SKRect(cr.Left + 8, cr.Top + 38, cr.Right - 8, cr.Bottom - 6), 11.5f, sel ? Txt : Dim, sel, Align.Center);
            ui.Add(cr, "th:" + id, () => { S.Theme = id; Changed(); });
        }
    }

    void DrawAccents(SKRect r)
    {
        // «Тема»: акцент подстраивается сам
        bool th = string.Equals(S.Accent, "theme", StringComparison.OrdinalIgnoreCase);
        var tr = new SKRect(r.Left, r.MidY - 13, r.Left + 62, r.MidY + 13);
        float thv = ui.Hov("ac:theme");
        Gfx.Fill(pc, tr, 13, th ? new SKColor(244, 244, 246) : Gfx.Mix(Card, CardHi, thv));
        Gfx.Text(pc, "Тема", tr, 11.5f, th ? new SKColor(16, 16, 18) : Txt, th, Align.Center);
        ui.Add(tr, "ac:theme", () => { S.Accent = "theme"; Changed(); });
        r = new SKRect(r.Left + 70, r.Top, r.Right, r.Bottom);
        for (int i = 0; i < Accents.Length; i++)
        {
            string hex = Accents[i];
            var col = Themes.Hex(hex, SKColors.DodgerBlue);
            float cx = r.Left + 15 + i * 30, cy = r.MidY;
            bool sel = string.Equals(S.Accent, hex, StringComparison.OrdinalIgnoreCase);
            float hv = ui.Hov("ac:" + i);
            if (sel) Gfx.Circle(pc, cx, cy, 13, SKColors.White);
            Gfx.Circle(pc, cx, cy, sel ? 10.5f : 10 + hv, col);
            ui.Add(new SKRect(cx - 14, cy - 14, cx + 14, cy + 14), "ac:" + i, () => { S.Accent = hex; Changed(); });
        }
    }

    void DrawFonts(SKRect r)
    {
        Gfx.Text(pc, "Шрифт", new SKRect(r.Left, r.Top + 4, r.Right, r.Top + 24), 13, Txt, true);
        Gfx.Text(pc, "Для текста островка и панели", new SKRect(r.Left, r.Top + 22, r.Right, r.Top + 40), 11.5f, Dim);
        int cols = 4;
        float gap = 8, cw = (r.Width - gap * (cols - 1)) / cols;
        for (int i = 0; i < installedFonts.Length; i++)
        {
            string f = installedFonts[i];
            var cr = new SKRect(r.Left + (i % cols) * (cw + gap), r.Top + 46 + (i / cols) * 40, r.Left + (i % cols) * (cw + gap) + cw, r.Top + 46 + (i / cols) * 40 + 32);
            bool sel = string.Equals(S.Font, f, StringComparison.OrdinalIgnoreCase);
            float hv = ui.Hov("font:" + i);
            Gfx.Fill(pc, cr, 16, sel ? new SKColor(244, 244, 246) : Gfx.Mix(Card, CardHi, hv));
            Gfx.Text(pc, f.Replace(" Variable Text", ""), new SKRect(cr.Left + 8, cr.Top, cr.Right - 8, cr.Bottom), 12, sel ? new SKColor(16, 16, 18) : Txt, sel, Align.Center);
            ui.Add(cr, "font:" + i, () => { S.Font = f; Changed(); });
        }
    }

    // ---------------- Вырез и островок ----------------
    void PageIsland()
    {
        Header("Вырез и островок");
        Group("Поведение");
        RowSlider("hover", "Задержка раскрытия при наведении", "Защита от случайных срабатываний", S.HoverDelay, 0, 500, 10, Ms, v => S.HoverDelay = (int)v);
        RowSeg("speed", "Скорость анимации", "Пружина: упругая, но собранная", new[] { "Плавная", "Стандарт", "Быстрая" }, S.Speed, i => S.Speed = i, 330);
        RowToggle("grow", "Чуть увеличиваться при наведении", "Короткое состояние «наведение» перед раскрытием", S.HoverGrow, v => S.HoverGrow = v);
        RowToggle("dragopen", "Раскрываться при перетаскивании файлов", "Островок приоткрывается и подсвечивает полку файлов", S.DragOpens, v => S.DragOpens = v);
        RowSeg("idleinfo", "Пилюля в покое", "Что видно, когда ничего не играет", new[] { "Ничего", "Часы", "Часы и погода", "Нагрузка ПК" }, S.IdleInfo, i => { S.IdleInfo = i; S.IdleClock = i == 1; }, Math.Min(CW * 0.6f, 440));
        RowToggle("pdots", "Точки камеры и микрофона", "Зелёная — камеру занимает другая программа, оранжевая — микрофон", S.PrivacyDots, v => S.PrivacyDots = v);
        RowToggle("dlpill", "Загрузки на пилюле", "Пока браузер качает файл в «Загрузки» — имя, размер и скорость", S.DownloadsPill, v => S.DownloadsPill = v);
        RowToggle("wave", "Жидкая волна под музыку", "Под пилюлей качается волна в цвет обложки", S.WaveEdge, v => S.WaveEdge = v);
        RowSeg("holiday", "Гирлянда и снег", "Новогоднее украшение пилюли", new[] { "В праздники", "Всегда", "Нет" }, S.HolidayDecor, i => S.HolidayDecor = i, 330);
        RowToggle("tabwheel", "Листать вкладки колёсиком", "Прокрутка над значками вкладок переключает их", S.TabWheel, v => S.TabWheel = v);
        RowToggle("follow", "Следовать за курсором между мониторами", "Островок переезжает на тот монитор, где сейчас мышь", S.Monitor == -2, v => S.Monitor = v ? -2 : -1);
        Group("Скриншоты");
        RowKey("klock", "Не закрывать островок (режим скриншота)", S.KeyLock, k => S.KeyLock = k);
        Note("Островок остаётся открытым, пока режим не выключат той же клавишей; в открытом островке виден значок замка.");
        Group("Уезжать вверх");
        RowSeg("hideup", "Прятать островок за верхний край", "Чтобы не мешал вкладкам. Выезжает, если упереть курсор в верхний край по центру.", new[] { "Никогда", "Chrome", "Любое окно", "Всегда" }, S.AutoHideUp, i => S.AutoHideUp = i, 400);
        RowSlider("reveal", "Сколько держать курсор у края", "Больше — меньше случайных выездов при клике по вкладкам", S.RevealDelay, 0, 1000, 50, Ms, v => S.RevealDelay = (int)v);
        Group("Музыка");
        RowToggle("lyrics", "Тексты песен", "Синхронные — из LRCLIB; если их нет — обычный текст из LRCLIB, lyrics.ovh и Genius (время строк примерное). В интернет уходят исполнитель и название песни", S.Lyrics, v => S.Lyrics = v);
        RowToggle("covers", "Обложки из интернета", "Если плеер не дал обложку — поиск в iTunes и Deezer по исполнителю и названию", S.OnlineCovers, v => S.OnlineCovers = v);
        RowSeg("ctext", "Текст в свёрнутом островке", "Что показывать рядом с обложкой, пока играет музыка", new[] { "Ничего", "Название", "Строка песни" }, S.CollapsedText, i => S.CollapsedText = i, 360);
        RowToggle("eq", "Живой эквалайзер в свёрнутом виде", "Выключите для максимальной экономии", S.EqAnimation, v => S.EqAnimation = v);
        RowToggle("peek", "Показывать смену трека", "Коротко раскрываться с обложкой и названием", S.TrackPeek, v => S.TrackPeek = v);
        YandexMusicRows();
        Group("Вкладки");
        Note("Порядок меняется стрелками, переключатель прячет вкладку.");
        var order = S.TabOrder;
        for (int i = 0; i < order.Count; i++)
        {
            string id = order[i];
            int idx = i;
            var (name, desc) = Modules.TryGetValue(id, out var md) ? md : (id, "");
            Row(name, desc, 128, 28, r =>
            {
                SmallIconButton(pc, "up:" + id, new SKRect(r.Left, r.Top, r.Left + 30, r.Bottom), "", () => Swap(idx, idx - 1), idx > 0);
                SmallIconButton(pc, "dn:" + id, new SKRect(r.Left + 36, r.Top, r.Left + 66, r.Bottom), "", () => Swap(idx, idx + 1), idx < order.Count - 1);
                Toggle(pc, "tab:" + id, new SKRect(r.Right - 48, r.Top + 1, r.Right, r.Bottom - 1), !S.TabsOff.Contains(id), v =>
                {
                    if (v) S.TabsOff.Remove(id);
                    else if (S.TabOrder.Count(t => !S.TabsOff.Contains(t)) > 1) S.TabsOff.Add(id);
                    Changed();
                });
            });
        }
    }

    void Swap(int a, int b)
    {
        var o = S.TabOrder;
        if (a < 0 || b < 0 || a >= o.Count || b >= o.Count) return;
        (o[a], o[b]) = (o[b], o[a]);
        Changed();
    }

    // ---------------- Уведомления и звонки ----------------
    void PageAlerts()
    {
        Header("Уведомления и звонки");
        Group("Уведомления, громкость и буфер");
        RowToggle("dnd", "Не беспокоить", "Уведомления не всплывают на островке, а тихо попадают в журнал. Голосом: «Джарвис, не беспокоить» / «беспокоить можно»", S.DoNotDisturb, v => S.DoNotDisturb = v);
        RowToggle("toasts", "Уведомления на островке", "Новые уведомления Windows коротко показываются в островке и остаются в журнале. Работает, если Windows разрешила Floe их читать.", S.ToastsOnIsland, v => S.ToastsOnIsland = v);
        RowSeg("reltime", "Время в уведомлениях", null, new[] { "14:32", "5 мин назад" }, S.RelativeTime ? 1 : 0, i => S.RelativeTime = i == 1, 250);
        RowToggle("volpeek", "Громкость на островке", "Когда громкость меняют клавишами клавиатуры или в другой программе", S.VolumePeek, v => S.VolumePeek = v);
        RowToggle("cliphist", "История буфера обмена", "Запоминать скопированное, чтобы вставить снова. Менеджеры паролей не запоминаются.", S.ClipboardHistory, v => S.ClipboardHistory = v);
        Group("Не показывать уведомления от программ");
        Row("Добавить программу", "Часть названия, например Discord, Chrome, Slack", 330, 36, r =>
        {
            Field(pc, "excl", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), exclField);
            Button(pc, "excladd", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "+ Добавить", AddExcluded, true);
        });
        if (S.ExcludedApps.Count == 0) Note("Пока никого — показываются все уведомления.");
        foreach (var app in S.ExcludedApps.ToList())
        {
            string a = app;
            Row(a, null, 110, 30, r => Button(pc, "exrm:" + a, r, "Убрать", () => { S.ExcludedApps.Remove(a); Changed(); }));
        }
        Group("Звонки и голосовые");
        Note("Floe сам видит, какая программа сейчас записывает звук с микрофона, — Telegram, Discord, WhatsApp, Zoom, браузер. Пока идёт звонок или запись голосового, на островке тикает таймер.");
        RowKey("kmic2", "Микрофон вкл/выкл во всех приложениях", S.KeyMic, k => S.KeyMic = k);
        RowToggle("micbanner", "Плашка при выключении микрофона", "Красная плашка «Микрофон выключен» на островке", S.MicBanner, v => S.MicBanner = v);
        RowSeg("bcalls", "Звонки в браузере", "Chrome и другие браузеры часто держат микрофон и без звонка. «Когда говорю» — таймер пойдёт, только когда в микрофон слышен голос.", new[] { "Не считать", "Когда говорю", "Всегда" }, S.BrowserCalls, i => S.BrowserCalls = i, 360);
        Row("Проверить определение звонка", "Подключитесь к звонку и нажмите — островок покажет, кто сейчас пишет с микрофона, а результат запишется в журнал", 200, 34, r => Button(pc, "checkcall", r, "Проверить сейчас", () => Bridge.Send(Bridge.CheckCalls)));
        RowToggle("voicewave", "Волна голоса во время звонка", "Плавная линия сверху островка, когда вы говорите", S.VoiceWave, v => S.VoiceWave = v);
        Group("Буфер обмена");
        RowSlider("clipmax", "Сколько записей помнить", "Закреплённые хранятся всегда; картинок — не больше 15", S.ClipMax, 10, 200, 5, v => Math.Round(v).ToString(), v => S.ClipMax = (int)v);
    }

    // ---------------- Панель задач ----------------
    void PageDock()
    {
        Header("Панель задач");
        Note("Обычная панель Windows прячется, внизу появляется плавающий остров. При выходе из Floe — и даже при сбое — сторож возвращает обычную панель.");
        Group("Основное");
        RowToggle("dock", "Панель задач-остров", null, S.Dock, v => S.Dock = v);
        RowToggle("mag", "Увеличение иконок при наведении", "Как в macOS", S.DockMagnify, v => S.DockMagnify = v);
        RowToggle("dmax", "Уступать место развёрнутым окнам", "Развёрнутое окно занимает весь экран, панель уезжает вниз; подведите курсор к нижнему краю, чтобы вернуть её", S.DockHideMaximized, v => S.DockHideMaximized = v);
        RowToggle("dhide", "Автоскрытие", "Панель уезжает вниз и выезжает, когда курсор у нижнего края", S.DockAutoHide, v => S.DockAutoHide = v);
        RowToggle("dsmart", "Уступать место окнам", "Если окно заходит на панель — например, поле ввода в Telegram, — панель уезжает вниз и не закрывает его", S.DockSmartHide, v => S.DockSmartHide = v);
        Group("Вид");
        RowSlider("dsize", "Размер", "Иконки, часы и сама панель", S.DockSizePct, 80, 130, 5, v => Math.Round(v) + " %", v => S.DockSizePct = (int)Math.Round(v));
        RowSeg("dalign", "Положение", null, new[] { "По центру", "Слева" }, S.DockAlign, i => S.DockAlign = i, 240);
        RowSeg("dshape", "Форма", null, new[] { "Скруглённая", "Капсула", "Прямая" }, S.DockShape, i => S.DockShape = i, 330);
        RowSlider("dgap", "Отступ от низа экрана", "0 — панель прилегает к краю", S.DockGap, 0, 24, 1, v => Math.Round(v) + " px", v => S.DockGap = (int)Math.Round(v));
        RowSlider("dopac", "Непрозрачность фона", "Меньше — сквозь панель видно обои", S.DockOpacity, 50, 100, 5, v => Math.Round(v) + " %", v => S.DockOpacity = (int)Math.Round(v));
        Group("Кнопки и часы");
        RowToggle("dstart", "Кнопка «Пуск»", "Меню «Пуск» открывается и клавишей Win", S.DockStart, v => S.DockStart = v);
        RowToggle("ddate", "Дата под часами", null, S.DockClockDate, v => S.DockClockDate = v);
        RowToggle("dsec", "Секунды", null, S.DockClockSeconds, v => S.DockClockSeconds = v);
        Group("Как в Windows");
        RowToggle("prev", "Живые превью окон", "Наведите на программу — над ней появятся миниатюры всех её окон", S.DockPreviews, v => S.DockPreviews = v);
        RowToggle("dsearch", "Кнопка поиска", "Win+S", S.DockSearch, v => S.DockSearch = v);
        RowToggle("dtask", "Представление задач", "Win+Tab", S.DockTaskView, v => S.DockTaskView = v);
        RowToggle("tray", "Сеть, звук и батарея", "Щелчок — быстрые настройки Windows; колёсико — громкость", S.DockTray, v => S.DockTray = v);
        RowToggle("lang", "Язык ввода", "РУС / ENG; щелчок — сменить раскладку", S.DockLang, v => S.DockLang = v);
        Group("Программы в фоне");
        RowToggle("trayicons", "Значки программ в фоне", "Telegram, Discord, Steam и другие, как в трее Windows. Остальные — под стрелкой «^».", S.DockTrayIcons, v => S.DockTrayIcons = v);
        RowSlider("trayinl", "Сколько значков прямо на панели", "Закреплённые в Параметрах Windows; остальные — под «^»", S.DockTrayInline, 0, 10, 1, v => Math.Round(v).ToString(), v => S.DockTrayInline = (int)v);
        Group("Закреплённые программы");
        if (S.DockPinned.Count == 0) Note("Пока ничего. Щёлкните правой кнопкой по иконке на панели → «Закрепить на панели».");
        foreach (var path in S.DockPinned.ToList())
        {
            string p = path;
            Row(Path.GetFileNameWithoutExtension(p), p, 120, 32, r => Button(pc, "unpin:" + p, r, "Открепить", () => { S.DockPinned.Remove(p); Changed(); }));
        }
    }

    // ---------------- Виджеты ----------------
    static readonly (string id, string name, string desc)[] WidgetDefs =
    {
        ("weather", "Погода", "Город или курорт Амирсой — переключатель в углу карточки"),
        ("clock", "Часы", "Время, дата и часы мира"),
        ("timer", "Фокус-таймер", "5 / 15 / 25 минут и помодоро"),
        ("calendar", "Календарь", "Месяц с отмеченным сегодняшним днём"),
        ("net", "Скорость сети", "Загрузка и отдача с графиком"),
        ("countdown", "Обратный отсчёт", "До события, которое вы зададите ниже"),
        ("quote", "Цитата дня", "Короткая мотивирующая фраза; щелчок — следующая"),
    };

    void PageWidgets()
    {
        Header("Виджеты");
        Note(L.T("Щёлкните «+», чтобы добавить виджет на островок, «✓» — убрать.") + " " + string.Format(L.T("Помещается {0} карточек"), S.WidgetTodo ? 4 : 6) + (S.WidgetTodo ? L.T(" и «Дела» справа") : "") + "; " + L.T("порядок — как добавляли."));
        Block(((WidgetDefs.Length + 1) / 2) * 150 + 8, "виджеты погода часы таймер календарь сеть отсчёт цитата", DrawWidgetGallery);
        RowToggle("todo", "Дела и напоминания", "Высокая карточка справа со списком дел", S.WidgetTodo, v => S.WidgetTodo = v);
        Group("Погода");
        Row("Город для погоды", "Open-Meteo, без регистрации. Enter — сохранить", 330, 36, r =>
        {
            Field(pc, "city", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), city);
            Button(pc, "citysave", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "Сохранить", SaveCity, true);
        });
        RowToggle("ski", "Погода на горнолыжном курорте", "Верх и низ трасс, снег, ветер — для любого курорта. Кнопка с горой в углу карточки погоды переключает город и курорт. Данные Open-Meteo", S.SkiWeather, v => S.SkiWeather = v);
        if (S.SkiWeather) ResortRows();
        Group("Обратный отсчёт");
        Row("Событие", "Название и дата. Enter — сохранить", 400, 36, r =>
        {
            Field(pc, "cdt", new SKRect(r.Left, r.Top, r.Left + 150, r.Bottom), cdTitle);
            Field(pc, "cdd", new SKRect(r.Left + 158, r.Top, r.Right - 112, r.Bottom), cdDate);
            Button(pc, "cdsave", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "Сохранить", SaveCountdown, true);
        });
        Group("Часы мира");
        var zoneNames = Zones.Select(z => z.name).ToArray();
        for (int slot = 0; slot < 2; slot++)
        {
            int k = slot;
            string cur = S.Clocks.Count > k ? S.Clocks[k].Zone : "";
            int idx = Math.Max(0, Array.FindIndex(Zones, z => z.zone == cur));
            RowDrop("clock" + k, $"Часы мира {k + 1}", null, zoneNames, idx, i =>
            {
                while (S.Clocks.Count <= k) S.Clocks.Add(new WorldClock());
                S.Clocks[k] = new WorldClock { Name = Zones[i].name, Zone = Zones[i].zone };
            });
        }
        Group("Фокус");
        RowSlider("focus", "Фокус-таймер по умолчанию", null, S.FocusMinutes, 5, 90, 5, v => Math.Round(v) + " мин", v => S.FocusMinutes = (int)v);
    }

    void DrawWidgetGallery(SKRect r)
    {
        float gap = 14, cw = (r.Width - gap) / 2, ch = 136;
        int cap = S.WidgetTodo ? 4 : 6;
        for (int i = 0; i < WidgetDefs.Length; i++)
        {
            var (id, name, desc) = WidgetDefs[i];
            var cr = new SKRect(r.Left + (i % 2) * (cw + gap), r.Top + (i / 2) * (ch + 14), r.Left + (i % 2) * (cw + gap) + cw, r.Top + (i / 2) * (ch + 14) + ch);
            int pos = S.WidgetList.IndexOf(id);
            bool on = pos >= 0, shown = on && pos < cap;
            Gfx.Fill(pc, cr, 14, Card);
            Gfx.Stroke(pc, cr, 14, shown ? new SKColor(255, 255, 255, 90) : Line, shown ? 1.4f : 1);
            var pv = new SKRect(cr.Left + 12, cr.Top + 12, cr.Right - 12, cr.Top + 78);
            Gfx.Fill(pc, pv, 10, new SKColor(10, 10, 12));
            DrawWidgetPreview(id, pv);
            Gfx.Text(pc, name, new SKRect(cr.Left + 14, cr.Top + 86, cr.Right - 60, cr.Top + 106), 13, Txt, true);
            Gfx.Text(pc, desc, new SKRect(cr.Left + 14, cr.Top + 106, cr.Right - 60, cr.Top + 124), 11, Dim);
            if (on && !shown) Gfx.Text(pc, "не помещается", new SKRect(cr.Right - 160, cr.Top + 86, cr.Right - 50, cr.Top + 106), 10.5f, OrangeText, false, Align.Right);
            var br = new SKRect(cr.Right - 44, cr.Top + 92, cr.Right - 14, cr.Top + 122);
            float hv = ui.Hov("wg:" + id);
            Gfx.Fill(pc, br, 15, on ? new SKColor(244, 244, 246) : Gfx.Mix(CardHi, new SKColor(60, 60, 66), hv));
            Gfx.Icon(pc, on ? "" : "", br, 11, on ? new SKColor(16, 16, 18) : Txt);
            string wid = id;
            ui.Add(br, "wg:" + id, () => { if (S.WidgetList.Contains(wid)) S.WidgetList.Remove(wid); else S.WidgetList.Add(wid); Changed(); });
        }
    }

    void DrawWidgetPreview(string id, SKRect r)
    {
        var acc = Themes.Accent;
        switch (id)
        {
            case "weather":
                Gfx.Emoji(pc, "⛅", new SKRect(r.Left + 12, r.Top + 12, r.Left + 48, r.Top + 48), 26);
                Gfx.Text(pc, "−3°", new SKRect(r.Left + 56, r.Top + 10, r.Right, r.Top + 40), 22, Txt, true);
                Gfx.Text(pc, "Ташкент · ясно", new SKRect(r.Left + 56, r.Top + 38, r.Right, r.Top + 56), 10.5f, Dim);
                break;
            case "clock":
                Gfx.Text(pc, DateTime.Now.ToString("HH:mm"), new SKRect(r.Left + 14, r.Top + 6, r.Right, r.Top + 40), 24, Txt, true);
                Gfx.Text(pc, "Москва 21:14 · Рим 19:14", new SKRect(r.Left + 14, r.Top + 40, r.Right, r.Top + 58), 10.5f, Dim);
                break;
            case "timer":
                Gfx.Ring(pc, r.Left + 40, r.MidY, 22, 4, 0.7f, new SKColor(40, 40, 44), new SKColor(255, 159, 10));
                Gfx.Text(pc, "25:00", new SKRect(r.Left + 18, r.MidY - 8, r.Left + 62, r.MidY + 8), 10, Txt, true, Align.Center);
                Gfx.Text(pc, "Фокус · 25 мин", new SKRect(r.Left + 74, r.MidY - 9, r.Right, r.MidY + 9), 11, Dim);
                break;
            case "calendar":
                Gfx.Text(pc, DateTime.Now.Day.ToString(), new SKRect(r.Left + 14, r.Top + 8, r.Left + 60, r.Top + 44), 26, Txt, true);
                Gfx.Text(pc, DateTime.Now.ToString("dddd, MMMM", new System.Globalization.CultureInfo("ru-RU")), new SKRect(r.Left + 62, r.Top + 16, r.Right, r.Top + 36), 11, Dim);
                for (int d = 0; d < 7; d++) Gfx.Circle(pc, r.Left + 20 + d * 18, r.Bottom - 14, d == 3 ? 6 : 2, d == 3 ? acc : Faint);
                break;
            case "net":
                Gfx.Text(pc, "↓ 7,1 МБ/с", new SKRect(r.Left + 14, r.Top + 8, r.Right, r.Top + 28), 13, new SKColor(48, 209, 88), true);
                Gfx.Text(pc, "↑ 617 КБ/с", new SKRect(r.Left + 14, r.Top + 28, r.Right, r.Top + 44), 11, new SKColor(10, 132, 255));
                using (var p = new SKPath())
                {
                    float[] v = { .2f, .5f, .3f, .8f, .45f, .6f, .9f, .4f, .7f };
                    for (int i = 0; i < v.Length; i++) { float x = r.Left + 14 + i * (r.Width - 28) / (v.Length - 1), y = r.Bottom - 6 - v[i] * 16; if (i == 0) p.MoveTo(x, y); else p.LineTo(x, y); }
                    using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = new SKColor(48, 209, 88) };
                    pc.DrawPath(p, sp);
                }
                break;
            case "countdown":
                Gfx.Text(pc, S.CountdownTitle, new SKRect(r.Left + 14, r.Top + 8, r.Right, r.Top + 26), 11, Dim);
                var left = S.CountdownDate - DateTime.Now;
                Gfx.Text(pc, left.TotalSeconds > 0 ? $"{(int)left.TotalDays}д {left.Hours:00}ч {left.Minutes:00}м" : "Наступило!", new SKRect(r.Left + 14, r.Top + 26, r.Right, r.Top + 54), 20, acc, true);
                break;
            case "quote":
                Gfx.Text(pc, "“", new SKRect(r.Left + 10, r.Top + 2, r.Left + 30, r.Top + 30), 24, acc, true);
                Gfx.Text(pc, "Маленькие шаги каждый день…", new SKRect(r.Left + 14, r.Top + 28, r.Right - 10, r.Top + 48), 12, Txt);
                break;
        }
    }

    // ---------------- Быстрый запуск ----------------
    void PageLauncher()
    {
        Header("Быстрый запуск");
        Note("Строка поиска на островке: программы (и из Microsoft Store), команды Floe, калькулятор (например 15*4) и поиск в интернете. Опечатки раскладки тоже понимает: «сркщьу» найдёт Chrome.");
        RowKey("klaunch", "Открыть быстрый запуск", S.KeyLauncher, k => S.KeyLauncher = k);
        RowKey("kchat", "Открыть ИИ-чат", S.KeyChat, k => S.KeyChat = k);
        RowKey("kdict", "Диктовка: голос в текст", S.KeyDictate, k => S.KeyDictate = k);
        RowToggle("quick", "Ctrl+Alt+1…6 — закреплённые программы", "Первые шесть закреплённых запускаются сочетаниями без открытия островка", S.LauncherQuickKeys, v => S.LauncherQuickKeys = v);
        RowToggle("lweb", "Строка «Найти в интернете»", "Последним результатом — поиск запроса в Google", S.LauncherWeb, v => S.LauncherWeb = v);
        Row("Список программ", "Обновляется сам раз в 10 минут; после установки новой программы можно обновить сразу", 180, 34, r => Button(pc, "rebuild", r, "Обновить сейчас", () => Bridge.Send(Bridge.RebuildApps)));
        Group("Закреплённые");
        if (S.LauncherPins.Count == 0) Note("Пока ничего. В быстром запуске щёлкните правой кнопкой по программе → она закрепится.");
        for (int i = 0; i < S.LauncherPins.Count; i++)
        {
            string p = S.LauncherPins[i];
            int idx = i;
            string name = p.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? p.Split('\\').Last().Split('!')[0] : Path.GetFileNameWithoutExtension(p);
            Row((i < 6 && S.LauncherQuickKeys ? $"Ctrl+Alt+{i + 1} · " : "") + name, p, 200, 30, r =>
            {
                SmallIconButton(pc, "lpu" + idx, new SKRect(r.Left, r.Top, r.Left + 30, r.Bottom), "", () => { (S.LauncherPins[idx - 1], S.LauncherPins[idx]) = (S.LauncherPins[idx], S.LauncherPins[idx - 1]); Changed(); }, idx > 0);
                SmallIconButton(pc, "lpd" + idx, new SKRect(r.Left + 36, r.Top, r.Left + 66, r.Bottom), "", () => { (S.LauncherPins[idx + 1], S.LauncherPins[idx]) = (S.LauncherPins[idx], S.LauncherPins[idx + 1]); Changed(); }, idx < S.LauncherPins.Count - 1);
                Button(pc, "lprm" + idx, new SKRect(r.Left + 76, r.Top, r.Right, r.Bottom), "Открепить", () => { S.LauncherPins.RemoveAt(idx); Changed(); });
            });
        }
    }

    // ---------------- Система ----------------
    void PageSystem()
    {
        Header("Система");
        Note("Вкладка «Система» на островке: очистка памяти, самые тяжёлые программы и очистка временных файлов.");
        RowToggle("keeplow", "Держать RAM свободной", "Если память занята больше чем на 80%, Floe тихо почистит её — не чаще раза в 10 минут", S.KeepRamLow, v => S.KeepRamLow = v);
    }

    // ---------------- Горячие клавиши ----------------
    void PageKeys()
    {
        Header("Горячие клавиши");
        Note("Щёлкните по сочетанию и нажмите новое. Esc — отмена.");
        RowKey("ktoggle", "Открыть / закрыть островок", S.KeyToggle, k => S.KeyToggle = k);
        RowKey("kclip", "Буфер обмена с поиском", S.KeyClipboard, k => S.KeyClipboard = k);
        RowKey("kshelf", "Полка файлов", S.KeyShelf, k => S.KeyShelf = k);
        RowKey("kmic", "Микрофон вкл/выкл во всех приложениях", S.KeyMic, k => S.KeyMic = k);
        RowKey("khide", "Скрыть / показать островок", S.KeyHide, k => S.KeyHide = k);
        RowKey("kplay", "Пауза / продолжить музыку", S.KeyPlay, k => S.KeyPlay = k);
        RowKey("knext", "Следующий трек", S.KeyNext, k => S.KeyNext = k);
        RowKey("kprev", "Предыдущий трек", S.KeyPrev, k => S.KeyPrev = k);
        RowKey("kshot", "Скриншот (Ножницы)", S.KeyShot, k => S.KeyShot = k);
        RowKey("kcolor", "Пипетка: цвет под курсором в буфер", S.KeyColor, k => S.KeyColor = k);
        RowKey("klock2", "Не закрывать островок (режим скриншота)", S.KeyLock, k => S.KeyLock = k);
        RowKey("klaunch2", "Быстрый запуск", S.KeyLauncher, k => S.KeyLauncher = k);
        Row("Сбросить", "Вернуть сочетания по умолчанию", 200, 34, r => Button(pc, "kreset", r, "По умолчанию", () =>
        {
            S.KeyToggle = new HotKey(3, 0x4E); S.KeyClipboard = new HotKey(3, 0x56); S.KeyMic = new HotKey(3, 0x4D); S.KeyHide = new HotKey(3, 0x48); S.KeyShelf = new HotKey(3, 0x46);
            S.KeyLauncher = new HotKey(1, 0x20);
            S.KeyPlay = new HotKey(3, 0x50); S.KeyNext = new HotKey(3, 0x27); S.KeyPrev = new HotKey(3, 0x25); S.KeyShot = new HotKey(3, 0x53); S.KeyColor = new HotKey(3, 0x43); S.KeyLock = new HotKey(3, 0x4C);
            Changed();
        }));
    }

    // ---------------- О программе ----------------
    void PageAbout()
    {
        Header("О программе");
        string ver = Bridge.MyNotchVersion();
        Block(110, "о программе tomscorp версия", r =>
        {
            Gfx.Fill(pc, r, 14, Card);
            Gfx.Stroke(pc, r, 14, Line, 1);
            Gfx.Text(pc, "Floe для Windows 10 и 11", new SKRect(r.Left + 18, r.Top + 16, r.Right - 18, r.Top + 38), 15, Txt, true);
            Gfx.Text(pc, $"Версия {(ver.Length > 0 ? ver : "—")}  ·  Floe Studio {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}", new SKRect(r.Left + 18, r.Top + 42, r.Right - 18, r.Top + 60), 12, Dim);
            Gfx.Text(pc, "Издатель: tomscorp  ·  © 2026", new SKRect(r.Left + 18, r.Top + 62, r.Right - 18, r.Top + 80), 12, Dim);
            Gfx.Text(pc, "Без аккаунтов, без телеметрии, без рекламы. Всё хранится только на этом компьютере.", new SKRect(r.Left + 18, r.Top + 82, r.Right - 18, r.Top + 100), 11.5f, Faint);
        });
        py += 12;
        Row("Папка с настройками и журналом", Store.Dir, 330, 36, r =>
        {
            float bw = (r.Width - 8) / 2;
            Button(pc, "openfolder", new SKRect(r.Left, r.Top, r.Left + bw, r.Bottom), "Открыть папку", () => { try { Process.Start("explorer.exe", Store.Dir); } catch { } });
            Button(pc, "openlog", new SKRect(r.Left + bw + 8, r.Top, r.Right, r.Bottom), "Журнал", () =>
            {
                string log = Path.Combine(Store.Dir, "log.txt");
                try { if (File.Exists(log)) Process.Start(new ProcessStartInfo(log) { UseShellExecute = true }); } catch { }
            });
        });
        Row("Отчёт для диагностики", "Журнал и настройки в один архив на рабочем столе — его удобно прислать, если что-то не так", 200, 36, r =>
            Button(pc, "diag", r, "Сохранить отчёт", SaveDiagnostics, true));
        Row("Floe Studio", "Это окно не работает в фоне: закрыли — процесс завершился. Все изменения уже сохранены.", 160, 36, r => Button(pc, "closeapp", r, "Закрыть", Close));
        Group("Удаление");
        Row("Удалить Floe полностью", "Floe и Floe Studio, настройки, буфер обмена, журнал, ярлыки, автозапуск и сертификат — без остатков. Перед удалением Floe спросит подтверждение.", 200, 36, r =>
            Button(pc, "uninst", r, "Удалить…", () =>
            {
                try
                {
                    if (File.Exists(Bridge.MyNotchExe))
                    {
                        Process.Start(new ProcessStartInfo(Bridge.MyNotchExe, "--uninstall") { UseShellExecute = true, WorkingDirectory = Bridge.AppDir });
                        Close();
                    }
                }
                catch { }
            }, false, "\uE74D"));
    }
}

public sealed partial class MainWindow
{
    void AddExcluded()
    {
        string a = exclField.Text.Trim();
        if (a.Length == 0) return;
        if (!S.ExcludedApps.Contains(a, StringComparer.OrdinalIgnoreCase)) S.ExcludedApps.Add(a);
        exclField.Text = ""; exclField.Caret = 0;
        Changed();
    }

    void SaveCountdown()
    {
        S.CountdownTitle = cdTitle.Text.Trim();
        if (DateTime.TryParseExact(cdDate.Text.Trim(), new[] { "dd.MM.yyyy HH:mm", "dd.MM.yyyy", "d.M.yyyy H:mm", "d.M.yyyy" },
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) S.CountdownDate = d;
        else cdDate.Text = S.CountdownDate.ToString("dd.MM.yyyy HH:mm");
        BlurField();
        Changed();
    }

    // ---------------- Доступность ----------------
    void PageAccess()
    {
        Header("Доступность");
        RowToggle("reduce", "Меньше движения", "Анимации короче и без пружинистого «отскока»", S.ReduceMotion, v => S.ReduceMotion = v);
        RowSlider("font2", "Размер шрифта", "Весь текст на островке и панели", S.FontScalePct, 80, 120, 5, Pct, v => S.FontScalePct = (int)v);
        RowToggle("eq2", "Живой эквалайзер", "Выключите, если мелькание отвлекает", S.EqAnimation, v => S.EqAnimation = v);
        RowSlider("hover2", "Задержка раскрытия при наведении", "Больше — меньше случайных раскрытий", S.HoverDelay, 0, 500, 10, Ms, v => S.HoverDelay = (int)v);
    }

    void SaveDiagnostics()
    {
        try
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string zip = Path.Combine(desk, $"Floe-отчёт-{DateTime.Now:yyyy-MM-dd-HHmm}.zip");
            using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (var f in new[] { "log.txt", "settings4.json", "update_log.txt", "restarts.txt" })
                {
                    string p = Path.Combine(Store.Dir, f);
                    if (File.Exists(p)) System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, p, f);
                }
                var e = z.CreateEntry("система.txt");
                using var w = new StreamWriter(e.Open());
                w.WriteLine($"Floe {Bridge.MyNotchVersion()}, Windows {Environment.OSVersion.Version}, {DateTime.Now:s}");
                w.WriteLine($"Floe запущен: {Bridge.Running()}");
            }
            Process.Start("explorer.exe", "/select,\"" + zip + "\"");
        }
        catch (Exception ex) { Log.Write("diag: " + ex.Message); }
    }

    void DrawProgressPreview(SKRect r)
    {
        Gfx.Fill(pc, r, 14, Card);
        Gfx.Text(pc, "0:42", new SKRect(r.Left + 14, r.Top, r.Left + 54, r.Bottom), 11, Dim);
        Gfx.Text(pc, "-2:18", new SKRect(r.Right - 60, r.Top, r.Right - 14, r.Bottom), 11, Dim, false, Align.Right);
        var bar = new SKRect(r.Left + 60, r.MidY - 10, r.Right - 66, r.MidY + 10);
        ProgressLine(pc, bar, r.MidY, bar.Left + bar.Width * 0.38f, Environment.TickCount64 / 160f, Themes.Accent);
        ui.Busy = true;
    }

    static void ProgressLine(SKCanvas c, SKRect bar, float by, float px, float phase, SKColor accent) =>
        ProgressBar.Draw(c, bar, by, px, true, phase, 0, SKColors.White);


    void DrawProgressStyles(SKRect r)
    {
        int cols = 3; float gap = 10, cw = (r.Width - gap * (cols - 1)) / cols, ch = 48;
        int keep = S.ProgressStyle;
        for (int i = 0; i < ProgressBar.Names.Length; i++)
        {
            var cr = new SKRect(r.Left + (i % cols) * (cw + gap), r.Top + (i / cols) * (ch + 10), r.Left + (i % cols) * (cw + gap) + cw, r.Top + (i / cols) * (ch + 10) + ch);
            bool sel = keep == i;
            float hv = ui.Hov("ps:" + i);
            Gfx.Fill(pc, cr, 12, Gfx.Mix(Card, CardHi, hv));
            Gfx.Stroke(pc, cr, 12, sel ? SKColors.White : Line, sel ? 1.6f : 1);
            Gfx.Text(pc, ProgressBar.Names[i], new SKRect(cr.Left + 12, cr.Top + 4, cr.Right - 8, cr.Top + 20), 11, sel ? Txt : Dim, sel);
            S.ProgressStyle = i;   // рисуем пример этого стиля
            var bar = new SKRect(cr.Left + 12, cr.Top + 24, cr.Right - 12, cr.Bottom - 6);
            ProgressBar.Draw(pc, bar, bar.MidY, bar.Left + bar.Width * 0.6f, true, Environment.TickCount64 / 160f, 0, SKColors.White);
            int k = i;
            ui.Add(cr, "ps:" + i, () => { S.ProgressStyle = k; Changed(); });
        }
        S.ProgressStyle = keep;
        ui.Busy = true;
    }
}
