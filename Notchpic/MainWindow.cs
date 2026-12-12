using System.Diagnostics;
using System.Runtime.InteropServices;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Окно Notchpic: своё оформление (тёмная карточка со скруглением и тенью), рисуется Skia.</summary>
public sealed partial class MainWindow
{
    public const string ClassName = "FloeStudioWnd";

    // ----- Win32 -----
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint key, ref BLENDFUNCTION blend, uint flags);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr fn);
    [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hgt, bool repaint);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr inst, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    static WndProc proc;
    IntPtr hwnd;
    float sc = 1f;
    int W, H;
    IntPtr memDc, dib, oldBmp, bits;
    SKSurface surface;
    IntPtr arrow, hand, ibeam;

    // логические размеры окна (с полями под тень)
    const float WD = 1010, HD = 700, M = 16, TitleH = 52, SideW = 236;

    readonly UiState ui = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    double lastFrame;
    bool timerFast, timerSlow;
    float mx = -1, my = -1;
    bool mouseDown;
    Zone dragZone;
    long pendingSaveAt;

    public MainWindow(bool welcomeMode = false)
    {
        welcome = welcomeMode;
        arrow = W32.LoadCursor(IntPtr.Zero, (IntPtr)32512);
        hand = W32.LoadCursor(IntPtr.Zero, (IntPtr)32649);
        ibeam = W32.LoadCursor(IntPtr.Zero, (IntPtr)32513);
        string ico = Path.Combine(AppContext.BaseDirectory, "Assets", "MyNotch.ico");
        IntPtr bigIcon = File.Exists(ico) ? LoadImage(IntPtr.Zero, ico, 1, 32, 32, 0x10) : IntPtr.Zero;
        IntPtr smallIcon = File.Exists(ico) ? LoadImage(IntPtr.Zero, ico, 1, 16, 16, 0x10) : IntPtr.Zero;
        proc = Proc;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
            hInstance = W32.GetModuleHandle(null),
            hCursor = arrow,
            hIcon = bigIcon,
            hIconSm = smallIcon,
            lpszClassName = ClassName
        };
        W32.RegisterClassEx(ref wc);
        // LAYERED | APPWINDOW; обычное окно приложения с кнопкой на панели задач
        hwnd = W32.CreateWindowEx(0x80000 | 0x40000, ClassName, "Floe Studio", 0x80000000 | 0x20000 /*MINIMIZEBOX*/ | 0x80000 /*SYSMENU*/,
            0, 0, 100, 100, IntPtr.Zero, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
        if (bigIcon != IntPtr.Zero) { SendMessage(hwnd, 0x80, (IntPtr)1, bigIcon); SendMessage(hwnd, 0x80, IntPtr.Zero, smallIcon); }
        InitPages();
    }

    public void Show()
    {
        // по центру монитора, на котором курсор
        var mon = Monitors.Pick(-2);
        sc = Monitors.DpiOf(mon.Handle) / 96f;
        W = (int)Math.Round(WD * sc); H = (int)Math.Round(HD * sc);
        var wa = mon.Work;
        int x = wa.Left + (wa.Right - wa.Left - W) / 2, y = wa.Top + Math.Max(0, (wa.Bottom - wa.Top - H) / 2);
        MoveWindow(hwnd, x, y, W, H, false);
        Alloc();
        Render();
        Native.ShowWindow(hwnd, 5);
        Native.SetForegroundWindow(hwnd);
    }

    void Alloc()
    {
        surface?.Dispose();
        if (memDc != IntPtr.Zero) { W32.SelectObject(memDc, oldBmp); Native.DeleteObject(dib); Native.DeleteDC(memDc); }
        IntPtr screen = W32.GetDC(IntPtr.Zero);
        memDc = Native.CreateCompatibleDC(screen);
        W32.ReleaseDC(IntPtr.Zero, screen);
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = W, biHeight = -H, biPlanes = 1, biBitCount = 32 };
        dib = Native.CreateDIBSection(memDc, ref bi, 0, out bits, IntPtr.Zero, 0);
        oldBmp = W32.SelectObject(memDc, dib);
        surface = SKSurface.Create(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul), bits, W * 4);
    }

    // ----- кадры: таймер работает только пока что-то движется -----
    public void Invalidate()
    {
        if (!timerFast) { SetTimer(hwnd, (IntPtr)1, 15, IntPtr.Zero); timerFast = true; }
    }

    void Frame()
    {
        double now = clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Clamp(now - lastFrame, 0.001, 0.05);
        lastFrame = now;
        StepScroll(dt);
        Render(dt);
        if (pendingSaveAt > 0 && Environment.TickCount64 >= pendingSaveAt) { pendingSaveAt = 0; Store.SaveMerged(); }
        bool moving = ui.Busy || ScrollMoving || pendingSaveAt > 0;
        if (!moving && timerFast) { KillTimer(hwnd, (IntPtr)1); timerFast = false; }
        bool blink = (focused != null && focused.Focused) || recordId != null;
        if (blink && !timerSlow) { SetTimer(hwnd, (IntPtr)2, 500, IntPtr.Zero); timerSlow = true; }
        if (!blink && timerSlow) { KillTimer(hwnd, (IntPtr)2); timerSlow = false; }
    }

    /// <summary>Настройка изменилась: применить тему и сохранить (с небольшой задержкой для ползунков).</summary>
    public void Changed(bool soon = false)
    {
        Store.S.Fix();
        Themes.Apply();
        if (soon) pendingSaveAt = Environment.TickCount64 + 180;
        else { pendingSaveAt = 0; Store.SaveMerged(); }
        Invalidate();
    }

    void Render(float dt = 0.016f)
    {
        var c = surface.Canvas;
        c.RestoreToCount(1);
        c.ResetMatrix();
        c.Clear(SKColors.Transparent);
        c.Scale(sc);
        ui.BeginFrame(dt);
        Gfx.Alpha = 1;
        Gfx.FontScale = 1f;
        Paint(c, dt);
        c.Flush();
        W32.GdiFlush();
        var size = new SIZE { cx = W, cy = H };
        var src = new POINT();
        var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(hwnd, IntPtr.Zero, IntPtr.Zero, ref size, memDc, ref src, 0, ref blend, 2);
    }

    // ----- окно -----
    IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        try
        {
            switch (m)
            {
                case 0x84: // WM_NCHITTEST: шапка окна — перетаскивание
                {
                    GetWindowRect(h, out RECT r);
                    float x = ((short)(l.ToInt64() & 0xFFFF) - r.Left) / sc, y = ((short)((l.ToInt64() >> 16) & 0xFFFF) - r.Top) / sc;
                    if (y >= M && y <= M + TitleH && x >= M && x <= WD - M - 96) return (IntPtr)2;
                    return (IntPtr)1;
                }
                case 0x20: // WM_SETCURSOR
                    if ((l.ToInt64() & 0xFFFF) == 1)
                    {
                        var z = ui.Hit(mx, my);
                        W32.SetCursor(z == null ? arrow : z.Cursor == 2 ? ibeam : z.Cursor == 0 ? arrow : hand);
                        return (IntPtr)1;
                    }
                    break;
                case 0x200: // WM_MOUSEMOVE
                {
                    mx = W32.LoWord(l) / sc; my = W32.HiWord(l) / sc;
                    if (mouseDown && dragZone?.Drag != null) dragZone.Drag(mx, my + (InContent(dragZone) ? 0 : 0));
                    ui.UpdateHover(mx, my);
                    var t = new TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf<TRACKMOUSEEVENT>(), dwFlags = 2, hwndTrack = h };
                    W32.TrackMouseEvent(ref t);
                    Invalidate();
                    return IntPtr.Zero;
                }
                case 0x2A3: mx = my = -1; ui.HoverId = null; Invalidate(); return IntPtr.Zero; // WM_MOUSELEAVE
                case 0x201: // WM_LBUTTONDOWN
                {
                    mx = W32.LoWord(l) / sc; my = W32.HiWord(l) / sc;
                    W32.SetCapture(h);
                    mouseDown = true;
                    var z = ui.Hit(mx, my);
                    ui.PressId = z?.Id;
                    if (z == null || !z.Id.StartsWith("tf:")) BlurField();
                    if (dropId != null && (z == null || !z.Id.StartsWith("dd:"))) { dropId = null; }
                    dragZone = z?.Drag != null ? z : null;
                    dragZone?.Drag(mx, my);
                    Invalidate();
                    return IntPtr.Zero;
                }
                case 0x202: // WM_LBUTTONUP
                {
                    mx = W32.LoWord(l) / sc; my = W32.HiWord(l) / sc;
                    W32.ReleaseCapture();
                    mouseDown = false;
                    var z = ui.Hit(mx, my);
                    string p = ui.PressId; ui.PressId = null;
                    if (dragZone != null) { dragZone = null; if (pendingSaveAt > 0) pendingSaveAt = 1; }
                    else if (z != null && z.Id == p) z.Click?.Invoke();
                    Invalidate();
                    return IntPtr.Zero;
                }
                case 0x20A: // WM_MOUSEWHEEL
                {
                    int delta = (short)((w.ToInt64() >> 16) & 0xFFFF);
                    Wheel(delta);
                    return IntPtr.Zero;
                }
                case 0x100: // WM_KEYDOWN
                case 0x104:
                    if (KeyDown((int)w.ToInt64())) return IntPtr.Zero;
                    break;
                case 0x102: // WM_CHAR
                    if (focused != null && focused.Focused) { char ch = (char)w.ToInt64(); if (ch >= ' ') { focused.Char(ch); Invalidate(); } }
                    return IntPtr.Zero;
                case 0x113: // WM_TIMER
                    Frame();
                    return IntPtr.Zero;
                case 0x6: // WM_ACTIVATE
                    Invalidate();
                    break;
                case 0x2E0: // WM_DPICHANGED
                {
                    sc = (w.ToInt64() & 0xFFFF) / 96f;
                    var r = Marshal.PtrToStructure<RECT>(l);
                    W = (int)Math.Round(WD * sc); H = (int)Math.Round(HD * sc);
                    MoveWindow(h, r.Left, r.Top, W, H, false);
                    Alloc();
                    Invalidate();
                    return IntPtr.Zero;
                }
                case 0x10: // WM_CLOSE
                    if (recordId != null) Bridge.Send(Bridge.ResumeHotkeys);
                    if (pendingSaveAt > 0) Store.SaveMerged();
                    W32.DestroyWindow(h);
                    return IntPtr.Zero;
                case 0x2: // WM_DESTROY
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }
        }
        catch (Exception ex) { Log.Write("Floe Studio: " + ex); }
        return W32.DefWindowProc(h, m, w, l);
    }

    static bool InContent(Zone z) => false;

    void Minimize() => Native.ShowWindow(hwnd, 6);
    void Close() => Native.PostMessage(hwnd, 0x10, IntPtr.Zero, IntPtr.Zero);
}
