using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using MyNotch.Render;

namespace MyNotch.Core;

/// <summary>
/// Живые обои: видео играет за значками рабочего стола.
/// Окно встраивается в слой обоев Windows (WorkerW), картинку рисует видеодекодер Windows прямо в композицию —
/// без копирования кадров через процессор. На паузу встаёт в играх, при развёрнутых окнах и от батареи.
/// </summary>
public static class LiveWallpaper
{
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint action, uint param, System.Text.StringBuilder sb, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool SystemParametersInfoSet(uint action, uint param, string value, uint flags);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus s);
    [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(DqOptions o, out IntPtr controller);
    [StructLayout(LayoutKind.Sequential)] struct DqOptions { public int dwSize, threadType, apartmentType; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct PowerStatus { public byte AC, Battery, Percent, Saver; public int LifeTime, FullLifeTime; }

    public static string Status { get; private set; } = "";
    public static bool Running => hwnd != IntPtr.Zero;

    static Thread thread;
    static uint tid;
    static IntPtr hwnd, host;
    static Windows.System.DispatcherQueue wq;
    static Windows.Media.Playback.MediaPlayer player;
    static Windows.UI.Composition.Compositor comp;
    static object target;
    static string curPath = "";
    static bool paused;
    static DispatcherQueueTimer watch;
    static WndProc proc;
    static bool classDone;

    /// <summary>Применить настройки (вызывается при старте и при каждом изменении настроек).</summary>
    public static void Apply()
    {
        var s = Store.S;
        bool want = s.WallpaperOn && !string.IsNullOrWhiteSpace(s.WallpaperPath) && File.Exists(s.WallpaperPath);
        if (!want)
        {
            if (Running) Stop();
            Status = s.WallpaperOn ? "Файл не найден" : "";
            return;
        }
        if (Running && string.Equals(curPath, s.WallpaperPath, StringComparison.OrdinalIgnoreCase)) { Post(UpdateLook); return; }
        Stop();
        StartThread(s.WallpaperPath);
        if (watch == null && AppHost.Dq != null)
        {
            watch = AppHost.Dq.CreateTimer();
            watch.Interval = TimeSpan.FromSeconds(1.5);
            watch.Tick += (_, _) => Watch();
            watch.Start();
        }
    }

    static void Post(Action a) { try { wq?.TryEnqueue(() => { try { a(); } catch (Exception ex) { Log.Write(ex); } }); } catch { } }

    // ---------- окно в слое обоев ----------
    static IntPtr FindHost(out IntPtr insertAfter, out string mode)
    {
        insertAfter = IntPtr.Zero; mode = "";
        IntPtr progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;
        // просим Проводник создать слой WorkerW за значками
        Native.SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);
        Native.SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);
        IntPtr worker = IntPtr.Zero;
        Native.EnumWindows((h, l) =>
        {
            if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                worker = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        if (worker != IntPtr.Zero) { mode = "WorkerW"; return worker; }
        // Windows 11 24H2: значки и слой обоев — дети Progman; встаём между ними
        IntPtr defView = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView != IntPtr.Zero) { insertAfter = defView; mode = "Progman (24H2)"; return progman; }
        return IntPtr.Zero;
    }

    static void StartThread(string path)
    {
        curPath = path;
        var ready = new ManualResetEventSlim(false);
        thread = new Thread(() => Run(path, ready)) { IsBackground = true, Name = "Floe wallpaper" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait(4000);
    }

    static void Run(string path, ManualResetEventSlim ready)
    {
        try
        {
            tid = W32.GetCurrentThreadId();
            CreateDispatcherQueueController(new DqOptions { dwSize = Marshal.SizeOf<DqOptions>(), threadType = 2, apartmentType = 2 }, out _);
            wq = Windows.System.DispatcherQueue.GetForCurrentThread();
            if (!classDone)
            {
                proc = (h, m, w, l) => W32.DefWindowProc(h, m, w, l);
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                    hInstance = W32.GetModuleHandle(null),
                    lpszClassName = "FloeWallpaper4"
                };
                W32.RegisterClassEx(ref wc);
                classDone = true;
            }
            host = FindHost(out IntPtr after, out string mode);
            if (host == IntPtr.Zero) { Status = "Не удалось найти слой обоев Windows"; Log.Write("обои: " + Status); ready.Set(); return; }

            int vx = Native.GetSystemMetrics(76), vy = Native.GetSystemMetrics(77), vw = Native.GetSystemMetrics(78), vh = Native.GetSystemMetrics(79);
            // WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS; NOREDIRECTIONBITMAP — рисует только композиция
            hwnd = W32.CreateWindowEx(0x200000 | 0x08000000, "FloeWallpaper4", "", 0x40000000 | 0x10000000 | 0x04000000, 0, 0, vw, vh, host, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
            if (hwnd == IntPtr.Zero) { Status = "Windows не дала создать окно обоев"; Log.Write("обои: " + Status); ready.Set(); return; }
            SetParent(hwnd, host);
            // позиция — от левого верхнего угла всех мониторов
            Native.SetWindowPos(hwnd, after == IntPtr.Zero ? IntPtr.Zero : after, 0, 0, vw, vh, 0x10 /*NOACTIVATE*/ | (after == IntPtr.Zero ? 0x4u /*NOZORDER*/ : 0u));

            comp = new Windows.UI.Composition.Compositor();
            target = GlassBlur.Backing.CreateTarget(comp, hwnd, false);
            var root = comp.CreateContainerVisual();
            ((Windows.UI.Composition.Desktop.DesktopWindowTarget)target).Root = root;

            player = new Windows.Media.Playback.MediaPlayer
            {
                IsLoopingEnabled = true,
                AutoPlay = true,
                IsMuted = !Store.S.WallpaperSound,
                Volume = Store.S.WallpaperVolume / 100.0,
                Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(path))
            };
            player.CommandManager.IsEnabled = false;   // не лезть в «Сейчас играет» Windows
            var mons = Monitors.All();
            int maxW = mons.Max(m => m.Bounds.Right - m.Bounds.Left), maxH = mons.Max(m => m.Bounds.Bottom - m.Bounds.Top);
            player.SetSurfaceSize(new Windows.Foundation.Size(maxW, maxH));
            var surface = player.GetSurface(comp);
            var list = Store.S.WallpaperAllMonitors ? mons : mons.Where(m => m.Primary).ToList();
            foreach (var m in list)
            {
                var brush = comp.CreateSurfaceBrush(surface.CompositionSurface);
                brush.Stretch = Stretch();
                var sp = comp.CreateSpriteVisual();
                sp.Brush = brush;
                sp.Offset = new System.Numerics.Vector3(m.Bounds.Left - vx, m.Bounds.Top - vy, 0);
                sp.Size = new System.Numerics.Vector2(m.Bounds.Right - m.Bounds.Left, m.Bounds.Bottom - m.Bounds.Top);
                var bg = comp.CreateSpriteVisual();      // чёрные поля для режима «вписать»
                bg.Brush = comp.CreateColorBrush(new Windows.UI.Color { A = 255, R = 0, G = 0, B = 0 });
                bg.Offset = sp.Offset; bg.Size = sp.Size;
                root.Children.InsertAtTop(bg);
                root.Children.InsertAtTop(sp);
            }
            player.Play();
            paused = false;
            Status = "Играет · " + Path.GetFileName(path);
            Log.Write($"обои: запущены ({mode}) — {Path.GetFileName(path)}");
        }
        catch (Exception ex) { Status = "Ошибка: " + ex.Message; Log.Write(ex); }
        ready.Set();
        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
        // выход из цикла — уборка на этом же потоке
        try { player?.Pause(); player?.Dispose(); } catch { }
        player = null;
        try { if (hwnd != IntPtr.Zero) W32.DestroyWindow(hwnd); } catch { }
        hwnd = IntPtr.Zero; target = null; comp = null; wq = null;
    }

    static Windows.UI.Composition.CompositionStretch Stretch() => Store.S.WallpaperFit switch
    {
        1 => Windows.UI.Composition.CompositionStretch.Uniform,
        2 => Windows.UI.Composition.CompositionStretch.Fill,
        _ => Windows.UI.Composition.CompositionStretch.UniformToFill
    };

    static void UpdateLook()
    {
        if (player == null || comp == null) return;
        player.IsMuted = !Store.S.WallpaperSound;
        player.Volume = Store.S.WallpaperVolume / 100.0;
        var root = ((Windows.UI.Composition.Desktop.DesktopWindowTarget)target).Root as Windows.UI.Composition.ContainerVisual;
        if (root == null) return;
        foreach (var v in root.Children)
            if (v is Windows.UI.Composition.SpriteVisual sv && sv.Brush is Windows.UI.Composition.CompositionSurfaceBrush b) b.Stretch = Stretch();
    }

    public static void Stop()
    {
        if (thread == null) return;
        try { PostThreadMessage(tid, 0x0012 /*WM_QUIT*/, IntPtr.Zero, IntPtr.Zero); } catch { }
        thread.Join(2000);
        thread = null; curPath = "";
        Status = "";
        RepaintDesktop();
        Log.Write("обои: выключены");
    }

    /// <summary>Вернуть обычные обои Windows на место (перерисовать рабочий стол).</summary>
    public static void RepaintDesktop()
    {
        try
        {
            var sb = new System.Text.StringBuilder(520);
            if (SystemParametersInfo(0x0073 /*SPI_GETDESKWALLPAPER*/, (uint)sb.Capacity, sb, 0))
                SystemParametersInfoSet(0x0014 /*SPI_SETDESKWALLPAPER*/, 0, sb.ToString(), 0x2 /*SENDCHANGE*/);
        }
        catch { }
    }

    // ---------- пауза в играх, при развёрнутых окнах и от батареи ----------
    static void Watch()
    {
        if (!Store.S.WallpaperOn) return;
        if (thread != null && hwnd != IntPtr.Zero && !Native.IsWindow(host))
        {
            Log.Write("обои: Проводник перезапустился — встраиваюсь заново");
            string p = curPath; Stop(); StartThread(p); return;
        }
        if (player == null) return;
        bool pause = Power.Sleeping || (Store.S.WallpaperPauseMax && ForegroundCovers()) || (Store.S.WallpaperPauseBattery && OnBattery());
        if (pause == paused) return;
        paused = pause;
        Post(() => { if (pause) player?.Pause(); else player?.Play(); });
    }

    static bool OnBattery() => GetSystemPowerStatus(out var st) && st.AC == 0;

    static bool ForegroundCovers()
    {
        IntPtr f = Native.GetForegroundWindow();
        if (f == IntPtr.Zero) return false;
        string cls = Native.ClassOf(f);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        if (Native.IsZoomed(f)) return true;
        if (!Native.GetWindowRect(f, out RECT r)) return false;
        var m = Monitors.All().FirstOrDefault(x => x.Handle == Native.MonitorFromWindow(f, 2));
        if (m == null) return false;
        return r.Left <= m.Bounds.Left && r.Top <= m.Bounds.Top && r.Right >= m.Bounds.Right && r.Bottom >= m.Bounds.Bottom;
    }
}
