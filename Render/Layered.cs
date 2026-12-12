using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>
/// Окно-слой Windows: картинка с настоящей прозрачностью (UpdateLayeredWindow).
/// Прозрачные пиксели не ловят мышь — клики проходят насквозь сами, без хитростей.
/// Рисование — Skia прямо в общую с Windows память, без копирования.
/// </summary>
public abstract class LayeredWindow
{
    const uint WS_POPUP = 0x80000000;
    const uint EX = 0x80000 /*LAYERED*/ | 0x80 /*TOOLWINDOW*/ | 0x8 /*TOPMOST*/ | 0x08000000 /*NOACTIVATE*/;
    static readonly Dictionary<IntPtr, LayeredWindow> map = new();
    static WndProc proc;
    static bool registered;
    static IntPtr arrow, hand, ibeam;

    public IntPtr Hwnd { get; private set; }
    public float Scale { get; protected set; } = 1f;
    protected int X, Y, W, H;
    public readonly List<Func<uint, IntPtr, IntPtr, bool>> Handlers = new();
    protected bool MouseInside, Visible;
    public int CursorKind; // 0 стрелка, 1 рука, 2 текст
    bool noActivate = true;

    IntPtr memDc, dib, oldBmp, bits;
    int capW, capH;
    SKSurface surface;

    protected LayeredWindow(string title)
    {
        if (!registered)
        {
            proc = StaticProc;
            arrow = W32.LoadCursor(IntPtr.Zero, (IntPtr)32512);
            hand = W32.LoadCursor(IntPtr.Zero, (IntPtr)32649);
            ibeam = W32.LoadCursor(IntPtr.Zero, (IntPtr)32513);
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                hInstance = W32.GetModuleHandle(null),
                hCursor = arrow,
                lpszClassName = "FloeLayer4"
            };
            W32.RegisterClassEx(ref wc);
            registered = true;
        }
        Hwnd = W32.CreateWindowEx(EX, "FloeLayer4", title, WS_POPUP, 0, 0, 10, 10, IntPtr.Zero, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
        map[Hwnd] = this;
    }

    static IntPtr StaticProc(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        if (map.TryGetValue(h, out var win))
        {
            try { return win.Proc(m, w, l); }
            catch (Exception ex) { Log.Write(ex); }
        }
        return W32.DefWindowProc(h, m, w, l);
    }

    protected virtual IntPtr Proc(uint m, IntPtr w, IntPtr l)
    {
        for (int i = 0; i < Handlers.Count; i++)
            if (Handlers[i](m, w, l)) return IntPtr.Zero;

        float mx = W32.LoWord(l) / Scale, my = W32.HiWord(l) / Scale;
        switch (m)
        {
            case W32.WM_MOUSEACTIVATE:
                return (IntPtr)(noActivate ? 3 : 1);
            case W32.WM_SETCURSOR:
                W32.SetCursor(CursorKind == 1 ? hand : CursorKind == 2 ? ibeam : arrow);
                return (IntPtr)1;
            case W32.WM_MOUSEMOVE:
                if (!MouseInside)
                {
                    MouseInside = true;
                    var t = new TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf<TRACKMOUSEEVENT>(), dwFlags = 2, hwndTrack = Hwnd };
                    W32.TrackMouseEvent(ref t);
                    OnMouseEnter();
                }
                OnMouseMove(mx, my);
                return IntPtr.Zero;
            case W32.WM_MOUSELEAVE:
                MouseInside = false;
                OnMouseLeave();
                return IntPtr.Zero;
            case W32.WM_LBUTTONDOWN: OnMouseDown(mx, my); return IntPtr.Zero;
            case W32.WM_LBUTTONUP: OnMouseUp(mx, my); return IntPtr.Zero;
            case W32.WM_RBUTTONUP: OnRightClick(mx, my); return IntPtr.Zero;
            case W32.WM_CAPTURECHANGED: OnCaptureLost(); return IntPtr.Zero;
            case W32.WM_MOUSEWHEEL: OnWheel(W32.HiWord(w)); return IntPtr.Zero;
            case W32.WM_KEYDOWN:
            case W32.WM_SYSKEYDOWN:
                if (OnKey((int)w.ToInt64())) return IntPtr.Zero;
                break;
            case W32.WM_CHAR: OnChar((char)w.ToInt64()); return IntPtr.Zero;
            case W32.WM_KILLFOCUS: OnFocusLost(); break;
            case W32.WM_DISPLAYCHANGE:
            case W32.WM_DPICHANGED:
                var dq = DispatcherQueue.GetForCurrentThread();
                if (dq != null) dq.TryEnqueue(() => { try { OnDisplayChanged(); } catch (Exception ex) { Log.Write(ex); } });
                break;
        }
        return W32.DefWindowProc(Hwnd, m, w, l);
    }

    protected virtual void OnMouseEnter() { }
    protected virtual void OnMouseLeave() { }
    protected virtual void OnMouseMove(float x, float y) { }
    protected virtual void OnMouseDown(float x, float y) { }
    protected virtual void OnMouseUp(float x, float y) { }
    protected virtual void OnRightClick(float x, float y) { }
    protected virtual void OnCaptureLost() { }
    protected virtual void OnWheel(int delta) { }
    protected virtual bool OnKey(int vk) => false;
    protected virtual void OnChar(char c) { }
    protected virtual void OnFocusLost() { }
    protected virtual void OnDisplayChanged() { }

    protected void Capture(bool on) { if (on) W32.SetCapture(Hwnd); else W32.ReleaseCapture(); }

    bool clickThrough;
    /// <summary>Мышь и перетаскивание проходят сквозь окно (WS_EX_TRANSPARENT) — для мест вне видимой формы.</summary>
    protected void SetClickThrough(bool on)
    {
        if (on == clickThrough) return;
        clickThrough = on;
        long ex = Native.GetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE).ToInt64();
        ex = on ? ex | 0x20 : ex & ~0x20L;
        Native.SetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE, new IntPtr(ex));
        if (on && MouseInside) { MouseInside = false; OnMouseLeave(); }
    }

    /// <summary>Разрешить окну брать фокус клавиатуры (для полей ввода) или вернуть режим «не мешать».</summary>
    public void AllowKeyboard(bool on)
    {
        if (noActivate == !on) return;
        noActivate = !on;
        long ex = Native.GetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE).ToInt64();
        ex = on ? ex & ~Native.WS_EX_NOACTIVATE : ex | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE, new IntPtr(ex));
        if (on) Native.SetForegroundWindow(Hwnd);
    }

    public bool KeyboardActive => !noActivate;

    protected void SetBounds(int x, int y, int w, int h)
    {
        X = x; Y = y; W = Math.Max(1, w); H = Math.Max(1, h);
        if (W > capW || H > capH) Alloc(Math.Max(W, capW), Math.Max(H, capH));
    }

    void Alloc(int w, int h)
    {
        Free();
        IntPtr screen = W32.GetDC(IntPtr.Zero);
        memDc = Native.CreateCompatibleDC(screen);
        W32.ReleaseDC(IntPtr.Zero, screen);
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        dib = Native.CreateDIBSection(memDc, ref bi, 0, out bits, IntPtr.Zero, 0);
        oldBmp = W32.SelectObject(memDc, dib);
        surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), bits, w * 4);
        capW = w; capH = h;
    }

    void Free()
    {
        surface?.Dispose(); surface = null;
        if (memDc != IntPtr.Zero)
        {
            W32.SelectObject(memDc, oldBmp);
            Native.DeleteObject(dib);
            Native.DeleteDC(memDc);
            memDc = IntPtr.Zero;
        }
    }

    /// <summary>Начать кадр. clip — участок (в DIP), который перерисовываем; null — всё окно.</summary>
    protected SKCanvas BeginDraw(SKRect? clip = null)
    {
        var c = surface.Canvas;
        c.RestoreToCount(1);
        c.ResetMatrix();
        c.Save();
        if (clip.HasValue)
        {
            var r = clip.Value;
            c.ClipRect(new SKRect(r.Left * Scale - 2, r.Top * Scale - 2, r.Right * Scale + 2, r.Bottom * Scale + 2));
        }
        else c.ClipRect(new SKRect(0, 0, W, H));
        c.Clear(SKColors.Transparent);
        c.Scale(Scale);
        return c;
    }

    protected void EndDraw()
    {
        surface.Canvas.RestoreToCount(1);
        surface.Canvas.Flush();
        W32.GdiFlush();
        var dst = new POINT { X = X, Y = Y };
        var size = new SIZE { cx = W, cy = H };
        var src = new POINT();
        var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        W32.UpdateLayeredWindow(Hwnd, IntPtr.Zero, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
        if (!Visible) { Native.ShowWindow(Hwnd, 4 /*SW_SHOWNOACTIVATE*/); Visible = true; }
    }

    public void Hide()
    {
        if (!Visible) return;
        Native.ShowWindow(Hwnd, 0);
        Visible = false;
    }

    public bool IsShown => Visible;

    public void Topmost() => Native.SetWindowPos(Hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);

    /// <summary>Исключить окно из снимков экрана (нужно для настоящего размытия: иначе размоем сами себя).</summary>
    public void ExcludeFromCapture(bool on) => W32.SetWindowDisplayAffinity(Hwnd, on ? 0x11u : 0u);

    public virtual void Destroy()
    {
        map.Remove(Hwnd);
        W32.DestroyWindow(Hwnd);
        Free();
    }
}

/// <summary>Общий цикл кадров. В покое почти спит; во время анимации — синхронно с частотой экрана.</summary>
public interface IFrame { int Frame(float dt); } // 0 — покой, 1 — редкая анимация (~25 к/с), 2 — плавная

public static class Frames
{
    static readonly List<IFrame> items = new();
    static DispatcherQueueTimer timer;
    static readonly Stopwatch sw = Stopwatch.StartNew();
    static double last;
    static bool hiRes, paused;

    public static void Add(IFrame f) { if (!items.Contains(f)) items.Add(f); Kick(); }
    public static void Remove(IFrame f) => items.Remove(f);

    public static void Start(DispatcherQueue dq)
    {
        timer = dq.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16);
        timer.IsRepeating = true;
        timer.Tick += (s, e) => Tick();
        timer.Start();
    }

    /// <summary>Разбудить цикл немедленно (после ввода или события).</summary>
    public static void Kick()
    {
        if (timer == null || paused) return;
        if (timer.Interval.TotalMilliseconds > 16) { timer.Interval = TimeSpan.FromMilliseconds(1); }
    }

    public static void Pause(bool p)
    {
        paused = p;
        if (timer == null) return;
        if (p) { timer.Stop(); SetHiRes(false); }
        else { last = sw.Elapsed.TotalSeconds; timer.Interval = TimeSpan.FromMilliseconds(16); timer.Start(); }
    }

    static void SetHiRes(bool on)
    {
        if (on == hiRes) return;
        hiRes = on;
        if (on) W32.timeBeginPeriod(1); else W32.timeEndPeriod(1);
    }

    static void Tick()
    {
        double now = sw.Elapsed.TotalSeconds;
        float dt = (float)Math.Clamp(now - last, 0.001, 0.05);
        last = now;
        int level = 0;
        foreach (var f in items.ToArray())
        {
            try { level = Math.Max(level, f.Frame(dt)); }
            catch (Exception ex) { Log.Write(ex); }
        }
        if (level == 2)
        {
            SetHiRes(true);
            timer.Interval = TimeSpan.FromMilliseconds(1);
            try { if (W32.DwmFlush() != 0) timer.Interval = TimeSpan.FromMilliseconds(15); } catch { timer.Interval = TimeSpan.FromMilliseconds(15); }
        }
        else
        {
            SetHiRes(false);
            timer.Interval = TimeSpan.FromMilliseconds(level == 1 ? 40 : 250);
        }
    }
}
