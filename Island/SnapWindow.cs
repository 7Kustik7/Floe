using System.Runtime.InteropServices;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>
/// Привязка окон к зонам (Easy Snap): тянете окно за заголовок и держите Shift — на экране появляются зоны;
/// отпускаете мышь над зоной — окно встаёт в неё. Без Shift Windows ведёт себя как обычно.
/// </summary>
public sealed class SnapWindow : LayeredWindow, IFrame
{
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);

    public static string[] LayoutNames => SnapLayouts.Names;
    public static string[] KeyNames => SnapLayouts.KeyNames;

    readonly WinEventProc proc;
    IntPtr hook;
    IntPtr moving;
    bool showing;
    int hovered = -1;
    Monitors.Info mon;
    List<SKRect> zones = new();   // в DIP относительно рабочей области монитора
    readonly UiState ui = new();
    float appear;

    public SnapWindow() : base("Floe snap")
    {
        long ex = Native.GetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE, new IntPtr(ex | 0x20)); // мышь проходит насквозь
        proc = OnWinEvent;
    }

    public void Enable(bool on)
    {
        if (on && hook == IntPtr.Zero)
            hook = Native.SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, proc, 0, 0, 0); // начало и конец перемещения окна
        else if (!on && hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; End(false); }
    }

    void OnWinEvent(IntPtr h, uint ev, IntPtr hwnd, int idObj, int idChild, uint th, uint time)
    {
        if (idObj != 0 || hwnd == IntPtr.Zero) return;
        if (ev == 0x000A) { moving = hwnd; dragFar = false; Native.GetCursorPos(out dragStart); Frames.Add(this); }
        else if (ev == 0x000B && hwnd == moving) End(true);
    }

    bool KeyHeld() => Store.S.SnapKey switch { 1 => Native.KeyDown(0x11), 2 => Native.KeyDown(0x12), 3 => DraggedFar(), _ => Native.KeyDown(0x10) };

    // «Без клавиши»: зоны появляются, когда окно уже заметно потащили (а не просто щёлкнули по заголовку)
    POINT dragStart;
    bool dragFar;
    bool DraggedFar()
    {
        if (dragFar) return true;
        Native.GetCursorPos(out POINT p);
        dragFar = Math.Abs(p.X - dragStart.X) + Math.Abs(p.Y - dragStart.Y) > 60;
        return dragFar;
    }

    public int Frame(float dt)
    {
        if (moving == IntPtr.Zero) { if (showing) { Hide(); showing = false; } return 0; }
        bool key = KeyHeld();
        if (!key)
        {
            if (showing) { Hide(); showing = false; hovered = -1; appear = 0; }
            return 1;
        }
        Native.GetCursorPos(out POINT cp);
        var m = Monitors.All().FirstOrDefault(x => cp.X >= x.Bounds.Left && cp.X < x.Bounds.Right && cp.Y >= x.Bounds.Top && cp.Y < x.Bounds.Bottom) ?? Monitors.Pick(-1);
        if (!showing || mon == null || m.Handle != mon.Handle)
        {
            mon = m;
            Scale = Monitors.DpiOf(m.Handle) / 96f;
            var wa = m.Work;
            SetBounds(wa.Left, wa.Top, wa.Right - wa.Left, wa.Bottom - wa.Top);
            zones = SnapLayouts.Build(Store.S.SnapLayout, W / Scale, H / Scale);
            showing = true;
        }
        float mx = (cp.X - X) / Scale, my = (cp.Y - Y) / Scale;
        hovered = zones.FindIndex(z => z.Contains(mx, my));
        appear = Math.Min(1, appear + dt * 7);
        Render(dt);
        Topmost();
        return 2;
    }

    void Render(float dt)
    {
        var c = BeginDraw();
        ui.BeginFrame(dt);
        var acc = Themes.Accent;
        Gfx.Alpha = appear;
        for (int i = 0; i < zones.Count; i++)
        {
            var z = zones[i];
            float hv = ui.Anim("z" + i, i == hovered ? 1 : 0, 18f);
            Gfx.Fill(c, z, 16, new SKColor(14, 14, 18, (byte)(110 + 60 * hv)));
            Gfx.Fill(c, z, 16, acc.WithAlpha((byte)(30 + 90 * hv)));
            Gfx.Stroke(c, z, 16, acc.WithAlpha((byte)(120 + 135 * hv)), 1.5f + 1.5f * hv);
            if (hv > 0.05f)
            {
                var lbl = new SKRect(z.MidX - 90, z.MidY - 20, z.MidX + 90, z.MidY + 20);
                Gfx.Fill(c, lbl, 20, new SKColor(20, 20, 24, (byte)(220 * hv)));
                Gfx.Text(c, "Отпустите здесь", lbl, 14, SKColors.White.WithAlpha((byte)(255 * hv)), true, Align.Center);
            }
        }
        Gfx.Alpha = 1;
        EndDraw();
    }

    void End(bool apply)
    {
        IntPtr h = moving;
        moving = IntPtr.Zero;
        Frames.Remove(this);
        bool place = apply && showing && hovered >= 0 && hovered < zones.Count && mon != null && KeyHeld();
        var z = place ? zones[hovered] : new SKRect();
        if (showing) { Hide(); showing = false; }
        appear = 0;
        if (!place || h == IntPtr.Zero) return;
        // зона в пикселях экрана
        int x = X + (int)Math.Round(z.Left * Scale), y = Y + (int)Math.Round(z.Top * Scale);
        int w = (int)Math.Round(z.Width * Scale), hh = (int)Math.Round(z.Height * Scale);
        if (Native.IsZoomed(h)) Native.ShowWindow(h, 9); // из развёрнутого — в обычное
        // учитываем невидимые рамки Windows 10/11, чтобы окно встало ровно по зоне
        int dl = 0, dt = 0, dr = 0, db = 0;
        if (Native.GetWindowRect(h, out RECT wr) && DwmGetWindowAttribute(h, 9, out RECT fr, Marshal.SizeOf<RECT>()) == 0)
        {
            dl = fr.Left - wr.Left; dt = fr.Top - wr.Top; dr = wr.Right - fr.Right; db = wr.Bottom - fr.Bottom;
        }
        Native.SetWindowPos(h, IntPtr.Zero, x - dl, y - dt, w + dl + dr, hh + dt + db, 0x4 /*NOZORDER*/ | 0x10 /*NOACTIVATE*/);
    }
}
