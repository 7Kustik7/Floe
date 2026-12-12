using System.Runtime.InteropServices;
using MyNotch.Core;

namespace MyNotch.Island;

[StructLayout(LayoutKind.Sequential)]
public struct DWM_THUMBNAIL_PROPERTIES
{
    public uint dwFlags;
    public RECT rcDestination, rcSource;
    public byte opacity;
    [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
    [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
}

/// <summary>Системные функции, нужные только нижней панели: живые превью окон, мигание, раскладка клавиатуры.</summary>
public static class DockNative
{
    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
    [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("gdi32.dll")] public static extern IntPtr GetStockObject(int obj);
}

/// <summary>
/// Маленькое окно-подложка для живого превью окна (DWM-миниатюра). Пропускает мышь насквозь —
/// клики получает сама панель, которая рисует карточку под ним.
/// </summary>
public sealed class ThumbHost
{
    static WndProc proc;
    static bool registered;
    public readonly IntPtr Hwnd;
    IntPtr thumb, src;
    bool visible;

    public ThumbHost(IntPtr owner)
    {
        if (!registered)
        {
            proc = (h, m, w, l) => W32.DefWindowProc(h, m, w, l);
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                hInstance = W32.GetModuleHandle(null),
                hbrBackground = DockNative.GetStockObject(4), // чёрная кисть
                lpszClassName = "FloeThumb4"
            };
            W32.RegisterClassEx(ref wc);
            registered = true;
        }
        // LAYERED | TRANSPARENT | TOOLWINDOW | TOPMOST | NOACTIVATE
        Hwnd = W32.CreateWindowEx(0x80000 | 0x20 | 0x80 | 0x8 | 0x8000000, "FloeThumb4", "", 0x80000000, 0, 0, 1, 1, owner, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
        Native.SetLayeredWindowAttributes(Hwnd, 0, 0, 2);
        int round = 3; // скругление Windows 11 (на Windows 10 просто игнорируется)
        Native.DwmSetWindowAttribute(Hwnd, 33, ref round, 4);
    }

    public void Show(IntPtr source, int x, int y, int w, int h, byte alpha)
    {
        if (source != src)
        {
            Unregister();
            src = source;
            if (DockNative.DwmRegisterThumbnail(Hwnd, src, out thumb) != 0) thumb = IntPtr.Zero;
        }
        Native.SetWindowPos(Hwnd, new IntPtr(-1), x, y, Math.Max(1, w), Math.Max(1, h), 0x10 | 0x40); // NOACTIVATE | SHOWWINDOW
        Native.SetLayeredWindowAttributes(Hwnd, 0, alpha, 2);
        visible = true;
        if (thumb == IntPtr.Zero) return;
        var p = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = 0x1 | 0x4 | 0x8 | 0x10,
            rcDestination = new RECT { Left = 0, Top = 0, Right = w, Bottom = h },
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = false
        };
        DockNative.DwmUpdateThumbnailProperties(thumb, ref p);
    }

    public void Hide()
    {
        if (!visible && thumb == IntPtr.Zero) return;
        Native.ShowWindow(Hwnd, 0);
        visible = false;
        Unregister();
    }

    void Unregister()
    {
        if (thumb != IntPtr.Zero) DockNative.DwmUnregisterThumbnail(thumb);
        thumb = IntPtr.Zero; src = IntPtr.Zero;
    }

    public void Destroy() { Hide(); W32.DestroyWindow(Hwnd); }
}
