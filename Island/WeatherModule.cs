using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>
/// Вкладка «Погода»: сейчас, по часам или на неделю, ветер, влажность, давление, солнце, осадки и УФ-индекс.
/// </summary>
public sealed class WeatherModule : ModuleBase
{
    public override string Id => "weather";
    public override string Glyph => "";
    public override string Name => "Погода";
    public override bool Ticking => true;   // снежинки на большой карточке

    static WeatherDetails W => AppHost.WeatherFull;
    bool week;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

    public override void Shown() { base.Shown(); _ = W.RefreshAsync(); }

    static readonly SKColor Blue = new(120, 190, 255), Purple = new(150, 140, 255), Sun = new(255, 196, 70);

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        Push(c, 0, a);
        if (!W.Ok)
        {
            Gfx.Text(c, W.Error.Length > 0 ? W.Error : "Загружаю погоду…", a, 13, t.Dim, false, Align.Center);
            if (W.Error.Length > 0) ui.Add(a, "wretry", () => _ = W.RefreshAsync(true));
            Pop(c);
            return;
        }
        float gap = 8;
        float lw = Math.Max(150, a.Width * 0.32f);
        var left = R(a.Left, a.Top, lw, a.Height);
        BigCard(c, ui, left);

        float rx = left.Right + gap, rw = a.Right - rx;
        float stripH = Math.Min(70, a.Height * 0.28f);
        var strip = R(rx, a.Top, rw, stripH);
        Strip(c, ui, strip);

        float gy = strip.Bottom + gap;
        float cw = (rw - gap * 2) / 3, ch = (a.Bottom - gy - gap) / 2;
        var cells = new SKRect[6];
        for (int i = 0; i < 6; i++) cells[i] = R(rx + (i % 3) * (cw + gap), gy + (i / 3) * (ch + gap), cw, ch);
        Wind(c, cells[0]); Humidity(c, cells[1]); Pressure(c, cells[2]);
        SunCard(c, cells[3]); Precip(c, cells[4]); UvCard(c, cells[5]);
        Pop(c);
    }

    // ---------- большая карточка ----------
    void BigCard(SKCanvas c, UiState ui, SKRect r)
    {
        var t = T;
        // фон по погоде: снег/дождь — голубовато-серый, ясно днём — синий, ночью — тёмно-синий
        SKColor top, bot;
        bool snow = W.Code is >= 71 and <= 77 or 85 or 86, rain = W.Code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95;
        if (!W.IsDay) { top = new SKColor(40, 52, 96); bot = new SKColor(22, 26, 52); }
        else if (snow || rain || W.Code >= 3) { top = new SKColor(108, 124, 160); bot = new SKColor(78, 92, 128); }
        else { top = new SKColor(70, 140, 235); bot = new SKColor(40, 96, 200); }
        using (var p = new SKPath())
        {
            p.AddRoundRect(new SKRoundRect(r, 16, 16));
            using var sh = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom), new[] { Gfx.A(top), Gfx.A(bot) }, null, SKShaderTileMode.Clamp);
            using var paint = new SKPaint { IsAntialias = true, Shader = sh };
            c.DrawPath(p, paint);
            // падающий снег или капли
            if (snow || rain)
            {
                c.Save(); c.ClipPath(p, SKClipOperation.Intersect, true);
                double tt = clock.Elapsed.TotalSeconds;
                for (int i = 0; i < 18; i++)
                {
                    float x = r.Left + (float)((i * 37.3) % r.Width);
                    float fy = r.Top + (float)((tt * (snow ? 14 : 60) + i * 29) % r.Height);
                    x += snow ? (float)Math.Sin(tt * 1.3 + i) * 4 : 0;
                    if (snow) Gfx.Circle(c, x, fy, 1.3f + (i % 3) * 0.4f, SKColors.White.WithAlpha(170));
                    else Gfx.Line(c, x, fy, x - 1.5f, fy + 6, SKColors.White.WithAlpha(110), 1.2f);
                }
                c.Restore();
            }
        }
        var white = new SKColor(255, 255, 255);
        var dim = new SKColor(225, 232, 245);
        Gfx.Icon(c, "", R(r.Left + 12, r.Top + 10, 14, 18), 11, white);
        Gfx.Text(c, W.City, R(r.Left + 28, r.Top + 10, r.Width - 64, 18), 13, white, true);
        ui.IconButton(c, "wref", R(r.Right - 32, r.Top + 6, 24, 24), "", 10, white, SKColors.Transparent, () => _ = W.RefreshAsync(true));
        Gfx.Emoji(c, W.Emoji, R(r.Left + 10, r.Top + 32, 44, 40), 30);
        float big = r.Height > 220 ? 44 : 36;
        Gfx.Text(c, $"{Math.Round(W.Temp):0}°", R(r.Left + 12, r.Top + 70, r.Width - 24, big + 6), big, white, true);
        float y = r.Top + 74 + big;
        Gfx.Text(c, W.Text, R(r.Left + 12, y, r.Width - 24, 18), 13, white, true); y += 18;
        Gfx.Text(c, $"Ощущается как {Math.Round(W.Feels):0}°", R(r.Left + 12, y, r.Width - 24, 16), 11, dim); y += 15;
        if (W.Days.Count > 0) Gfx.Text(c, $"Сегодня {Math.Round(W.Days[0].Min):0}°…{Math.Round(W.Days[0].Max):0}°", R(r.Left + 12, y, r.Width - 24, 16), 11, dim);
        if (W.Nowcast.Length > 0 && r.Bottom - y > 60)
        {
            var nb = R(r.Left + 8, r.Bottom - 48, r.Width - 16, 40);
            Gfx.Fill(c, nb, 10, new SKColor(255, 255, 255, 40));
            Gfx.Wrapped(c, W.Nowcast, R(nb.Left + 10, nb.Top + 6, nb.Width - 20, nb.Height - 8), 11, white, false, 2);
        }
    }

    // ---------- по часам / на неделю ----------
    void Strip(SKCanvas c, UiState ui, SKRect r)
    {
        var t = T;
        Gfx.Fill(c, r, 14, t.Card);
        float tw = 54;
        var tog = R(r.Right - tw - 6, r.Top + 6, tw, r.Height - 12);
        Gfx.Fill(c, tog, 10, t.CardHover.WithAlpha(120));
        var h1 = R(tog.Left + 3, tog.Top + 3, tog.Width - 6, tog.Height / 2 - 4);
        var h2 = R(tog.Left + 3, tog.MidY + 1, tog.Width - 6, tog.Height / 2 - 4);
        Gfx.Fill(c, week ? h2 : h1, 8, t.CardHover);
        Gfx.Text(c, "Часы", h1, 11, week ? t.Dim : t.Text, !week, Align.Center);
        Gfx.Text(c, "Неделя", h2, 11, week ? t.Text : t.Dim, week, Align.Center);
        ui.Add(h1, "whours", () => week = false); ui.Add(h2, "wweek", () => week = true);

        var area = R(r.Left + 6, r.Top + 4, tog.Left - r.Left - 12, r.Height - 8);
        int n = week ? Math.Min(7, W.Days.Count) : Math.Min(Math.Max(5, (int)(area.Width / 48)), W.Hours.Count);
        if (n == 0) return;
        float cw = area.Width / n;
        for (int i = 0; i < n; i++)
        {
            var col = R(area.Left + i * cw, area.Top, cw, area.Height);
            float yy = col.Top;
            if (week)
            {
                var d = W.Days[i];
                string name = i == 0 ? "Сег." : d.D.ToString("ddd", new System.Globalization.CultureInfo("ru-RU"));
                Gfx.Text(c, name, R(col.Left, yy, col.Width, 14), 10.5f, t.Dim, false, Align.Center);
                Gfx.Emoji(c, WeatherService.Describe(d.Code, true).Item1, R(col.Left, yy + 13, col.Width, 20), 14);
                Gfx.Text(c, $"{Math.Round(d.Max):0}°", R(col.Left, yy + 33, col.Width, 14), 11.5f, t.Text, true, Align.Center);
                Gfx.Text(c, $"{Math.Round(d.Min):0}°", R(col.Left, yy + 46, col.Width, 12), 10, t.Dim, false, Align.Center);
            }
            else
            {
                var h = W.Hours[i];
                Gfx.Text(c, i == 0 ? "Сейчас" : h.T.ToString("HH:mm"), R(col.Left, yy, col.Width, 14), 10.5f, t.Dim, false, Align.Center);
                Gfx.Emoji(c, WeatherService.Describe(h.Code, h.Day).Item1, R(col.Left, yy + 13, col.Width, 20), 14);
                Gfx.Text(c, $"{Math.Round(h.Temp):0}°", R(col.Left, yy + 33, col.Width, 14), 11.5f, t.Text, true, Align.Center);
                if (h.Precip > 0) Gfx.Text(c, $"{h.Precip:0.0} мм", R(col.Left, yy + 46, col.Width, 12), 9.5f, Blue, false, Align.Center);
            }
        }
    }

    // ---------- карточки ----------
    void Card(SKCanvas c, SKRect r, string title)
    {
        var t = T;
        Gfx.Fill(c, r, 14, t.Card);
        Gfx.Text(c, title, R(r.Left + 10, r.Top + 6, r.Width - 20, 13), 9.5f, t.Dim, true);
    }

    void Wind(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "ВЕТЕР");
        float rad = Math.Min(r.Height - 30, r.Width * 0.38f) / 2;
        float cx = r.Left + 12 + rad, cy = r.Top + 22 + rad;
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, Color = Gfx.A(t.Dim) })
            c.DrawCircle(cx, cy, rad, p);
        Gfx.Text(c, "С", R(cx - 6, cy - rad - 1, 12, 10), 7.5f, t.Dim, true, Align.Center);
        // стрелка — куда дует ветер (откуда + 180°)
        double ang = (W.WindDir + 180) * Math.PI / 180;
        float ax = cx + (float)Math.Sin(ang) * (rad - 3), ay = cy - (float)Math.Cos(ang) * (rad - 3);
        Gfx.Line(c, cx - (ax - cx) * 0.6f, cy - (ay - cy) * 0.6f, ax, ay, t.Text, 2);
        Gfx.Circle(c, ax, ay, 2.6f, t.Text);
        float tx = cx + rad + 8;
        Gfx.Text(c, $"{Math.Round(W.WindSpeed):0} м/с", R(tx, cy - 12, r.Right - tx - 6, 16), 13, t.Text, true);
        Gfx.Text(c, WeatherDetails.WindName(W.WindDir), R(tx, cy + 4, r.Right - tx - 6, 13), 9.5f, t.Dim);
    }

    void Humidity(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "ВЛАЖНОСТЬ");
        Gfx.Text(c, $"{Math.Round(W.Humidity):0}%", R(r.Left + 10, r.Top + 22, r.Width - 20, 22), 18, t.Text, true);
        var bar = R(r.Left + 10, r.Top + 48, r.Width - 20, 5);
        Gfx.Fill(c, bar, 2.5f, t.CardHover);
        Gfx.Fill(c, R(bar.Left, bar.Top, bar.Width * (float)Math.Clamp(W.Humidity / 100, 0.03, 1), bar.Height), 2.5f, new SKColor(110, 220, 180));
        if (r.Height > 66) Gfx.Text(c, $"Точка росы {Math.Round(W.DewPoint):0}°", R(r.Left + 10, r.Bottom - 18, r.Width - 20, 13), 9.5f, t.Dim);
    }

    void Pressure(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "ДАВЛЕНИЕ");
        float rad = Math.Min(r.Height - 34, r.Width * 0.36f) / 2;
        float cx = r.Left + 12 + rad, cy = r.Top + 26 + rad;
        // шкала 720–790 мм
        float k = (float)Math.Clamp((W.Pressure - 720) / 70, 0, 1);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 4, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(t.CardHover) })
        {
            var box = new SKRect(cx - rad, cy - rad, cx + rad, cy + rad);
            c.DrawArc(box, 135, 270, false, p);
            p.Color = Gfx.A(Purple);
            c.DrawArc(box, 135, Math.Max(4, 270 * k), false, p);
        }
        double ang = (135 + 270 * k) * Math.PI / 180;
        Gfx.Line(c, cx, cy, cx + (float)Math.Cos(ang) * (rad - 4), cy + (float)Math.Sin(ang) * (rad - 4), t.Text, 1.6f);
        float tx = cx + rad + 8;
        Gfx.Text(c, $"{Math.Round(W.Pressure):0}", R(tx, cy - 14, r.Right - tx - 6, 18), 14, t.Text, true);
        Gfx.Text(c, "мм рт. ст.", R(tx, cy + 3, r.Right - tx - 6, 12), 9, t.Dim);
        string trend = W.PressureFalling ? "↓ падает" : W.PressureRising ? "↑ растёт" : "стабильно";
        if (r.Height > 66) Gfx.Text(c, trend, R(r.Left + 10, r.Bottom - 18, r.Width - 20, 13), 9.5f, t.Dim);
    }

    void SunCard(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "СОЛНЦЕ");
        if (W.Days.Count == 0) return;
        var d = W.Days[0];
        var arc = R(r.Left + 14, r.Top + 24, r.Width - 28, (r.Height - 44) * 2);
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.4f, PathEffect = SKPathEffect.CreateDash(new[] { 3f, 3f }, 0), Color = Gfx.A(Sun.WithAlpha(150)) })
            c.DrawArc(arc, 180, 180, false, p);
        double span = (d.Sunset - d.Sunrise).TotalMinutes;
        double k = span > 0 ? Math.Clamp((DateTime.Now - d.Sunrise).TotalMinutes / span, 0, 1) : 0.5;
        double ang = Math.PI * (1 - k);
        float sx = arc.MidX + (float)Math.Cos(ang) * arc.Width / 2, sy = arc.MidY - (float)Math.Sin(ang) * arc.Height / 2;
        bool up = DateTime.Now > d.Sunrise && DateTime.Now < d.Sunset;
        Gfx.Circle(c, sx, sy, 4.5f, up ? Sun : t.Dim);
        Gfx.Text(c, "↑ " + d.Sunrise.ToString("H:mm"), R(r.Left + 10, r.Bottom - 18, r.Width / 2 - 10, 13), 9.5f, t.Dim);
        Gfx.Text(c, "↓ " + d.Sunset.ToString("H:mm"), R(r.MidX, r.Bottom - 18, r.Width / 2 - 10, 13), 9.5f, t.Dim, false, Align.Right);
    }

    void Precip(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "ОСАДКИ");
        Gfx.Text(c, $"{W.PrecipToday:0.#} мм", R(r.Left + 10, r.Top + 20, r.Width - 20, 18), 14, t.Text, true);
        Gfx.Text(c, "за сутки", R(r.Left + 10 + Gfx.Measure($"{W.PrecipToday:0.#} мм", 14, true) + 6, r.Top + 23, 60, 14), 9.5f, t.Dim);
        var g = R(r.Left + 10, r.Top + 42, r.Width - 20, r.Height - 50);
        var v = W.Precip24;
        if (v.Count == 0 || g.Height < 6) return;
        double max = Math.Max(1, v.Max());
        float bw = g.Width / v.Count;
        for (int i = 0; i < v.Count; i++)
        {
            float h = (float)(v[i] / max) * g.Height;
            if (v[i] > 0) Gfx.Fill(c, R(g.Left + i * bw + 0.5f, g.Bottom - Math.Max(2, h), Math.Max(1.5f, bw - 1.5f), Math.Max(2, h)), 1, Blue);
            else Gfx.Fill(c, R(g.Left + i * bw + 0.5f, g.Bottom - 1.5f, Math.Max(1.5f, bw - 1.5f), 1.5f), 0.7f, t.CardHover);
        }
    }

    void UvCard(SKCanvas c, SKRect r)
    {
        var t = T;
        Card(c, r, "УФ-ИНДЕКС");
        Gfx.Text(c, $"{Math.Round(W.Uv):0}", R(r.Left + 10, r.Top + 20, 30, 22), 18, t.Text, true);
        Gfx.Text(c, WeatherDetails.UvName(W.Uv), R(r.Left + 10 + Gfx.Measure($"{Math.Round(W.Uv):0}", 18, true) + 6, r.Top + 26, r.Width - 50, 14), 10, t.Dim);
        var bar = R(r.Left + 10, r.Top + 50, r.Width - 20, 5);
        using (var sh = SKShader.CreateLinearGradient(new SKPoint(bar.Left, 0), new SKPoint(bar.Right, 0),
            new[] { Gfx.A(new SKColor(90, 200, 120)), Gfx.A(new SKColor(250, 210, 80)), Gfx.A(new SKColor(250, 120, 60)), Gfx.A(new SKColor(200, 90, 220)) }, null, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { IsAntialias = true, Shader = sh })
            c.DrawRoundRect(bar, 2.5f, 2.5f, p);
        float k = (float)Math.Clamp(W.Uv / 11, 0, 1);
        Gfx.Circle(c, bar.Left + bar.Width * k, bar.MidY, 4.5f, SKColors.White);
        if (r.Height > 66 && W.Days.Count > 1) Gfx.Text(c, $"Завтра до {Math.Round(W.Days[1].Uv):0}", R(r.Left + 10, r.Bottom - 18, r.Width - 20, 13), 9.5f, t.Dim);
    }
}
