using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>Токены темы: всё, что определяет внешний вид острова и панели.</summary>
public sealed class Tokens
{
    public string Id, Name;
    public SKColor Bg, Text, Dim, Card, CardHover, Border, Shadow, Glow;
    public bool Glass, Light, Highlight, AlbumGlow;
    public float ShadowSigma = 10, GlowSigma = 0;
}

public static class Themes
{
    public static readonly string[] Ids = { "obsidian", "pureblack", "graphite", "midnight", "glass", "candy", "white", "mint", "lavender", "rose", "album" };
    public static readonly string[] Names =
    {
        "Обсидиан — матовый чёрный", "Чистый чёрный — для OLED", "Графит — мягкий тёмно-серый", "Полночь — глубокий синий",
        "Жидкое стекло — прозрачное с бликом", "Карамельное стекло — тёплое прозрачное", "Белый — светлая тема", "Мята — свежая пастель",
        "Лаванда — пастель", "Роза — тёплая пастель", "Цвет обложки — подсветка от музыки"
    };

    /// <summary>Акцент «как у темы»: цвет обложки, пастельный цвет темы или акцентный цвет Windows.</summary>
    static SKColor ThemeAccent(string id) => id switch
    {
        "album" => Album,
        "lavender" => new SKColor(155, 123, 234),
        "rose" => new SKColor(231, 115, 143),
        "mint" => new SKColor(47, 195, 154),
        "midnight" => new SKColor(94, 139, 255),
        "candy" => new SKColor(255, 128, 170),
        _ => WindowsAccent()
    };

    static SKColor WindowsAccent()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
                return new SKColor((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
        }
        catch { }
        return new SKColor(10, 132, 255);
    }

    public static Tokens Current { get; private set; } = Build("obsidian", new SKColor(48, 209, 88));
    public static SKColor Accent = new(10, 132, 255);
    public static SKColor AccentText = SKColors.White;
    public static SKColor Album = new(48, 209, 88);

    public static void Apply()
    {
        var s = Store.S;
        Accent = string.Equals(s.Accent, "theme", StringComparison.OrdinalIgnoreCase) ? ThemeAccent(s.Theme) : Hex(s.Accent, new SKColor(10, 132, 255));
        double lum = 0.299 * Accent.Red + 0.587 * Accent.Green + 0.114 * Accent.Blue;
        AccentText = lum > 170 ? new SKColor(20, 20, 20) : SKColors.White;
        Current = Build(s.Theme, Album);
        Gfx.SetFont(s.Font);
    }

    public static Tokens Build(string id, SKColor album)
    {
        var s = Store.S;
        var t = new Tokens { Id = id };
        switch (id)
        {
            case "pureblack":
                t.Bg = SKColors.Black; t.Border = new SKColor(255, 255, 255, 18);
                Dark(t, new SKColor(22, 22, 24), new SKColor(36, 36, 40)); break;
            case "graphite":
                t.Bg = new SKColor(43, 47, 54); t.Border = new SKColor(255, 255, 255, 26);
                Dark(t, new SKColor(53, 58, 66), new SKColor(66, 72, 82)); t.Dim = new SKColor(152, 164, 182); break;
            case "glass":
                t.Glass = true; t.Highlight = true;
                // тонировка стекла: даже на максимуме остаётся прозрачной, иначе стекла не видно
                t.Bg = new SKColor(16, 16, 22, (byte)(255 * (0.06f + 0.6f * Math.Clamp((s.GlassOpacity - 0.2f) / 0.8f, 0f, 1f)))); t.Border = new SKColor(255, 255, 255, 56);
                Dark(t, new SKColor(255, 255, 255, 22), new SKColor(255, 255, 255, 38));
                t.Glow = new SKColor(170, 180, 255, 60); t.GlowSigma = 14; break;
            case "midnight":
                t.Bg = new SKColor(13, 18, 38); t.Border = new SKColor(120, 150, 255, 40);
                Dark(t, new SKColor(24, 31, 58), new SKColor(34, 43, 78)); t.Dim = new SKColor(150, 162, 200); break;
            case "candy":
                t.Glass = true; t.Highlight = true;
                t.Bg = new SKColor(60, 18, 40, (byte)(255 * (0.08f + 0.55f * Math.Clamp((s.GlassOpacity - 0.2f) / 0.8f, 0f, 1f)))); t.Border = new SKColor(255, 200, 225, 70);
                Dark(t, new SKColor(255, 220, 235, 26), new SKColor(255, 220, 235, 44));
                t.Glow = new SKColor(255, 140, 190, 70); t.GlowSigma = 14; break;
            case "mint":
                t.Light = true; t.Bg = new SKColor(226, 246, 238); t.Border = new SKColor(20, 110, 80, 30);
                Light(t, new SKColor(255, 255, 255, 190), new SKColor(255, 255, 255, 240)); t.Text = new SKColor(18, 58, 46); t.Dim = new SKColor(84, 128, 112); break;
            case "white":
                t.Light = true; t.Bg = new SKColor(250, 250, 252); t.Border = new SKColor(0, 0, 0, 22);
                Light(t, new SKColor(238, 238, 242), new SKColor(226, 226, 232)); break;
            case "lavender":
                t.Light = true; t.Bg = new SKColor(236, 229, 248); t.Border = new SKColor(80, 50, 140, 30);
                Light(t, new SKColor(255, 255, 255, 190), new SKColor(255, 255, 255, 240)); t.Text = new SKColor(40, 28, 70); t.Dim = new SKColor(110, 96, 140); break;
            case "rose":
                t.Light = true; t.Bg = new SKColor(250, 228, 232); t.Border = new SKColor(140, 40, 70, 30);
                Light(t, new SKColor(255, 255, 255, 190), new SKColor(255, 255, 255, 240)); t.Text = new SKColor(70, 24, 40); t.Dim = new SKColor(150, 96, 112); break;
            case "album":
                t.AlbumGlow = true; t.Highlight = true;
                t.Bg = new SKColor(9, 9, 11); t.Border = album.WithAlpha(90);
                Dark(t, new SKColor(24, 24, 27), new SKColor(39, 39, 42));
                t.Glow = album.WithAlpha(150); t.GlowSigma = 16; break;
            default:
                t.Bg = new SKColor(9, 9, 11); t.Border = new SKColor(255, 255, 255, 26);
                Dark(t, new SKColor(24, 24, 27), new SKColor(39, 39, 42)); break;
        }
        t.Shadow = new SKColor(0, 0, 0, (byte)(t.Light ? 50 : 90));
        return t;
    }

    static void Dark(Tokens t, SKColor card, SKColor hover)
    {
        t.Text = SKColors.White; t.Dim = new SKColor(161, 161, 170); t.Card = card; t.CardHover = hover;
    }

    static void Light(Tokens t, SKColor card, SKColor hover)
    {
        t.Text = new SKColor(24, 24, 27); t.Dim = new SKColor(110, 110, 120); t.Card = card; t.CardHover = hover;
    }

    public static SKColor Hex(string s, SKColor fallback)
    {
        try
        {
            s = (s ?? "").TrimStart('#');
            if (s.Length == 6) s = "FF" + s;
            uint v = Convert.ToUInt32(s, 16);
            return new SKColor((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24));
        }
        catch { return fallback; }
    }

#if !NOTCHPIC
    public static SKColor FromWin(Windows.UI.Color c) => new(c.R, c.G, c.B, c.A);
#endif
}

public enum Align { Left, Center, Right }

/// <summary>Рисование: текст с многоточием, иконки-глифы, скругления, картинки. Всё в DIP.</summary>
public static class Gfx
{
    public static float Alpha = 1f;
    static SKTypeface regular, semibold, icons, emoji;
    static string fontFamily = "";
    static readonly SKPaint fillP = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    static readonly SKPaint strokeP = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };
    static readonly SKPaint textP = new() { IsAntialias = true, SubpixelText = true, LcdRenderText = false };
    static readonly SKPaint imgP = new() { IsAntialias = true, FilterQuality = SKFilterQuality.High };

    public static void SetFont(string family)
    {
        if (family == fontFamily && regular != null) return;
        fontFamily = family;
        // встроенные шрифты (Inter, Manrope, Nunito, Roboto, Noto Sans, Geist) лежат рядом с программой
        string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
        string baseName = (family ?? "").Replace(" ", "");
        string reg = System.IO.Path.Combine(dir, baseName + "-Regular.ttf"), sb = System.IO.Path.Combine(dir, baseName + "-SemiBold.ttf");
        if (baseName.Length > 0 && File.Exists(reg))
        {
            regular = SKTypeface.FromFile(reg) ?? SKTypeface.Default;
            semibold = File.Exists(sb) ? SKTypeface.FromFile(sb) ?? regular : regular;
        }
        else
        {
            regular = SKTypeface.FromFamilyName(string.IsNullOrWhiteSpace(family) ? "Segoe UI" : family, SKFontStyle.Normal) ?? SKTypeface.Default;
            semibold = SKTypeface.FromFamilyName(string.IsNullOrWhiteSpace(family) ? "Segoe UI" : family, new SKFontStyle(SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)) ?? regular;
        }
        if (icons == null)
        {
            icons = SKTypeface.FromFamilyName("Segoe Fluent Icons");
            if (icons == null || icons.FamilyName != "Segoe Fluent Icons") icons = SKTypeface.FromFamilyName("Segoe MDL2 Assets");
            emoji = SKTypeface.FromFamilyName("Segoe UI Emoji");
        }
    }

    public static SKColor A(SKColor c, float extra = 1f) => c.WithAlpha((byte)Math.Clamp(c.Alpha * Alpha * extra, 0, 255));

    public static SKColor Mix(SKColor a, SKColor b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return new SKColor((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));
    }

    public static void Fill(SKCanvas c, SKRect r, float radius, SKColor col)
    {
        if (col.Alpha == 0 || Alpha <= 0.004f) return;
        fillP.Color = A(col); fillP.Shader = null; fillP.MaskFilter = null;
        if (radius <= 0) c.DrawRect(r, fillP); else c.DrawRoundRect(r, radius, radius, fillP);
    }

    public static void Stroke(SKCanvas c, SKRect r, float radius, SKColor col, float width = 1f)
    {
        if (col.Alpha == 0 || Alpha <= 0.004f) return;
        strokeP.Color = A(col); strokeP.StrokeWidth = width; strokeP.PathEffect = null;
        c.DrawRoundRect(r, radius, radius, strokeP);
    }

    public static void Dashed(SKCanvas c, SKRect r, float radius, SKColor col, float width = 1.5f)
    {
        strokeP.Color = A(col); strokeP.StrokeWidth = width;
        using var fx = SKPathEffect.CreateDash(new[] { 6f, 4f }, 0);
        strokeP.PathEffect = fx;
        c.DrawRoundRect(r, radius, radius, strokeP);
        strokeP.PathEffect = null;
    }

    public static void Circle(SKCanvas c, float cx, float cy, float r, SKColor col)
    {
        if (col.Alpha == 0) return;
        fillP.Color = A(col); fillP.Shader = null; fillP.MaskFilter = null;
        c.DrawCircle(cx, cy, r, fillP);
    }

    public static void Ring(SKCanvas c, float cx, float cy, float r, float width, float progress, SKColor track, SKColor col)
    {
        strokeP.StrokeWidth = width; strokeP.StrokeCap = SKStrokeCap.Round; strokeP.PathEffect = null;
        strokeP.Color = A(track);
        c.DrawCircle(cx, cy, r, strokeP);
        if (progress > 0.001f)
        {
            strokeP.Color = A(col);
            using var p = new SKPath();
            p.AddArc(new SKRect(cx - r, cy - r, cx + r, cy + r), -90, 360 * Math.Clamp(progress, 0, 1));
            c.DrawPath(p, strokeP);
        }
        strokeP.StrokeCap = SKStrokeCap.Butt;
    }

    public static void Path(SKCanvas c, SKPath p, SKColor col)
    {
        fillP.Color = A(col); fillP.Shader = null; fillP.MaskFilter = null;
        c.DrawPath(p, fillP);
    }

    public static void Line(SKCanvas c, float x0, float y0, float x1, float y1, SKColor col, float w = 1)
    {
        strokeP.Color = A(col); strokeP.StrokeWidth = w; strokeP.PathEffect = null;
        c.DrawLine(x0, y0, x1, y1, strokeP);
    }

    public static float Measure(string s, float size, bool bold = false)
    {
        s = L.T(s);
        textP.Typeface = bold ? semibold : regular; textP.TextSize = size * FontScale;
        return textP.MeasureText(s ?? "");
    }

    /// <summary>Текст в прямоугольнике: по вертикали — по центру, обрезка многоточием.</summary>
    /// <summary>Масштаб шрифта из настроек (0.8–1.2).</summary>
    public static float FontScale = 1f;

    public static void Text(SKCanvas c, string s, SKRect box, float size, SKColor col, bool bold = false, Align align = Align.Left)
    {
        if (string.IsNullOrEmpty(s) || col.Alpha == 0 || Alpha <= 0.004f) return;
        s = L.T(s);
        textP.Typeface = HasEmoji(s) && !bold ? regular : (bold ? semibold : regular);
        textP.TextSize = size * FontScale;
        textP.Color = A(col);
        string t = Fit(s, box.Width);
        float w = textP.MeasureText(t);
        float x = align == Align.Left ? box.Left : align == Align.Center ? box.MidX - w / 2 : box.Right - w;
        var fm = textP.FontMetrics;
        float y = box.MidY - (fm.Ascent + fm.Descent) / 2;
        c.DrawText(t, x, y, textP);
    }

    static bool HasEmoji(string s)
    {
        foreach (char ch in s) if (char.IsSurrogate(ch)) return true;
        return false;
    }

    static string Fit(string s, float maxW)
    {
        if (maxW <= 0 || textP.MeasureText(s) <= maxW) return s;
        const string ell = "…";
        float ew = textP.MeasureText(ell);
        long n = textP.BreakText(s, Math.Max(0, maxW - ew));
        if (n <= 0) return ell;
        return s.Substring(0, (int)Math.Min(n, s.Length)).TrimEnd() + ell;
    }

    /// <summary>Несколько строк с переносом по словам (для текстов песен и уведомлений).</summary>
    public static void Wrapped(SKCanvas c, string s, SKRect box, float size, SKColor col, bool bold = false, int maxLines = 2)
    {
        if (string.IsNullOrEmpty(s)) return;
        s = L.T(s);
        textP.Typeface = bold ? semibold : regular; textP.TextSize = size * FontScale; textP.Color = A(col);
        var fm = textP.FontMetrics;
        float lh = size * 1.3f, y = box.Top - fm.Ascent;
        var words = s.Split(' ');
        string line = "";
        int lines = 0;
        for (int i = 0; i < words.Length; i++)
        {
            string trial = line.Length == 0 ? words[i] : line + " " + words[i];
            if (textP.MeasureText(trial) > box.Width && line.Length > 0)
            {
                lines++;
                if (lines == maxLines) { Text(c, line + " " + string.Join(" ", words.Skip(i)), new SKRect(box.Left, y + fm.Ascent, box.Right, y + fm.Descent), size, col, bold); return; }
                c.DrawText(line, box.Left, y, textP);
                y += lh; line = words[i];
            }
            else line = trial;
        }
        if (line.Length > 0) c.DrawText(Fit(line, box.Width), box.Left, y, textP);
    }

    public static void Icon(SKCanvas c, string glyph, SKRect box, float size, SKColor col)
    {
        if (string.IsNullOrEmpty(glyph) || col.Alpha == 0) return;
        textP.Typeface = icons; textP.TextSize = size; textP.Color = A(col);
        float w = textP.MeasureText(glyph);
        var fm = textP.FontMetrics;
        c.DrawText(glyph, box.MidX - w / 2, box.MidY - (fm.Ascent + fm.Descent) / 2, textP);
    }

    public static void Emoji(SKCanvas c, string e, SKRect box, float size)
    {
        textP.Typeface = emoji ?? regular; textP.TextSize = size; textP.Color = A(SKColors.White);
        float w = textP.MeasureText(e);
        var fm = textP.FontMetrics;
        c.DrawText(e, box.MidX - w / 2, box.MidY - (fm.Ascent + fm.Descent) / 2, textP);
    }

    public static void Image(SKCanvas c, SKBitmap b, SKRect r, float radius)
    {
        if (b == null || b.Handle == IntPtr.Zero || Alpha <= 0.004f) return; // удалённую картинку не рисуем — это падение
        c.Save();
        if (radius > 0) c.ClipRoundRect(new SKRoundRect(r, radius, radius), SKClipOperation.Intersect, true);
        imgP.Color = SKColors.White.WithAlpha((byte)(255 * Alpha));
        // заполнение без искажения пропорций (как обложка)
        float k = Math.Max(r.Width / b.Width, r.Height / b.Height);
        float w = b.Width * k, h = b.Height * k;
        c.DrawBitmap(b, new SKRect(r.MidX - w / 2, r.MidY - h / 2, r.MidX + w / 2, r.MidY + h / 2), imgP);
        c.Restore();
    }

    public static void ImageFit(SKCanvas c, SKBitmap b, SKRect r)
    {
        if (b == null || b.Handle == IntPtr.Zero || Alpha <= 0.004f) return;
        imgP.Color = SKColors.White.WithAlpha((byte)(255 * Alpha));
        float k = Math.Min(r.Width / b.Width, r.Height / b.Height);
        float w = b.Width * k, h = b.Height * k;
        c.DrawBitmap(b, new SKRect(r.MidX - w / 2, r.MidY - h / 2, r.MidX + w / 2, r.MidY + h / 2), imgP);
    }

    /// <summary>Мягкая тень/свечение под фигурой.</summary>
    public static void Shadow(SKCanvas c, SKPath shape, SKColor col, float sigma, float dy)
    {
        if (col.Alpha == 0 || sigma <= 0) return;
        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma);
        fillP.MaskFilter = blur; fillP.Color = A(col); fillP.Shader = null;
        c.Save(); c.Translate(0, dy);
        c.DrawPath(shape, fillP);
        c.Restore();
        fillP.MaskFilter = null;
    }

    public static void Gradient(SKCanvas c, SKPath shape, SKRect bounds, SKColor top, float stop)
    {
        using var sh = SKShader.CreateLinearGradient(new SKPoint(0, bounds.Top), new SKPoint(0, bounds.Top + bounds.Height * stop),
            new[] { A(top), A(top.WithAlpha(0)) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        fillP.Shader = sh; fillP.Color = SKColors.White; fillP.MaskFilter = null;
        c.DrawPath(shape, fillP);
        fillP.Shader = null;
    }
}
