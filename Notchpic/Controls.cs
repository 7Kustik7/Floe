using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Оформление и элементы управления в стиле окна настроек: тёмная карточка, белые переключатели, ползунки со значением.</summary>
public sealed partial class MainWindow
{
    // палитра окна
    static readonly SKColor Bg = new(14, 14, 16), Line = new(38, 38, 42), Txt = new(240, 240, 244), Dim = new(141, 141, 150),
        Faint = new(92, 92, 100), Card = new(23, 23, 26), CardHi = new(32, 32, 36), Orange = new(214, 120, 52), OrangeText = new(232, 140, 72),
        Green = new(48, 209, 88);

    // ----- поле ввода -----
    TextField focused;

    void BlurField() { if (focused != null) { focused.Blur(); focused = null; } }

    void Field(SKCanvas c, string id, SKRect r, TextField f, string glyph = null)
    {
        bool on = f.Focused;
        Gfx.Fill(c, r, 10, on ? CardHi : Card);
        Gfx.Stroke(c, r, 10, on ? Orange.WithAlpha(160) : Line, 1);
        float x = r.Left + 12;
        if (glyph != null) { Gfx.Icon(c, glyph, new SKRect(x, r.Top, x + 16, r.Bottom), 12, Faint); x += 22; }
        var tr = new SKRect(x, r.Top, r.Right - 10, r.Bottom);
        if (f.Text.Length == 0 && !on) Gfx.Text(c, f.Placeholder, tr, 12.5f, Faint);
        else Gfx.Text(c, f.Text, tr, 12.5f, Txt);
        if (on && (Environment.TickCount64 / 500) % 2 == 0)
        {
            float cx = x + Gfx.Measure(f.Text[..Math.Min(f.Caret, f.Text.Length)], 12.5f);
            Gfx.Line(c, cx, r.MidY - 8, cx, r.MidY + 8, Txt, 1.2f);
        }
        var z = ui.Add(r, "tf:" + id, () => { if (focused != f) { BlurField(); focused = f; } f.Focus(); });
        z.Cursor = 2;
    }

    // ----- переключатель: белый «включено», как в примере -----
    void Toggle(SKCanvas c, string id, SKRect r, bool on, Action<bool> set)
    {
        float t = ui.Anim("tg:" + id, on ? 1 : 0, 18f);
        float hv = ui.Hov(id);
        var bg = Gfx.Mix(new SKColor(46, 46, 52), SKColors.White, t);
        Gfx.Fill(c, r, r.Height / 2, Gfx.Mix(bg, SKColors.White, hv * 0.06f));
        float k = r.Height - 8;
        float kx = r.Left + 4 + (r.Width - 8 - k) * t;
        Gfx.Circle(c, kx + k / 2, r.MidY, k / 2, Gfx.Mix(new SKColor(140, 140, 148), new SKColor(14, 14, 16), t));
        ui.Add(r, id, () => set(!on));
    }

    // ----- ползунок со значением справа -----
    void Slider(SKCanvas c, string id, SKRect r, float value, float min, float max, float step, Func<float, string> fmt, Action<float> set)
    {
        var track = new SKRect(r.Left, r.MidY - 1.5f, r.Right - 64, r.MidY + 1.5f);
        float f = Math.Clamp((value - min) / (max - min), 0, 1);
        float hv = ui.Hov(id);
        Gfx.Fill(c, track, 1.5f, new SKColor(58, 58, 64));
        Gfx.Fill(c, new SKRect(track.Left, track.Top, track.Left + track.Width * f, track.Bottom), 1.5f, SKColors.White);
        Gfx.Circle(c, track.Left + track.Width * f, r.MidY, 8 + 1.5f * hv, SKColors.White);
        Gfx.Circle(c, track.Left + track.Width * f, r.MidY, 3.2f, new SKColor(30, 30, 34));
        Gfx.Text(c, fmt(value), new SKRect(r.Right - 56, r.Top, r.Right, r.Bottom), 12, Dim, false, Align.Right);
        var z = ui.Add(new SKRect(track.Left - 10, r.Top, track.Right + 10, r.Bottom), id);
        z.Drag = (x, y) =>
        {
            float v = min + Math.Clamp((x - track.Left) / track.Width, 0, 1) * (max - min);
            if (step > 0) v = (float)(Math.Round(v / step) * step);
            if (Math.Abs(v - value) > 0.0001f) { value = v; set(v); Changed(soon: true); }
        };
    }

    // ----- сегменты (выбор одного из нескольких) -----
    void Segmented(SKCanvas c, string id, SKRect r, string[] items, int sel, Action<int> set)
    {
        Gfx.Fill(c, r, r.Height / 2, Card);
        Gfx.Stroke(c, r, r.Height / 2, Line, 1);
        float sw = (r.Width - 6) / items.Length;
        float pos = ui.Anim("seg:" + id, sel, 16f);
        var selR = new SKRect(r.Left + 3 + pos * sw, r.Top + 3, r.Left + 3 + pos * sw + sw, r.Bottom - 3);
        Gfx.Fill(c, selR, selR.Height / 2, new SKColor(244, 244, 246));
        for (int i = 0; i < items.Length; i++)
        {
            var ir = new SKRect(r.Left + 3 + i * sw, r.Top, r.Left + 3 + (i + 1) * sw, r.Bottom);
            float near = 1 - Math.Clamp(Math.Abs(pos - i), 0, 1);
            Gfx.Text(c, items[i], new SKRect(ir.Left + 6, ir.Top, ir.Right - 6, ir.Bottom), 12, Gfx.Mix(Dim, new SKColor(16, 16, 18), near), near > 0.5f, Align.Center);
            int k = i;
            ui.Add(ir, id + ":" + i, () => { set(k); Changed(); });
        }
    }

    // ----- кнопки -----
    void Button(SKCanvas c, string id, SKRect r, string text, Action click, bool primary = false, string glyph = null)
    {
        float hv = ui.Hov(id), pr = ui.Prs(id);
        var bg = primary ? Gfx.Mix(Orange, new SKColor(240, 150, 80), hv * 0.5f) : Gfx.Mix(Card, CardHi, hv);
        var rr = r; if (pr > 0.01f) rr.Inflate(-1.5f * pr, -1.5f * pr);
        Gfx.Fill(c, rr, 10, bg);
        if (!primary) Gfx.Stroke(c, rr, 10, Line, 1);
        float tw = Gfx.Measure(text, 12, true) + (glyph != null ? 22 : 0);
        float x = rr.MidX - tw / 2;
        if (glyph != null) { Gfx.Icon(c, glyph, new SKRect(x, rr.Top, x + 16, rr.Bottom), 12, primary ? SKColors.White : Txt); x += 22; }
        Gfx.Text(c, text, new SKRect(x, rr.Top, rr.Right, rr.Bottom), 12, primary ? SKColors.White : Txt, true);
        ui.Add(r, id, click);
    }

    void SmallIconButton(SKCanvas c, string id, SKRect r, string glyph, Action click, bool enabled = true)
    {
        float hv = enabled ? ui.Hov(id) : 0;
        Gfx.Fill(c, r, 8, Gfx.Mix(Card, CardHi, hv));
        Gfx.Stroke(c, r, 8, Line, 1);
        Gfx.Icon(c, glyph, r, 10, enabled ? Txt : Faint);
        if (enabled) ui.Add(r, id, click);
    }

    // ----- выпадающий список (поверх страницы) -----
    string dropId;
    string[] dropItems;
    Action<int> dropPick;
    SKRect dropAnchor;
    int dropSel;

    void Dropdown(SKCanvas c, string id, SKRect r, string[] items, int sel, Action<int> set)
    {
        float hv = ui.Hov("dd:" + id);
        Gfx.Fill(c, r, 10, Gfx.Mix(Card, CardHi, hv));
        Gfx.Stroke(c, r, 10, Line, 1);
        Gfx.Text(c, sel >= 0 && sel < items.Length ? items[sel] : "—", new SKRect(r.Left + 14, r.Top, r.Right - 30, r.Bottom), 12, Txt);
        Gfx.Icon(c, "", new SKRect(r.Right - 28, r.Top, r.Right - 10, r.Bottom), 10, Dim);
        ui.Add(r, "dd:" + id, () =>
        {
            if (dropId == id) { dropId = null; return; }
            dropId = id; dropItems = items; dropSel = sel; dropAnchor = r;
            dropPick = i => { set(i); Changed(); };
        });
    }

    void DrawDropdownOverlay(SKCanvas c)
    {
        if (dropId == null || dropItems == null) return;
        float a = ui.Anim("ddopen", 1, 20f);
        float ih = 30, h = Math.Min(dropItems.Length * ih + 8, 300);
        var r = new SKRect(dropAnchor.Left, dropAnchor.Bottom + 6, dropAnchor.Right, dropAnchor.Bottom + 6 + h);
        if (r.Bottom > HD - M - 8) r = new SKRect(r.Left, dropAnchor.Top - 6 - h, r.Right, dropAnchor.Top - 6);
        using (var p = new SKPath()) { p.AddRoundRect(new SKRoundRect(r, 12, 12)); Gfx.Shadow(c, p, new SKColor(0, 0, 0, 160), 14, 6); }
        Gfx.Fill(c, r, 12, new SKColor(26, 26, 30));
        Gfx.Stroke(c, r, 12, Line, 1);
        ui.Add(r, "dd:panel");
        for (int i = 0; i < dropItems.Length; i++)
        {
            var ir = new SKRect(r.Left + 4, r.Top + 4 + i * ih, r.Right - 4, r.Top + 4 + (i + 1) * ih);
            if (ir.Bottom > r.Bottom) break;
            string iid = "dd:item" + i;
            float hv = ui.Hov(iid);
            if (hv > 0.01f || i == dropSel) Gfx.Fill(c, ir, 8, i == dropSel ? CardHi : Card.WithAlpha((byte)(255 * hv)));
            Gfx.Text(c, dropItems[i], new SKRect(ir.Left + 10, ir.Top, ir.Right - 10, ir.Bottom), 12, Txt, i == dropSel);
            int k = i;
            ui.Add(ir, iid, () => { var pick = dropPick; dropId = null; pick?.Invoke(k); });
        }
    }

    // ----- запись горячей клавиши -----
    string recordId;
    Action<HotKey> recordSet;
    string recordMsg;

    void KeyChip(SKCanvas c, string id, SKRect r, HotKey k, Action<HotKey> set)
    {
        bool rec = recordId == id;
        float hv = ui.Hov("key:" + id);
        Gfx.Fill(c, r, 9, rec ? new SKColor(60, 36, 20) : Gfx.Mix(new SKColor(30, 30, 33), new SKColor(40, 40, 44), hv));
        Gfx.Stroke(c, r, 9, rec ? Orange : Line, 1);
        string text = rec ? (recordMsg ?? "Нажмите сочетание…") : Pretty(k);
        Gfx.Text(c, text, r, 12, OrangeText, false, Align.Center);
        ui.Add(r, "key:" + id, () =>
        {
            if (recordId == null) Bridge.Send(Bridge.PauseHotkeys);
            recordId = id; recordSet = set; recordMsg = null;
            Invalidate();
        });
    }

    static string Pretty(HotKey k) => k == null ? "—" : k.ToString().Replace("+", " + ");

    bool KeyDown(int vk)
    {
        if (recordId != null)
        {
            if (vk == 0x1B) { recordId = null; Bridge.Send(Bridge.ResumeHotkeys); Invalidate(); return true; }
            if (vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5)) return true;
            uint mods = 0;
            if (Native.KeyDown(0x11)) mods |= Native.MOD_CONTROL;
            if (Native.KeyDown(0x12)) mods |= Native.MOD_ALT;
            if (Native.KeyDown(0x10)) mods |= Native.MOD_SHIFT;
            if (Native.KeyDown(0x5B) || Native.KeyDown(0x5C)) mods |= Native.MOD_WIN;
            if (mods == 0) { recordMsg = "Нужен Ctrl, Alt, Shift или Win"; Invalidate(); return true; }
            recordSet(new HotKey(mods, (uint)vk));
            recordId = null;
            Changed();
            Bridge.Send(Bridge.ResumeHotkeys);
            return true;
        }
        if (focused != null && focused.Focused)
        {
            if (vk == 0x1B) { BlurField(); Invalidate(); return true; }
            bool r = focused.Key(vk);
            Invalidate();
            return r;
        }
        if (vk == 0x1B && dropId != null) { dropId = null; Invalidate(); return true; }
        if (vk == 0x46 && Native.KeyDown(0x11)) { BlurField(); focused = search; search.Focus(); Invalidate(); return true; } // Ctrl+F
        return false;
    }
}
