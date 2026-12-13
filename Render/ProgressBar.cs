using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>Полоса прогресса трека в разных стилях — общая для островка и превью в Notchpic.</summary>
public static class ProgressBar
{
    public static readonly string[] Names = { "Волна", "Линия", "Точки", "Столбики", "Комета", "Сердечки", "Неон", "Пульс", "Звёзды", "Бит" };

    // ---------------------------------------------------------------- «под бит»: громкость того, что играет
    static readonly float[] hist = new float[200];   // уровень по кадрам, новый — в head
    static readonly float[] kicks = new float[200];  // удары: сила удара в кадре, иначе 0
    static int head;
    static float lvl, avg, norm = 0.2f, kick;
    static long lastFeed, lastKick;

    /// <summary>Живой ли сейчас бит (в Floe Studio — нет, там рисуем как раньше).</summary>
    public static bool Live => Store.S.BeatSync && Environment.TickCount64 - lastFeed < 400;
    public static float Level => lvl;
    public static float Kick => kick;

    /// <summary>Островок каждый кадр передаёт пиковую громкость выхода.</summary>
    public static void Feed(float peak, float dt)
    {
        long now = Environment.TickCount64;
        dt = Math.Clamp(dt, 0.005f, 0.2f);
        lastFeed = now;
        // подстраиваемся под громкость: тихая и громкая музыка двигают полосу одинаково
        norm = Math.Max(0.04f, Math.Max(peak, norm * (1 - dt * 0.18f)));
        float v = Math.Clamp(peak / norm, 0, 1);
        lvl += (v - lvl) * (v > lvl ? 0.75f : Math.Min(1, dt * 7));
        avg += (v - avg) * Math.Min(1, dt * 1.4f);
        kick = Math.Max(0, kick - dt * 3.5f);
        float hit = 0;
        if (v > avg * 1.25f + 0.07f && now - lastKick > 190) { kick = 1; lastKick = now; hit = Math.Clamp(0.45f + v * 0.55f, 0, 1); }
        head = (head + 1) % hist.Length;
        hist[head] = lvl; kicks[head] = hit;
    }

    /// <summary>Уровень age кадров назад.</summary>
    static float H(int age) => hist[((head - age) % hist.Length + hist.Length) % hist.Length];
    static float K(int age) => kicks[((head - age) % kicks.Length + kicks.Length) % kicks.Length];
    static int Age(float px, float x, float pxPerFrame) => Math.Clamp((int)((px - x) / pxPerFrame), 0, hist.Length - 1);

    public static SKColor Color(SKColor text) => Store.S.ProgressColor switch { 1 => Themes.Accent, 2 => Themes.Album, _ => text };

    public static void Draw(SKCanvas c, SKRect bar, float by, float px, bool playing, float phase, float hv, SKColor text)
    {
        var col = Color(text);
        float th = Math.Clamp(Store.S.ProgressThickness, 2, 6);
        var rest = text.WithAlpha(50);
        bool live = playing && Live;
        switch (Store.S.ProgressStyle)
        {
            case 1: // линия
                Gfx.Line(c, bar.Left, by, bar.Right, by, rest, th);
                Gfx.Line(c, bar.Left, by, px, by, col, th);
                Gfx.Circle(c, px, by, th + 2 + 2 * hv + (live ? 3 * kick : 0), col);
                break;

            case 2: // точки, «дышат» в такт
                for (float x = bar.Left + th / 2; x <= bar.Right; x += th * 3.2f)
                {
                    bool done = x <= px;
                    float r = !(done && playing) ? th / 2 * 0.8f
                        : live ? th / 2 * (0.7f + 0.9f * H(Age(px, x, th * 1.2f)))
                        : th / 2 * (0.8f + 0.25f * (float)Math.Sin(x / 9 - phase));
                    Gfx.Circle(c, x, by, r, done ? col : rest);
                }
                Gfx.Circle(c, px, by, th + 1.5f + 2 * hv, col);
                break;

            case 3: // столбики, как эквалайзер
                for (float x = bar.Left; x <= bar.Right; x += th + 3)
                {
                    bool done = x <= px;
                    float k = !(playing && done) ? 0.35f
                        : live ? 0.25f + 0.75f * H(Age(px, x, (th + 3) * 0.5f))
                        : 0.5f + 0.5f * (float)Math.Abs(Math.Sin(x * 0.37 + phase * 0.9));
                    float h = 4 + 10 * k;
                    Gfx.Fill(c, new SKRect(x, by - h / 2, x + th, by + h / 2), th / 2, done ? col : rest);
                }
                break;

            case 4: // комета: светящаяся голова и хвост, тающий назад
            {
                Gfx.Line(c, bar.Left, by, bar.Right, by, rest, Math.Max(1.5f, th - 1));
                float tail = Math.Min(px - bar.Left, 90 + th * 10);
                using (var sh = SKShader.CreateLinearGradient(new SKPoint(px - tail, by), new SKPoint(px, by),
                    new[] { col.WithAlpha(0), Gfx.A(col) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
                using (var p = new SKPaint { IsAntialias = true, Shader = sh, StrokeWidth = th, StrokeCap = SKStrokeCap.Round, Style = SKPaintStyle.Stroke })
                    c.DrawLine(px - tail, by, px, by, p);
                float pulse = live ? 0.9f + 0.6f * kick + 0.3f * lvl : playing ? 1 + 0.25f * (float)Math.Sin(phase * 1.6) : 1;
                using (var glow = new SKPaint { IsAntialias = true, Color = Gfx.A(col.WithAlpha(150)), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4 + th) })
                    c.DrawCircle(px, by, (th + 3) * pulse, glow);
                Gfx.Circle(c, px, by, th * 0.9f + 1 + hv * 2, SKColors.White);
                // искры позади головы
                if (playing)
                    for (int i = 1; i <= 4; i++)
                    {
                        float sx = px - i * 9 - (phase * 7 % 9);
                        if (sx < bar.Left) break;
                        float sy = by + (float)Math.Sin(phase * 2 + i * 1.7) * (2 + th * 0.6f);
                        Gfx.Circle(c, sx, sy, Math.Max(0.6f, 1.6f - i * 0.3f), col.WithAlpha((byte)(200 - i * 40)));
                    }
                break;
            }

            case 5: // сердечки
            {
                float step = th * 4 + 6;
                int n = 0;
                for (float x = bar.Left + step / 2; x <= bar.Right; x += step, n++)
                {
                    bool done = x <= px;
                    float beat = !(done && playing) ? 1
                        : live ? 0.9f + 0.45f * H(Age(px, x, step * 0.35f))
                        : 1 + 0.18f * (float)Math.Max(0, Math.Sin(phase * 1.5 - n * 0.5));
                    Heart(c, x, by, (th + 2.5f) * beat, done ? col : rest);
                }
                break;
            }

            case 6: // неон: линия со свечением
            {
                Gfx.Line(c, bar.Left, by, bar.Right, by, rest, Math.Max(1.5f, th - 1));
                float flicker = live ? Math.Min(1, 0.45f + 0.55f * lvl + 0.3f * kick) : playing ? 0.85f + 0.15f * (float)Math.Sin(phase * 3.1) : 0.8f;
                using (var glow = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = th + 4, StrokeCap = SKStrokeCap.Round,
                    Color = Gfx.A(col.WithAlpha((byte)(140 * flicker))), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 5) })
                    c.DrawLine(bar.Left, by, px, by, glow);
                Gfx.Line(c, bar.Left, by, px, by, Gfx.Mix(col, SKColors.White, 0.55f), Math.Max(1.5f, th - 1));
                Gfx.Circle(c, px, by, th + 1.5f + hv * 2, Gfx.Mix(col, SKColors.White, 0.7f));
                break;
            }

            case 7: // пульс: линия кардиограммы, пики бегут вместе с музыкой
            {
                Gfx.Line(c, px, by, bar.Right, by, rest, Math.Max(1.5f, th - 1));
                using var path = new SKPath();
                path.MoveTo(bar.Left, by);
                float period = 46, off = playing ? phase * 9 % period : 0;
                float amp = (3 + th * 1.4f) * (live ? 0.45f + 0.9f * lvl : 1);
                for (float x = bar.Left; x <= px; x += 1.5f)
                {
                    float u = ((x - bar.Left + off) % period) / period;
                    float y = u < 0.40f ? 0 : u < 0.45f ? -amp * 0.35f * (u - 0.40f) / 0.05f
                            : u < 0.50f ? -amp * 0.35f + amp * 1.35f * (u - 0.45f) / 0.05f
                            : u < 0.56f ? amp - amp * 2.0f * (u - 0.50f) / 0.06f
                            : u < 0.62f ? -amp + amp * (u - 0.56f) / 0.06f : 0;
                    path.LineTo(x, by - y);
                }
                using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(1.5f, th - 1), StrokeJoin = SKStrokeJoin.Round, Color = Gfx.A(col) };
                c.DrawPath(path, p);
                Gfx.Circle(c, px, by, th + 1 + hv * 2, col);
                break;
            }

            case 9: // бит: ровная линия, на каждом ударе музыки — всплеск кардиограммы, и он уплывает назад
            {
                Gfx.Line(c, px, by, bar.Right, by, rest, Math.Max(1.5f, th - 1));
                float amp = 3 + th * 1.6f;
                const float speed = 2.2f;                    // пикселей за кадр
                using var path = new SKPath();
                path.MoveTo(bar.Left, by);
                if (live)
                {
                    for (float x = bar.Left; x <= px; x += 1.2f)
                    {
                        // ищем ближайший удар в пределах 16 пикселей — рисуем форму QRS
                        float y = 0;
                        int a0 = Age(px, x, speed);
                        for (int d = -7; d <= 7; d++)
                        {
                            int a = a0 + d; if (a < 0 || a >= hist.Length) continue;
                            float k = K(a); if (k <= 0) continue;
                            float u = (px - a * speed - x) / 16f + 0.5f;   // 0..1 — положение внутри всплеска
                            if (u < 0 || u > 1) continue;
                            float sp = u < 0.2f ? -0.3f * (u / 0.2f) : u < 0.4f ? -0.3f + 1.3f * ((u - 0.2f) / 0.2f)
                                     : u < 0.65f ? 1f - 1.8f * ((u - 0.4f) / 0.25f) : -0.8f + 0.8f * ((u - 0.65f) / 0.35f);
                            y = sp * amp * k;
                            break;
                        }
                        // лёгкая дрожь от громкости между ударами
                        y += (float)Math.Sin(x * 0.9 + phase * 3) * 0.6f * H(Age(px, x, speed));
                        path.LineTo(x, by - y);
                    }
                }
                else
                {
                    float period = 52, off = playing ? phase * 9 % period : 0;
                    for (float x = bar.Left; x <= px; x += 1.5f)
                    {
                        float u = ((x - bar.Left + off) % period) / period;
                        float y = u < 0.45f ? 0 : u < 0.5f ? amp * (u - 0.45f) / 0.05f : u < 0.56f ? amp - amp * 1.8f * (u - 0.5f) / 0.06f : u < 0.62f ? -amp * 0.8f + amp * 0.8f * (u - 0.56f) / 0.06f : 0;
                        path.LineTo(x, by - y);
                    }
                }
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(1.5f, th - 1), StrokeJoin = SKStrokeJoin.Round, Color = Gfx.A(col) })
                    c.DrawPath(path, p);
                Gfx.Circle(c, px, by, th + 1 + hv * 2 + (live ? 2.5f * kick : 0), col);
                break;
            }

            case 8: // звёзды: мерцают
            {
                float step = th * 4 + 6;
                int n = 0;
                for (float x = bar.Left + step / 2; x <= bar.Right; x += step, n++)
                {
                    bool done = x <= px;
                    float tw = !(done && playing) ? 0.75f
                        : live ? 0.65f + 0.55f * H(Age(px, x, step * 0.35f))
                        : 0.75f + 0.25f * (float)Math.Sin(phase * 2.3 + n * 1.9);
                    Star(c, x, by, (th + 2.8f) * tw, done ? col : rest);
                }
                break;
            }

            default: // волна
            {
                float amp = playing ? 1 + th * 0.75f : 0.6f;
                using (var wave = new SKPath())
                {
                    wave.MoveTo(bar.Left, by);
                    for (float xx = bar.Left; xx <= px; xx += 2)
                    {
                        float a = live ? 0.4f + th * 1.5f * H(Age(px, xx, 1.6f)) : amp;
                        wave.LineTo(xx, by + (float)Math.Sin((xx - bar.Left) / 16f * Math.PI * 2 - phase) * a);
                    }
                    using var wp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = th, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(col) };
                    c.DrawPath(wave, wp);
                }
                Gfx.Line(c, px + 4, by, bar.Right, by, rest, th);
                Gfx.Fill(c, new SKRect(px - 2, by - 8, px + 2, by + 8), 2, col);
                if (hv > 0.01f) Gfx.Circle(c, px, by, 5 * hv, col);
                break;
            }
        }
    }

    static void Heart(SKCanvas c, float cx, float cy, float s, SKColor col)
    {
        using var p = new SKPath();
        float w = s, h = s * 0.9f;
        p.MoveTo(cx, cy + h * 0.55f);
        p.CubicTo(cx - w * 1.1f, cy - h * 0.1f, cx - w * 0.55f, cy - h * 0.95f, cx, cy - h * 0.35f);
        p.CubicTo(cx + w * 0.55f, cy - h * 0.95f, cx + w * 1.1f, cy - h * 0.1f, cx, cy + h * 0.55f);
        p.Close();
        Gfx.Path(c, p, col);
    }

    static void Star(SKCanvas c, float cx, float cy, float r, SKColor col)
    {
        using var p = new SKPath();
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5;
            float rr = i % 2 == 0 ? r : r * 0.45f;
            float x = cx + (float)Math.Cos(a) * rr, y = cy + (float)Math.Sin(a) * rr;
            if (i == 0) p.MoveTo(x, y); else p.LineTo(x, y);
        }
        p.Close();
        Gfx.Path(c, p, col);
    }
}
