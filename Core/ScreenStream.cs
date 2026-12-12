using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;

namespace MyNotch.Core;

/// <summary>
/// Трансляция экрана на телефон: поток JPEG-кадров (MJPEG) — его показывает любой браузер без приложений.
/// Экран уменьшается средствами Windows (StretchBlt) сразу в маленький кадр, поэтому процессор почти не нагружается.
/// </summary>
public sealed class ScreenStream : IDisposable
{
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, uint rop);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr old);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO ci);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr brush, uint flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int cbSize, flags; public IntPtr hCursor; public POINT pt; }

    public static int Active;   // сколько телефонов сейчас смотрят

    readonly int w, h;
    readonly RECT src;
    IntPtr mem, dib, old, bits;

    public ScreenStream(RECT screen, int maxWidth)
    {
        src = screen;
        int sw = screen.Right - screen.Left, sh = screen.Bottom - screen.Top;
        w = Math.Min(maxWidth, sw); h = (int)Math.Round(sh * (w / (double)sw));
        w &= ~1; h &= ~1;
        IntPtr scr = W32.GetDC(IntPtr.Zero);
        mem = Native.CreateCompatibleDC(scr);
        W32.ReleaseDC(IntPtr.Zero, scr);
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        dib = Native.CreateDIBSection(mem, ref bi, 0, out bits, IntPtr.Zero, 0);
        old = W32.SelectObject(mem, dib);
        SetStretchBltMode(mem, 4);   // HALFTONE — сглаженное уменьшение
        SetBrushOrgEx(mem, 0, 0, IntPtr.Zero);
    }

    public byte[] Frame(int quality)
    {
        IntPtr scr = W32.GetDC(IntPtr.Zero);
        try { StretchBlt(mem, 0, 0, w, h, scr, src.Left, src.Top, src.Right - src.Left, src.Bottom - src.Top, 0x00CC0020 | 0x40000000); }
        finally { W32.ReleaseDC(IntPtr.Zero, scr); }
        // курсор — в кадре его иначе не видно
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (GetCursorInfo(ref ci) && (ci.flags & 1) != 0 && ci.hCursor != IntPtr.Zero)
        {
            double k = w / (double)(src.Right - src.Left);
            int cs = Math.Max(14, (int)(32 * k * 1.6));
            DrawIconEx(mem, (int)((ci.pt.X - src.Left) * k), (int)((ci.pt.Y - src.Top) * k), ci.hCursor, cs, cs, 0, IntPtr.Zero, 3);
        }
        W32.GdiFlush();
        using var pm = new SKPixmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque), bits, w * 4);
        using var data = pm.Encode(SKEncodedImageFormat.Jpeg, quality);
        return data?.ToArray();
    }

    /// <summary>Щелчок по точке кадра (x, y от 0 до 1) — курсор переносится туда же на настоящем экране.</summary>
    public static void TapAt(RECT screen, double x, double y, bool right)
    {
        int px = screen.Left + (int)Math.Round(Math.Clamp(x, 0, 1) * (screen.Right - screen.Left - 1));
        int py = screen.Top + (int)Math.Round(Math.Clamp(y, 0, 1) * (screen.Bottom - screen.Top - 1));
        SetCursorPos(px, py);
        RemoteInput.Click(right);
    }

    public static void PointAt(RECT screen, double x, double y)
    {
        SetCursorPos(screen.Left + (int)Math.Round(Math.Clamp(x, 0, 1) * (screen.Right - screen.Left - 1)),
                     screen.Top + (int)Math.Round(Math.Clamp(y, 0, 1) * (screen.Bottom - screen.Top - 1)));
    }

    public void Dispose()
    {
        if (mem == IntPtr.Zero) return;
        W32.SelectObject(mem, old);
        Native.DeleteObject(dib);
        Native.DeleteDC(mem);
        mem = IntPtr.Zero;
    }

    /// <summary>Отдать поток кадров в соединение, пока телефон смотрит.</summary>
    public static async Task Serve(NetworkStream ns, RECT screen, int fps, int width, int quality)
    {
        if (Interlocked.Increment(ref Active) > 2) { Interlocked.Decrement(ref Active); return; }   // не больше двух зрителей
        try
        {
            fps = Math.Clamp(fps, 1, 20);
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: multipart/x-mixed-replace; boundary=floeframe\r\nCache-Control: no-store\r\nPragma: no-cache\r\nConnection: close\r\n\r\n");
            await ns.WriteAsync(head);
            using var s = new ScreenStream(screen, Math.Clamp(width, 480, 1920));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Log.Write($"телефон: трансляция экрана началась ({fps} к/с, {width}px)");
            while (true)
            {
                long t0 = sw.ElapsedMilliseconds;
                var jpg = s.Frame(Math.Clamp(quality, 30, 90));
                if (jpg == null) break;
                var part = Encoding.ASCII.GetBytes($"--floeframe\r\nContent-Type: image/jpeg\r\nContent-Length: {jpg.Length}\r\n\r\n");
                await ns.WriteAsync(part);
                await ns.WriteAsync(jpg);
                await ns.WriteAsync(Encoding.ASCII.GetBytes("\r\n"));
                int wait = (int)(1000 / fps - (sw.ElapsedMilliseconds - t0));
                if (wait > 0) await Task.Delay(wait);
            }
        }
        catch { /* телефон закрыл страницу */ }
        finally { Interlocked.Decrement(ref Active); Log.Write("телефон: трансляция экрана закончилась"); }
    }
}
