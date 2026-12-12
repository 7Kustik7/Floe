using System.Runtime.InteropServices;
using MyNotch.Core;
using SkiaSharp;

namespace MyNotch.Render;

/// <summary>
/// Настоящее «жидкое стекло»: Windows сама размывает всё, что под окном (как у меню «Пуск»),
/// в реальном времени и без нагрузки на процессор. Форма окна (регион) повторяет островок,
/// чтобы размытие было только внутри него.
/// </summary>
public static class GlassBlur
{
    [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }
    [StructLayout(LayoutKind.Sequential)] struct WinCompAttrData { public int Attribute; public IntPtr Data; public int SizeOfData; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WinCompAttrData d);

    static bool logged;

    /// <summary>Блики «жидкого стекла»: светлый ободок (ярче сверху), мягкий блик в верхней части и лёгкая тень снизу внутри.</summary>
    public static void DrawLiquid(SKCanvas c, SKPath path, SKRect r, float a)
    {
        byte A(int v) => (byte)Math.Clamp((int)(v * a), 0, 255);
        // верхний блик
        using (var sh = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Top + r.Height * 0.55f),
            new[] { new SKColor(255, 255, 255, A(46)), new SKColor(255, 255, 255, 0) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { IsAntialias = true, Shader = sh })
            c.DrawPath(path, p);
        // лёгкое затемнение у нижнего края — объём
        using (var sh = SKShader.CreateLinearGradient(new SKPoint(0, r.Bottom - Math.Min(24, r.Height * 0.4f)), new SKPoint(0, r.Bottom),
            new[] { new SKColor(0, 0, 0, 0), new SKColor(0, 0, 0, A(40)) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { IsAntialias = true, Shader = sh })
            c.DrawPath(path, p);
        // ободок: яркий сверху, почти пропадает по бокам, снова светлее снизу — как преломление по краю
        c.Save();
        c.ClipPath(path, SKClipOperation.Intersect, true);
        using (var sh = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom),
            new[] { new SKColor(255, 255, 255, A(190)), new SKColor(255, 255, 255, A(36)), new SKColor(255, 255, 255, A(26)), new SKColor(255, 255, 255, A(110)) },
            new[] { 0f, 0.35f, 0.7f, 1f }, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, Shader = sh })
            c.DrawPath(path, p);
        c.Restore();
    }

    public static void SetAccent(IntPtr hwnd, bool on)
    {
        try
        {
            // 3 = размытие под окном; 0 = выключено
            var acc = new AccentPolicy { AccentState = on ? 3 : 0, AccentFlags = 0, GradientColor = 0 };
            int size = Marshal.SizeOf<AccentPolicy>();
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(acc, p, false);
                var d = new WinCompAttrData { Attribute = 19, Data = p, SizeOfData = size };
                int ok = SetWindowCompositionAttribute(hwnd, ref d);
                if (on && !logged) { logged = true; Log.Write("стекло: размытие Windows " + (ok != 0 ? "включено" : "НЕ включилось")); }
            }
            finally { Marshal.FreeHGlobal(p); }
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    /// <summary>Регион окна по контуру (в пикселях экрана). null-контур — пустой регион.</summary>
    public static IntPtr RegionOf(SKPath path, float scale)
    {
        if (path == null) return Native.CreateRectRgn(0, 0, 0, 0);
        using var p = new SKPath(path);
        p.Transform(SKMatrix.CreateScale(scale, scale));
        using var region = new SKRegion();
        region.SetPath(p);
        IntPtr result = Native.CreateRectRgn(0, 0, 0, 0);
        using var it = region.CreateRectIterator();
        while (it.Next(out SKRectI r))
        {
            IntPtr part = Native.CreateRectRgn(r.Left, r.Top, r.Right, r.Bottom);
            Native.CombineRgn(result, result, part, 2); // RGN_OR
            Native.DeleteObject(part);
        }
        return result;
    }

    /// <summary>
    /// Слой размытия под островком/панелью. Отдельное окно без своей картинки (NOREDIRECTIONBITMAP),
    /// внутри — системная композиция: размытый фон рабочего стола (HostBackdrop), обрезанный
    /// скруглённым прямоугольником. Так размытие строго повторяет форму, а не весь прямоугольник окна.
    /// Живёт в своём потоке со своей очередью — композиция Windows требует её на потоке.
    /// </summary>
    public sealed class Backing
    {
        struct State { public int X, Y, W, H; public float Radius, ExtendTop; public bool Visible; public IntPtr Above; }

        [StructLayout(LayoutKind.Sequential)] struct DqOptions { public int dwSize, threadType, apartmentType; }
        [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(DqOptions o, out IntPtr controller);
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] static extern void PostQuitMessage(int code);

        const uint WM_APPLY = 0x8001, WM_QUIT_BK = 0x8002;
        static WndProc proc;
        static bool registered;
        static readonly Dictionary<IntPtr, Backing> byHwnd = new();

        IntPtr hwnd;
        readonly object gate = new();
        State want, applied;
        bool failed;
        Windows.UI.Composition.Compositor comp;
        Windows.UI.Composition.SpriteVisual sprite;
        Windows.UI.Composition.CompositionRoundedRectangleGeometry geom;
        object target; // держим ссылку, иначе композиция исчезнет
        readonly ManualResetEventSlim ready = new(false);

        public Backing()
        {
            var t = new Thread(Run) { IsBackground = true, Name = "Floe glass" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            ready.Wait(3000);
        }

        void Run()
        {
            try
            {
                CreateDispatcherQueueController(new DqOptions { dwSize = Marshal.SizeOf<DqOptions>(), threadType = 2, apartmentType = 2 }, out _);
                lock (byHwnd)
                {
                    if (!registered)
                    {
                        proc = Proc;
                        var wc = new WNDCLASSEX
                        {
                            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                            hInstance = W32.GetModuleHandle(null),
                            lpszClassName = "FloeGlass4"
                        };
                        W32.RegisterClassEx(ref wc);
                        registered = true;
                    }
                }
                // TOOLWINDOW | TOPMOST | NOACTIVATE | TRANSPARENT | NOREDIRECTIONBITMAP
                hwnd = W32.CreateWindowEx(0x80 | 0x8 | 0x8000000 | 0x20 | 0x200000, "FloeGlass4", "", 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
                lock (byHwnd) byHwnd[hwnd] = this;
                int on = 1; Native.DwmSetWindowAttribute(hwnd, 17, ref on, 4);            // DWMWA_USE_HOSTBACKDROPBRUSH
                int nr = 1; Native.DwmSetWindowAttribute(hwnd, 33, ref nr, 4);            // без скругления окна
                int none = unchecked((int)0xFFFFFFFE); Native.DwmSetWindowAttribute(hwnd, 34, ref none, 4); // без рамки

                comp = new Windows.UI.Composition.Compositor();
                target = CreateTarget(comp, hwnd);
                sprite = comp.CreateSpriteVisual();
                sprite.Brush = comp.CreateHostBackdropBrush();
                geom = comp.CreateRoundedRectangleGeometry();
                sprite.Clip = comp.CreateGeometricClip(geom);
                ((Windows.UI.Composition.Desktop.DesktopWindowTarget)target).Root = sprite;
                if (!logged) { logged = true; Log.Write("стекло: размытие через композицию Windows включено"); }
            }
            catch (Exception ex) { failed = true; Log.Write(ex); }
            ready.Set();
            if (failed || hwnd == IntPtr.Zero) return;
            while (GetMessage(out MSG m, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); }
        }

        // ICompositorDesktopInterop::CreateDesktopWindowTarget — 4-й метод (после IUnknown)
        public static unsafe object CreateTarget(Windows.UI.Composition.Compositor c, IntPtr h, bool topmost = true)
        {
            IntPtr unk = ((WinRT.IWinRTObject)c).NativeObject.ThisPtr;
            Guid iid = new("29E691FA-4567-4DCA-B319-D0F207EB6807");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unk, ref iid, out IntPtr interop));
            try
            {
                var vtbl = *(IntPtr**)interop;
                var create = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, IntPtr*, int>)vtbl[3];
                IntPtr t;
                Marshal.ThrowExceptionForHR(create(interop, h, topmost ? 1 : 0, &t));
                return Windows.UI.Composition.Desktop.DesktopWindowTarget.FromAbi(t);
            }
            finally { Marshal.Release(interop); }
        }

        static IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == WM_APPLY) { Backing b; lock (byHwnd) byHwnd.TryGetValue(h, out b); b?.Apply(); return IntPtr.Zero; }
            if (m == WM_QUIT_BK) { W32.DestroyWindow(h); PostQuitMessage(0); return IntPtr.Zero; }
            if (m == 0x84) return new IntPtr(-1); // мышь — насквозь
            return W32.DefWindowProc(h, m, w, l);
        }

        // выполняется в потоке стекла
        void Apply()
        {
            State s; lock (gate) s = want;
            try
            {
                if (!s.Visible) { if (applied.Visible) Native.ShowWindow(hwnd, 0); applied = s; return; }
                int ext = (int)Math.Ceiling(s.ExtendTop);
                if (s.X != applied.X || s.Y != applied.Y || s.W != applied.W || s.H != applied.H || !applied.Visible || s.Above != applied.Above)
                    Native.SetWindowPos(hwnd, s.Above, s.X, s.Y, Math.Max(1, s.W), Math.Max(1, s.H), 0x10 | 0x40);
                var size = new System.Numerics.Vector2(s.W, s.H + ext);
                sprite.Size = new System.Numerics.Vector2(s.W, s.H);
                geom.Offset = new System.Numerics.Vector2(0, -ext);   // у выреза верхние углы уходят за край экрана
                geom.Size = size;
                geom.CornerRadius = new System.Numerics.Vector2(s.Radius, s.Radius);
                applied = s;
            }
            catch (Exception ex) { Log.Write(ex); }
        }

        /// <summary>Показать размытие в прямоугольнике (пиксели экрана) со скруглением radius (пиксели).
        /// extendTop — на сколько продлить форму вверх (для выреза, приклеенного к краю).</summary>
        public void Show(IntPtr above, int x, int y, int w, int h, float radius, float extendTop = 0)
        {
            if (failed || hwnd == IntPtr.Zero) return;
            lock (gate) want = new State { X = x, Y = y, W = w, H = h, Radius = radius, ExtendTop = extendTop, Visible = true, Above = above };
            Native.PostMessage(hwnd, WM_APPLY, IntPtr.Zero, IntPtr.Zero);
        }

        public void Hide()
        {
            if (failed || hwnd == IntPtr.Zero) return;
            lock (gate) { if (!want.Visible) return; want.Visible = false; }
            Native.PostMessage(hwnd, WM_APPLY, IntPtr.Zero, IntPtr.Zero);
        }

        public bool Failed => failed;

        public void Destroy()
        {
            if (hwnd != IntPtr.Zero) Native.PostMessage(hwnd, WM_QUIT_BK, IntPtr.Zero, IntPtr.Zero);
        }
    }

    [DllImport("gdi32.dll")] static extern IntPtr GetStockObject(int obj);
}
