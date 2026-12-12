using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>Пружина: мягкое «живое» движение. Параметры из ТЗ: жёсткость 420, затухание 32, масса 0.85.</summary>
public sealed class Spring
{
    public float X, V, Target;
    public Spring(float v) { X = Target = v; }

    public bool Step(float dt, float speedMul)
    {
        if (X == Target && V == 0) return false;
        float m = 0.85f, k = 420f / (speedMul * speedMul), c = 32f / speedMul;
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.004f));
        float h = dt / n;
        for (int i = 0; i < n; i++) { float a = (k * (Target - X) - c * V) / m; V += a * h; X += V * h; }
        if (Math.Abs(Target - X) < 0.05f && Math.Abs(V) < 0.5f) { X = Target; V = 0; return false; }
        return true;
    }

    public void Snap(float v) { X = Target = v; V = 0; }
}

public static class Ease
{
    public static float To(float cur, float target, float rate, float dt)
    {
        float r = cur + (target - cur) * (1f - (float)Math.Exp(-rate * dt));
        return Math.Abs(target - r) < 0.002f ? target : r;
    }
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    public static float Speed => Store.S.ReduceMotion ? 0.55f : Store.S.Speed switch { 0 => 1.35f, 2 => 0.72f, _ => 1f };
}

public sealed class Zone
{
    public SKRect R;
    public string Id;
    public Action Click, Right;
    public Action<float, float> Drag;   // перетаскивание (x, y в DIP)
    public Action<int> Wheel;
    public int Cursor = 1;              // 0 стрелка, 1 рука, 2 текст
}

/// <summary>Состояние интерфейса «рисуй-и-реагируй»: зоны нажатия, плавные значения наведения и нажатия.</summary>
public sealed class UiState
{
    public readonly List<Zone> Zones = new();
    readonly Dictionary<string, float> anims = new();
    public string HoverId, PressId;
    public float Mx = -1, My = -1, Dt = 0.016f;
    public bool Busy;   // есть незавершённые анимации — нужен ещё кадр
    public bool Blink;  // мигает курсор — хватит редких кадров

    public void BeginFrame(float dt) { Zones.Clear(); Dt = dt; Busy = false; Blink = false; }

    public float Anim(string key, float target, float rate = 16f)
    {
        if (!anims.TryGetValue(key, out float v)) v = target;
        v = Ease.To(v, target, rate / Ease.Speed, Dt);
        anims[key] = v;
        if (v != target) Busy = true;
        return v;
    }

    public void SetAnim(string key, float v) => anims[key] = v;
    public float Hov(string id) => Anim("h:" + id, HoverId == id ? 1f : 0f, 18f);
    public float Prs(string id) => Anim("p:" + id, PressId == id ? 1f : 0f, 30f);

    public Zone Add(SKRect r, string id, Action click = null, Action right = null)
    {
        var z = new Zone { R = r, Id = id, Click = click, Right = right };
        Zones.Add(z);
        return z;
    }

    public Zone Hit(float x, float y)
    {
        for (int i = Zones.Count - 1; i >= 0; i--) if (Zones[i].R.Contains(x, y)) return Zones[i];
        return null;
    }

    public bool UpdateHover(float x, float y)
    {
        Mx = x; My = y;
        var z = Hit(x, y);
        string id = z?.Id;
        if (id == HoverId) return false;
        HoverId = id;
        return true;
    }

    // ---------------- готовые элементы ----------------

    /// <summary>Кнопка с микро-откликом: наведение 1.08, нажатие 0.92.</summary>
    public void Button(SKCanvas c, string id, SKRect r, float radius, SKColor bg, SKColor hoverBg, Action<SKRect> content, Action click, Action right = null)
    {
        float hv = Hov(id), pr = Prs(id);
        float s = 1f + 0.08f * hv - 0.16f * pr;
        c.Save();
        c.Translate(r.MidX, r.MidY); c.Scale(s); c.Translate(-r.MidX, -r.MidY);
        Gfx.Fill(c, r, radius, Gfx.Mix(bg, hoverBg, hv));
        content?.Invoke(r);
        c.Restore();
        Add(r, id, click, right);
    }

    public void IconButton(SKCanvas c, string id, SKRect r, string glyph, float size, SKColor fg, SKColor bg, Action click, bool circle = true)
    {
        var t = Themes.Current;
        var hoverBg = bg.Alpha == 0 ? t.Text.WithAlpha(28) : Gfx.Mix(bg, t.Light ? SKColors.Black : SKColors.White, 0.12f).WithAlpha(bg.Alpha);
        Button(c, id, r, circle ? Math.Min(r.Width, r.Height) / 2 : 10, bg, hoverBg, rr => Gfx.Icon(c, glyph, rr, size, fg), click);
    }

    public void Toggle(SKCanvas c, string id, SKRect r, bool on, Action click)
    {
        var t = Themes.Current;
        float k = Anim("tg:" + id, on ? 1 : 0, 16f), hv = Hov(id);
        var track = Gfx.Mix(Gfx.Mix(t.CardHover, t.Text.WithAlpha(60), hv * 0.4f), Themes.Accent, k);
        Gfx.Fill(c, r, r.Height / 2, track);
        float d = r.Height - 6;
        Gfx.Circle(c, r.Left + 3 + d / 2 + k * (r.Width - d - 6), r.MidY, d / 2, SKColors.White);
        Add(r, id, click);
    }

    /// <summary>Ползунок 0..1. onChange вызывается при нажатии и перетаскивании.</summary>
    public void Slider(SKCanvas c, string id, SKRect r, float value, Action<float> onChange, SKColor? color = null, string glyph = null)
    {
        var t = Themes.Current;
        float hv = Hov(id);
        float th = 6 + 6 * hv;
        var track = new SKRect(r.Left, r.MidY - th / 2, r.Right, r.MidY + th / 2);
        float v = Anim("sl:" + id, value, PressId == id ? 60f : 18f);
        Gfx.Fill(c, track, th / 2, t.CardHover);
        Gfx.Fill(c, new SKRect(track.Left, track.Top, track.Left + Math.Max(th, track.Width * v), track.Bottom), th / 2, color ?? t.Text);
        float kr = 6 + 2 * hv;
        Gfx.Circle(c, track.Left + track.Width * v, r.MidY, kr, SKColors.White);
        var z = Add(new SKRect(r.Left - 6, r.Top - 4, r.Right + 6, r.Bottom + 4), id);
        z.Drag = (x, y) => onChange(Ease.Clamp01((x - r.Left) / r.Width));
        z.Wheel = d => onChange(Ease.Clamp01(value + (d > 0 ? 0.03f : -0.03f)));
    }

    public void Chip(SKCanvas c, string id, SKRect r, string text, bool selected, Action click)
    {
        var t = Themes.Current;
        float sel = Anim("chip:" + id, selected ? 1 : 0, 16f);
        Button(c, id, r, r.Height / 2, Gfx.Mix(t.Card, Themes.Accent, sel), Gfx.Mix(t.CardHover, Themes.Accent, sel),
            rr => Gfx.Text(c, text, rr, 12, Gfx.Mix(t.Text, Themes.AccentText, sel), true, Align.Center), click);
    }
}

/// <summary>Однострочное поле ввода, нарисованное самостоятельно.</summary>
public sealed class TextField
{
    public string Text = "";
    public string Placeholder = "";
    public int Caret;
    public bool Focused;
    public Action Changed, Submit;
    readonly System.Diagnostics.Stopwatch blink = System.Diagnostics.Stopwatch.StartNew();

    public void Focus() { Focused = true; Caret = Text.Length; blink.Restart(); }
    public void Blur() { Focused = false; }

    public bool Key(int vk)
    {
        if (!Focused) return false;
        bool ctrl = Native.KeyDown(0x11);
        switch (vk)
        {
            case 0x08: if (Caret > 0) { Text = Text.Remove(Caret - 1, 1); Caret--; Changed?.Invoke(); } break;
            case 0x2E: if (Caret < Text.Length) { Text = Text.Remove(Caret, 1); Changed?.Invoke(); } break;
            case 0x25: Caret = Math.Max(0, Caret - 1); break;
            case 0x27: Caret = Math.Min(Text.Length, Caret + 1); break;
            case 0x24: Caret = 0; break;
            case 0x23: Caret = Text.Length; break;
            case 0x0D: Submit?.Invoke(); break;
            case 0x1B: Blur(); break;
            case 0x56 when ctrl:
                var t = ClipboardIO.ReadText();
                if (!string.IsNullOrEmpty(t)) { t = t.Replace("\r", " ").Replace("\n", " "); Text = Text.Insert(Caret, t); Caret += t.Length; Changed?.Invoke(); }
                break;
            case 0x41 when ctrl: Caret = Text.Length; break;
            default: return false;
        }
        blink.Restart();
        return true;
    }

    public void Char(char ch)
    {
        if (!Focused || ch < 32 || ch == 127) return;
        if (Native.KeyDown(0x11) && !Native.KeyDown(0x12)) return; // Ctrl+буква обрабатывается в Key
        Text = Text.Insert(Caret, ch.ToString());
        Caret++;
        blink.Restart();
        Changed?.Invoke();
    }

    public void Draw(SKCanvas c, UiState ui, string id, SKRect r, Action onFocus)
    {
        var t = Themes.Current;
        float f = ui.Anim("tf:" + id, Focused ? 1 : 0, 16f);
        Gfx.Fill(c, r, 10, Gfx.Mix(t.Card, t.CardHover, Math.Max(f, ui.Hov(id) * 0.6f)));
        if (f > 0.01f) Gfx.Stroke(c, r, 10, Themes.Accent.WithAlpha((byte)(200 * f)), 1.5f);
        Gfx.Icon(c, "", new SKRect(r.Left + 6, r.Top, r.Left + 28, r.Bottom), 13, t.Dim);
        var tr = new SKRect(r.Left + 30, r.Top, r.Right - 10, r.Bottom);
        if (Text.Length == 0) Gfx.Text(c, Placeholder, tr, 13, t.Dim);
        else Gfx.Text(c, Text, tr, 13, t.Text);
        if (Focused && blink.ElapsedMilliseconds % 1000 < 560)
        {
            float x = tr.Left + Gfx.Measure(Text.Substring(0, Math.Min(Caret, Text.Length)), 13);
            if (x < tr.Right) Gfx.Line(c, x + 1, r.MidY - 8, x + 1, r.MidY + 8, Themes.Accent, 1.5f);
        }
        if (Focused) ui.Blink = true; // мигающий курсор
        var z = ui.Add(r, id, onFocus);
        z.Cursor = 2;
    }
}
