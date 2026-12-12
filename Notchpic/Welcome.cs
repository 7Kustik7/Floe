using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Окно приветствия при первом запуске: несколько шагов быстрой настройки.</summary>
public sealed partial class MainWindow
{
    bool welcome;
    int wstep;
    static readonly (string title, string sub)[] Steps =
    {
        ("Островок", "Форма и размер"),
        ("Оформление", "Тема, цвет и шрифт"),
        ("Панель и запуск", "Нижняя панель, автозапуск"),
        ("Горячие клавиши", "Самое нужное"),
    };

    void PaintWelcome(SKCanvas c, float dt)
    {
        var card = new SKRect(M, M, WD - M, HD - M);
        using (var p = new SKPath())
        {
            p.AddRoundRect(new SKRoundRect(card, 14, 14));
            Gfx.Shadow(c, p, new SKColor(0, 0, 0, 150), 12, 4);
            Gfx.Path(c, p, Bg);
        }
        Gfx.Stroke(c, card, 14, Line, 1);

        // --- содержимое шага ---
        var view = View;
        c.Save();
        c.ClipRect(new SKRect(view.Left, view.Top, view.Right, view.Bottom - 64));
        query = null; dry = false; py = 0; pc = c;
        switch (wstep)
        {
            case 0:
                Block(186, "", DrawPreview); py += 8;
                Header("Привет! Это Floe");
                Note("Островок живёт у верхнего края экрана: музыка, виджеты, буфер обмена, быстрый запуск. Настроим его за минуту — всё можно поменять потом в Floe Studio.");
                RowSeg("wshape", "Форма", "Капсула парит у края; вырез приклеен к верхнему краю", new[] { "Островок", "Вырез" }, S.Pill ? 0 : 1, i => S.Pill = i == 0, 260);
                RowSlider("wscale", "Размер островка", null, S.IslandScalePct, 80, 130, 5, Pct, v => S.IslandScalePct = (int)v);
                break;
            case 1:
                Header("Оформление");
                Block(((Themes.Ids.Length + 3) / 4) * 78, "", DrawThemes);
                Row("Акцентный цвет", null, Accents.Length * 30 + 74, 28, DrawAccents);
                installedFonts ??= Fonts.Where(f => Bundled(f) || SKFontManager.Default.MatchFamily(f) is SKTypeface tf && string.Equals(tf.FamilyName, f, StringComparison.OrdinalIgnoreCase)).DefaultIfEmpty("Segoe UI").ToArray();
                Block(48 + (installedFonts.Length + 3) / 4 * 40, "", DrawFonts);
                break;
            case 2:
                Header("Панель и запуск");
                RowToggle("wdock", "Нижняя панель-остров", "Плавающая панель задач вместо обычной: программы, превью окон, значки в фоне, часы", S.Dock, v => S.Dock = v);
                RowToggle("wauto", "Запускать вместе с Windows", null, Store.Autostart, v => Store.Autostart = v);
                RowToggle("wsleep", "Засыпать в играх", "В полноэкранных играх и видео Floe прячется и не тратит процессор", S.SleepInFullscreen, v => S.SleepInFullscreen = v);
                RowToggle("wtoasts", "Уведомления на островке", "Новые уведомления Windows коротко показываются в островке", S.ToastsOnIsland, v => S.ToastsOnIsland = v);
                break;
            case 3:
                Header("Горячие клавиши");
                Note("Щёлкните по сочетанию, чтобы поменять. Остальные — в Floe Studio → «Горячие клавиши».");
                RowKey("wk1", "Открыть / закрыть островок", S.KeyToggle, k => S.KeyToggle = k);
                RowKey("wk2", "Быстрый запуск", S.KeyLauncher, k => S.KeyLauncher = k);
                RowKey("wk3", "Буфер обмена с поиском", S.KeyClipboard, k => S.KeyClipboard = k);
                RowKey("wk4", "Микрофон вкл/выкл", S.KeyMic, k => S.KeyMic = k);
                RowKey("wk5", "Пауза / продолжить музыку", S.KeyPlay, k => S.KeyPlay = k);
                break;
        }
        contentH = py + 80;
        c.Restore();

        // --- нижняя полоса с кнопками ---
        var bar = new SKRect(view.Left, view.Bottom - 64, view.Right, view.Bottom);
        Gfx.Line(c, bar.Left, bar.Top, bar.Right, bar.Top, Line);
        float bx = bar.Right - 34;
        bool last = wstep == Steps.Length - 1;
        Button(c, "wnext", new SKRect(bx - 130, bar.MidY - 18, bx, bar.MidY + 18), last ? "Готово" : "Далее", () =>
        {
            if (last) FinishWelcome(); else { wstep++; scrollTarget = scrollY = 0; Invalidate(); }
        }, true, last ? "" : null);
        if (wstep > 0) Button(c, "wback", new SKRect(bx - 250, bar.MidY - 18, bx - 140, bar.MidY + 18), "Назад", () => { wstep--; scrollTarget = scrollY = 0; Invalidate(); });
        Gfx.Text(c, "Пропустить", new SKRect(bar.Left + 34, bar.Top, bar.Left + 200, bar.Bottom), 12, ui.Hov("wskip") > 0.5f ? Txt : Dim);
        ui.Add(new SKRect(bar.Left + 30, bar.MidY - 14, bar.Left + 120, bar.MidY + 14), "wskip", FinishWelcome);

        // --- шапка ---
        Gfx.Line(c, M, M + TitleH, WD - M, M + TitleH, Line);
        Gfx.Fill(c, new SKRect(M + 18, M + 16, M + 38, M + 36), 6, new SKColor(110, 92, 255));
        Gfx.Fill(c, new SKRect(M + 21, M + 22, M + 35, M + 27), 2.5f, new SKColor(10, 10, 14));
        Gfx.Text(c, "Floe Studio", new SKRect(M + 48, M, M + 160, M + TitleH), 15, Txt, true);
        Gfx.Text(c, "Первая настройка", new SKRect(M + 132, M, M + 320, M + TitleH), 11.5f, Faint);
        var closeR = new SKRect(WD - M - 46, M + 10, WD - M - 14, M + 42);
        float ch = ui.Hov("close");
        if (ch > 0.01f) Gfx.Fill(c, closeR, 8, new SKColor(232, 17, 35, (byte)(220 * ch)));
        Gfx.Icon(c, "", closeR, 12, ch > 0.5f ? SKColors.White : Dim);
        ui.Add(closeR, "close", FinishWelcome);

        // --- шаги слева ---
        Gfx.Line(c, M + SideW, M + TitleH, M + SideW, HD - M, Line);
        float sy = M + TitleH + 28;
        for (int i = 0; i < Steps.Length; i++)
        {
            bool cur = i == wstep, done = i < wstep;
            var dot = new SKRect(M + 26, sy, M + 50, sy + 24);
            Gfx.Fill(c, dot, 12, cur ? new SKColor(244, 244, 246) : done ? new SKColor(48, 160, 90) : CardHi);
            if (done) Gfx.Icon(c, "", dot, 10, SKColors.White);
            else Gfx.Text(c, (i + 1).ToString(), dot, 11, cur ? new SKColor(16, 16, 18) : Dim, true, Align.Center);
            Gfx.Text(c, Steps[i].title, new SKRect(M + 62, sy - 2, M + SideW - 10, sy + 14), 13, cur ? Txt : Dim, cur);
            Gfx.Text(c, Steps[i].sub, new SKRect(M + 62, sy + 14, M + SideW - 10, sy + 28), 11, Faint);
            int k = i;
            ui.Add(new SKRect(M + 14, sy - 6, M + SideW - 10, sy + 32), "wstep" + i, () => { wstep = k; scrollTarget = scrollY = 0; Invalidate(); });
            if (i < Steps.Length - 1) Gfx.Line(c, dot.MidX, dot.Bottom + 4, dot.MidX, dot.Bottom + 30, i < wstep ? new SKColor(48, 160, 90) : Line, 1.5f);
            sy += 58;
        }
        Gfx.Text(c, "tomscorp", new SKRect(M + 26, HD - M - 40, M + SideW, HD - M - 20), 10.5f, Faint);

        DrawDropdownOverlay(c);
    }

    void FinishWelcome()
    {
        S.WelcomeDone = true;
        Changed();
        welcome = false;
        page = "look";
        scrollTarget = scrollY = 0;
        Invalidate();
    }
}
