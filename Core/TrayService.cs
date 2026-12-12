using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using SkiaSharp;

namespace MyNotch.Core;

/// <summary>Значок программы в области уведомлений (Telegram, Discord, Steam…).</summary>
public sealed class TrayIcon
{
    public string Key;
    public IntPtr Hwnd;
    public uint Id, CallbackMsg, Version;
    public Guid Guid;
    public string Tip = "";
    public SKBitmap Icon;
    public bool Hidden;
    public string ExePath;
    public long Added;
}

/// <summary>
/// Значки трея других программ. Программы сообщают о своих значках окну класса «Shell_TrayWnd».
/// Мы создаём такое же невидимое окно поверх системного: получаем копию каждого сообщения и сразу
/// пересылаем его настоящей панели Windows — системный трей продолжает работать как обычно.
/// </summary>
public static class TrayService
{
    [StructLayout(LayoutKind.Sequential)] struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);

    const uint WM_COPYDATA = 0x4A, WM_COMMAND = 0x111, WM_USER = 0x400;
    const int Signature = 0x34753423;

    static WndProc proc;
    static bool classRegistered;
    static IntPtr hwnd;
    static uint taskbarCreated;
    static long lastTop, lastPrune;
    static readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
    static readonly Dictionary<string, TrayIcon> byKey = new();
    public static readonly List<TrayIcon> Icons = new();
    public static event Action Changed;
    public static bool Running => hwnd != IntPtr.Zero;

    /// <summary>Настоящая панель задач Windows (не наше окно-перехватчик).</summary>
    public static IntPtr RealTray()
    {
        uint my = (uint)Environment.ProcessId;
        IntPtr h = IntPtr.Zero;
        while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
        {
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (pid != my) return h;
        }
        return IntPtr.Zero;
    }

    public static void Start(RECT taskbarRect)
    {
        if (hwnd != IntPtr.Zero) return;
        try
        {
            if (!classRegistered)
            {
                proc = Proc;
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                    hInstance = W32.GetModuleHandle(null),
                    lpszClassName = "Shell_TrayWnd"
                };
                W32.RegisterClassEx(ref wc);
                classRegistered = true;
            }
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
            // невидимое окно с размерами панели: меню «Пуск» и всплывающие окна ориентируются на него
            hwnd = W32.CreateWindowEx(0x80 | 0x8 | 0x8000000 /*TOOLWINDOW|TOPMOST|NOACTIVATE*/, "Shell_TrayWnd", "", 0x80000000,
                taskbarRect.Left, taskbarRect.Top, taskbarRect.Right - taskbarRect.Left, taskbarRect.Bottom - taskbarRect.Top,
                IntPtr.Zero, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
            if (hwnd == IntPtr.Zero) { Log.Write("трей: не удалось создать окно"); return; }
            KeepOnTop();
            // просим все программы заново прислать свои значки
            Native.PostMessage(new IntPtr(0xFFFF), taskbarCreated, IntPtr.Zero, IntPtr.Zero);
            Log.Write("трей: перехват значков включён");
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    public static void Stop()
    {
        if (hwnd == IntPtr.Zero) return;
        W32.DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
        foreach (var i in Icons) i.Icon?.Dispose();
        Icons.Clear(); byKey.Clear();
        Changed?.Invoke();
    }

    public static void Move(RECT r)
    {
        if (hwnd != IntPtr.Zero)
            Native.SetWindowPos(hwnd, new IntPtr(-1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x10);
    }

    /// <summary>Вызывается из кадра панели: держим окно первым и убираем значки закрытых программ.</summary>
    public static void Tick()
    {
        if (hwnd == IntPtr.Zero) return;
        long now = sw.ElapsedMilliseconds;
        if (now - lastTop > 5000) { lastTop = now; KeepOnTop(); }
        if (now - lastPrune > 3000)
        {
            lastPrune = now;
            bool any = false;
            foreach (var i in Icons.ToList())
                if (!Native.IsWindow(i.Hwnd)) { Remove(i.Key); any = true; }
            if (any) Changed?.Invoke();
        }
    }

    static void KeepOnTop() => Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);

    static IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        try
        {
            if (m == WM_COPYDATA)
            {
                IntPtr real = RealTray();
                IntPtr res = IntPtr.Zero;
                if (real != IntPtr.Zero) Native.SendMessageTimeout(real, m, w, l, 0x2 /*ABORTIFHUNG*/, 1500, out res);
                var cds = Marshal.PtrToStructure<COPYDATASTRUCT>(l);
                if (cds.dwData.ToInt64() == 1)
                {
                    Parse(cds.lpData, cds.cbData);
                    return new IntPtr(1);
                }
                return res;
            }
            // команды, которые программы шлют панели (например, «свернуть все окна»), — настоящей панели
            if (m == WM_COMMAND || m >= WM_USER)
            {
                IntPtr real = RealTray();
                if (real != IntPtr.Zero) Native.PostMessage(real, m, w, l);
                return IntPtr.Zero;
            }
        }
        catch (Exception ex) { Log.Write(ex); }
        return W32.DefWindowProc(h, m, w, l);
    }

    // Формат данных: подпись, команда NIM_*, затем NOTIFYICONDATA с 32-битными дескрипторами
    static void Parse(IntPtr p, int len)
    {
        if (len < 8 + 32 || Marshal.ReadInt32(p, 0) != Signature) return;
        uint msg = (uint)Marshal.ReadInt32(p, 4);
        int b = 8;
        uint U(int off) => b + off + 4 <= len ? (uint)Marshal.ReadInt32(p, b + off) : 0;
        IntPtr hWnd = new IntPtr((int)U(4));
        uint id = U(8), flags = U(12), cb = U(16), hIcon = U(20);
        Guid guid = Guid.Empty;
        if ((flags & 0x20) != 0 && b + 936 + 16 <= len)
        {
            var g = new byte[16];
            Marshal.Copy(p + b + 936, g, 0, 16);
            guid = new Guid(g);
        }
        string key = guid != Guid.Empty ? "g" + guid : "h" + hWnd.ToInt64() + ":" + id;
        byKey.TryGetValue(key, out var ic);

        switch (msg)
        {
            case 0: // NIM_ADD
            case 1: // NIM_MODIFY
                if (ic == null)
                {
                    if (msg == 1 && hWnd == IntPtr.Zero) return;
                    ic = new TrayIcon { Key = key, Hwnd = hWnd, Id = id, Guid = guid, Added = sw.ElapsedMilliseconds, ExePath = ExeOf(hWnd) };
                    byKey[key] = ic; Icons.Add(ic);
                }
                if (hWnd != IntPtr.Zero) ic.Hwnd = hWnd;
                if ((flags & 0x1) != 0) ic.CallbackMsg = cb;
                if ((flags & 0x2) != 0)
                {
                    var bmp = IconImages.FromHIcon(new IntPtr((int)hIcon));
                    if (bmp != null) ic.Icon = bmp; // старый значок освободит сборщик мусора
                }
                if ((flags & 0x4) != 0 && b + 24 + 256 <= len) ic.Tip = ReadStr(p + b + 24, 128);
                if ((flags & 0x8) != 0)
                {
                    uint state = U(280), mask = U(284);
                    if ((mask & 1) != 0) ic.Hidden = (state & 1) != 0;
                }
                break;
            case 2: // NIM_DELETE
                Remove(key);
                break;
            case 4: // NIM_SETVERSION
                if (ic != null) ic.Version = U(800);
                break;
        }
        Changed?.Invoke();
    }

    static void Remove(string key)
    {
        if (!byKey.TryGetValue(key, out var ic)) return;
        byKey.Remove(key); Icons.Remove(ic);
    }

    static string ReadStr(IntPtr p, int maxChars)
    {
        var s = Marshal.PtrToStringUni(p, maxChars);
        int z = s.IndexOf('\0');
        return (z >= 0 ? s[..z] : s).Trim();
    }

    static string ExeOf(IntPtr h)
    {
        Native.GetWindowThreadProcessId(h, out uint pid);
        IntPtr hp = Native.OpenProcess(0x1000, false, pid);
        if (hp == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return Native.QueryFullProcessImageName(hp, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally { Native.CloseHandle(hp); }
    }

    // ----- «показывать на панели»: те же значки, что закреплены в Windows 11 (Параметры → Панель задач) -----

    static Dictionary<string, bool> promoted;
    static long promotedAt = -100000;

    public static bool IsPromoted(TrayIcon ic)
    {
        long now = sw.ElapsedMilliseconds;
        if (promoted == null || now - promotedAt > 15000)
        {
            promotedAt = now;
            promoted = new(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
                if (root != null)
                    foreach (var name in root.GetSubKeyNames())
                    {
                        using var k = root.OpenSubKey(name);
                        if (k?.GetValue("ExecutablePath") is string path && path.Length > 0)
                        {
                            string file = Path.GetFileName(path);
                            bool on = k.GetValue("IsPromoted") is int v && v != 0;
                            if (!promoted.TryGetValue(file, out bool was) || !was) promoted[file] = on;
                        }
                    }
            }
            catch { }
        }
        if (ic.ExePath == null) return false;
        return promoted.TryGetValue(Path.GetFileName(ic.ExePath), out bool p) && p;
    }

    // ----- щелчки по значку: передаём программе так же, как это делает Windows -----

    public static void Click(TrayIcon ic, bool right, int sx, int sy)
    {
        if (ic == null || ic.CallbackMsg == 0 || !Native.IsWindow(ic.Hwnd)) return;
        Native.GetWindowThreadProcessId(ic.Hwnd, out uint pid);
        AllowSetForegroundWindow(pid);
        void Send(uint mouse)
        {
            IntPtr wp, lp;
            if (ic.Version >= 4)
            {
                wp = new IntPtr((sy << 16) | (sx & 0xFFFF));
                lp = new IntPtr((int)((ic.Id << 16) | (mouse & 0xFFFF)));
            }
            else { wp = new IntPtr((int)ic.Id); lp = new IntPtr((int)mouse); }
            Native.PostMessage(ic.Hwnd, ic.CallbackMsg, wp, lp);
        }
        Send(0x200); // WM_MOUSEMOVE
        if (right)
        {
            Send(0x204); Send(0x205);                 // WM_RBUTTONDOWN / UP
            if (ic.Version >= 4) Send(0x7B);          // WM_CONTEXTMENU
        }
        else
        {
            Send(0x201); Send(0x202);                 // WM_LBUTTONDOWN / UP
            if (ic.Version >= 4) Send(0x400);         // NIN_SELECT
        }
    }

    public static void DoubleClick(TrayIcon ic, int sx, int sy)
    {
        if (ic == null || ic.CallbackMsg == 0 || !Native.IsWindow(ic.Hwnd)) return;
        Native.GetWindowThreadProcessId(ic.Hwnd, out uint pid);
        AllowSetForegroundWindow(pid);
        IntPtr wp = ic.Version >= 4 ? new IntPtr((sy << 16) | (sx & 0xFFFF)) : new IntPtr((int)ic.Id);
        IntPtr lp = ic.Version >= 4 ? new IntPtr((int)((ic.Id << 16) | 0x203)) : new IntPtr(0x203);
        Native.PostMessage(ic.Hwnd, ic.CallbackMsg, wp, lp);
    }
}
