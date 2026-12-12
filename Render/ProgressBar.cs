using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>Полоса прогресса трека в разных стилях — общая для островка и превью в Notchpic.</summary>
public static class ProgressBar
{
    public static readonly string[] Names = { "Волна", "Линия", "Точки", "Столбики", "Комета", "Сердечки", "Неон", "Пульс", "Звёзды" };

    public static SKColor Color(SKColor text) => Store.S.ProgressColor switch { 1 => Themes.Accent, 2 => Themes.Album, _ => text };

    public static void Draw(SKCanvas c, SKRect bar, float by, float px, bool playing, float phase, float hv, SKColor text)
    {
        var col = Color(text);
        float th = Math.Clamp(Store.S.ProgressThickness, 2, 6);
        var rest = text.WithAlpha(50);
        switch (Store.S.ProgressStyle)
        {
            case 1: // линия
                Gfx.Line(c, bar.Left, by, bar.Right, by, rest, th);
                Gfx.Line(c, bar.Left, by, px, by, col, th);
                Gfx.Circle(c, px, by, th + 2 + 2 * hv, col);
                break;

            case 2: // точки, «дышат» в такт
                for (float x = bar.Left + th / 2; x <= bar.Right; x += th * 3.2f)
                {
                    bool done = x <= px;
                    float r = done && playing ? th / 2 * (0.8f + 0.25f * (float)Math.Sin(x / 9 - phase)) : th / 2 * 0.8f;
                    Gfx.Circle(c, x, by, r, done ? col : rest);
                }
                Gfx.Circle(c, px, by, th + 1.5f + 2 * hv, col);
                break;

            case 3: // столбики, как эквалайзер
                for (float x = bar.Left; x <= bar.Right; x += th + 3)
                {
                    bool done = x <= px;
                    float k = playing && done ? 0.5f + 0.5f * (float)Math.Abs(Math.Sin(x * 0.37 + phase * 0.9)) : 0.35f;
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
                float pulse = playing ? 1 + 0.25f * (float)Math.Sin(phase * 1.6) : 1;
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
                    float beat = done && playing ? 1 + 0.18f * (float)Math.Max(0, Math.Sin(phase * 1.5 - n * 0.5)) : 1;
                    Heart(c, x, by, (th + 2.5f) * beat, done ? col : rest);
                }
                break;
            }

            case 6: // неон: линия со свечением
            {
                Gfx.Line(c, bar.Left, by, bar.Right, by, rest, Math.Max(1.5f, th - 1));
                float flicker = playing ? 0.85f + 0.15f * (float)Math.Sin(phase * 3.1) : 0.8f;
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
                float amp = 3 + th * 1.4f;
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

            case 8: // звёзды: мерцают
            {
                float step = th * 4 + 6;
                int n = 0;
                for (float x = bar.Left + step / 2; x <= bar.Right; x += step, n++)
                {
                    bool done = x <= px;
                    float tw = done && playing ? 0.75f + 0.25f * (float)Math.Sin(phase * 2.3 + n * 1.9) : 0.75f;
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
                        wave.LineTo(xx, by + (float)Math.Sin((xx - bar.Left) / 16f * Math.PI * 2 - phase) * amp);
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
