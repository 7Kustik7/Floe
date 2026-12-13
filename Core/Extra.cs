using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;
using SkiaSharp;

namespace MyNotch.Core;

// ===================== Иконки → картинки Skia =====================
public static class IconImages
{
    static readonly Dictionary<string, SKBitmap> fileIconCache = new();

    public static SKBitmap FromHIcon(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero || !Native.GetIconInfo(hIcon, out ICONINFO ii)) return null;
        try
        {
            if (ii.hbmColor == IntPtr.Zero) return null;
            Native.GetObject(ii.hbmColor, Marshal.SizeOf<BITMAP>(), out BITMAP bm);
            int w = bm.bmWidth, h = bm.bmHeight;
            if (w <= 0 || h <= 0 || w > 512 || h > 512) return null;
            var px = new byte[w * h * 4];
            var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero);
            try
            {
                Native.GetDIBits(dc, ii.hbmColor, 0, (uint)h, px, ref bi, 0);
                bool hasAlpha = false;
                for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { hasAlpha = true; break; }
                if (!hasAlpha && ii.hbmMask != IntPtr.Zero)
                {
                    var mask = new byte[w * h * 4];
                    var mi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
                    Native.GetDIBits(dc, ii.hbmMask, 0, (uint)h, mask, ref mi, 0);
                    for (int i = 0; i < px.Length; i += 4) px[i + 3] = mask[i] == 0 ? (byte)255 : (byte)0;
                }
            }
            finally { Native.DeleteDC(dc); }
            for (int i = 0; i < px.Length; i += 4)
            {
                int a = px[i + 3];
                if (a == 255) continue;
                px[i] = (byte)(px[i] * a / 255); px[i + 1] = (byte)(px[i + 1] * a / 255); px[i + 2] = (byte)(px[i + 2] * a / 255);
            }
            var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
            Marshal.Copy(px, 0, bmp.GetPixels(), px.Length);
            return bmp;
        }
        catch { return null; }
        finally
        {
            if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor);
            if (ii.hbmMask != IntPtr.Zero) Native.DeleteObject(ii.hbmMask);
        }
    }

    /// <summary>Иконка программы по пути к exe (или по окну, если путь недоступен).</summary>
    public static SKBitmap ForApp(string exePath, IntPtr hwnd, int size)
    {
        IntPtr hi = IntPtr.Zero;
        bool own = false;
        try
        {
            if (exePath != null && !exePath.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            {
                var arr = new IntPtr[1]; var ids = new int[1];
                uint n = Native.PrivateExtractIcons(exePath, 0, size, size, arr, ids, 1, 0);
                if (n > 0 && n != 0xFFFFFFFF && arr[0] != IntPtr.Zero) { hi = arr[0]; own = true; }
            }
            if (hi == IntPtr.Zero && hwnd != IntPtr.Zero)
            {
                Native.SendMessageTimeout(hwnd, Native.WM_GETICON, (IntPtr)1, IntPtr.Zero, 2, 100, out hi);
                if (hi == IntPtr.Zero) hi = Native.GetClassLongPtr(hwnd, -14);
            }
            return FromHIcon(hi);
        }
        catch { return null; }
        finally { if (own && hi != IntPtr.Zero) Native.DestroyIcon(hi); }
    }

    /// <summary>Иконка файла или папки так, как её показывает Проводник.</summary>
    public static SKBitmap ForFile(string path)
    {
        string ext = Directory.Exists(path) ? "<dir>" : System.IO.Path.GetExtension(path).ToLowerInvariant();
        bool perFile = ext is ".exe" or ".lnk" or ".ico" or ".url";
        string key = perFile ? path : ext;
        if (fileIconCache.TryGetValue(key, out var cached)) return cached;
        var info = new SHFILEINFO();
        // 0x100 — иконка, 0x0 — большая (32 px)
        W32.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), 0x100);
        var bmp = FromHIcon(info.hIcon);
        if (info.hIcon != IntPtr.Zero) Native.DestroyIcon(info.hIcon);
        if (fileIconCache.Count > 200) fileIconCache.Clear();
        fileIconCache[key] = bmp;
        return bmp;
    }
}

// ===================== Буфер обмена: картинки =====================
public static class ClipboardImages
{
    /// <summary>Читает картинку из буфера (CF_DIB). Возвращает исходные байты DIB и уменьшенную копию для показа.</summary>
    public static (byte[] dib, SKBitmap thumb) Read()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (!Native.OpenClipboard(IntPtr.Zero)) { Thread.Sleep(25); continue; }
            try
            {
                if (!Native.IsClipboardFormatAvailable(8)) return (null, null);
                IntPtr h = Native.GetClipboardData(8);
                if (h == IntPtr.Zero) return (null, null);
                IntPtr p = Native.GlobalLock(h);
                if (p == IntPtr.Zero) return (null, null);
                try
                {
                    long size = (long)GlobalSize(h);
                    if (size <= 40 || size > 80_000_000) return (null, null);
                    var dib = new byte[size];
                    Marshal.Copy(p, dib, 0, (int)size);
                    return (dib, DibToBitmap(dib, 220));
                }
                finally { Native.GlobalUnlock(h); }
            }
            finally { Native.CloseClipboard(); }
        }
        return (null, null);
    }

    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);

    static SKBitmap DibToBitmap(byte[] dib, int maxSide)
    {
        int hdr = BitConverter.ToInt32(dib, 0);
        int w = BitConverter.ToInt32(dib, 4), h = BitConverter.ToInt32(dib, 8);
        int bpp = BitConverter.ToInt16(dib, 14), comp = BitConverter.ToInt32(dib, 16);
        int clrUsed = BitConverter.ToInt32(dib, 32);
        if (w <= 0 || h == 0 || (bpp != 24 && bpp != 32)) return null;
        bool bottomUp = h > 0; h = Math.Abs(h);
        int offset = hdr + (comp == 3 && hdr == 40 ? 12 : 0) + clrUsed * 4;
        int stride = ((w * bpp + 31) / 32) * 4;
        if (offset + (long)stride * h > dib.Length) return null;
        int step = Math.Max(1, Math.Max(w, h) / maxSide);
        int tw = w / step, th = h / step;
        if (tw <= 0 || th <= 0) return null;
        var px = new byte[tw * th * 4];
        bool anyAlpha = false;
        for (int y = 0; y < th; y++)
        {
            int sy = y * step;
            int row = offset + (bottomUp ? (h - 1 - sy) : sy) * stride;
            for (int x = 0; x < tw; x++)
            {
                int s = row + x * step * (bpp / 8);
                int d = (y * tw + x) * 4;
                px[d] = dib[s]; px[d + 1] = dib[s + 1]; px[d + 2] = dib[s + 2];
                px[d + 3] = bpp == 32 ? dib[s + 3] : (byte)255;
                if (bpp == 32 && dib[s + 3] != 0) anyAlpha = true;
            }
        }
        if (bpp == 32 && !anyAlpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        var bmp = new SKBitmap(new SKImageInfo(tw, th, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        Marshal.Copy(px, 0, bmp.GetPixels(), px.Length);
        return bmp;
    }

    public static bool Write(IntPtr owner, byte[] dib)
    {
        if (dib == null) return false;
        for (int i = 0; i < 5; i++)
        {
            if (Native.OpenClipboard(owner))
            {
                try
                {
                    Native.EmptyClipboard();
                    IntPtr h = Native.GlobalAlloc(0x0002, (UIntPtr)dib.Length);
                    IntPtr p = Native.GlobalLock(h);
                    Marshal.Copy(dib, 0, p, dib.Length);
                    Native.GlobalUnlock(h);
                    Native.SetClipboardData(8, h);
                    return true;
                }
                finally { Native.CloseClipboard(); }
            }
            Thread.Sleep(25);
        }
        return false;
    }
}

// ===================== Быстрые настройки: Wi-Fi, Bluetooth, яркость, батарея =====================
public sealed class QuickSettings
{
    Windows.Devices.Radios.Radio wifi, bt;
    public bool HasWifi => wifi != null;
    public bool HasBluetooth => bt != null;
    public bool WifiOn => wifi?.State == Windows.Devices.Radios.RadioState.On;
    public bool BluetoothOn => bt?.State == Windows.Devices.Radios.RadioState.On;
    public event Action Changed;

    public async Task InitAsync()
    {
        try
        {
            var access = await Windows.Devices.Radios.Radio.RequestAccessAsync();
            if (access != Windows.Devices.Radios.RadioAccessStatus.Allowed) return;
            foreach (var r in await Windows.Devices.Radios.Radio.GetRadiosAsync())
            {
                if (r.Kind == Windows.Devices.Radios.RadioKind.WiFi && wifi == null) { wifi = r; r.StateChanged += (s, e) => Changed?.Invoke(); }
                if (r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth && bt == null) { bt = r; r.StateChanged += (s, e) => Changed?.Invoke(); }
            }
        }
        catch (Exception ex) { Log.Write("radios: " + ex.Message); }
        Changed?.Invoke();
    }

    public async void ToggleWifi() { try { if (wifi != null) await wifi.SetStateAsync(WifiOn ? Windows.Devices.Radios.RadioState.Off : Windows.Devices.Radios.RadioState.On); } catch (Exception ex) { Log.Write(ex); } }
    public async void ToggleBluetooth() { try { if (bt != null) await bt.SetStateAsync(BluetoothOn ? Windows.Devices.Radios.RadioState.Off : Windows.Devices.Radios.RadioState.On); } catch (Exception ex) { Log.Write(ex); } }

    public static (int percent, bool charging, bool present) Battery()
    {
        if (!W32.GetSystemPowerStatus(out var s)) return (0, false, false);
        bool present = s.BatteryFlag != 128 && s.BatteryFlag != 255 && s.BatteryLifePercent <= 100;
        return (s.BatteryLifePercent, s.ACLineStatus == 1, present);
    }

    // ---- яркость: сначала встроенный экран ноутбука (WMI), иначе внешний монитор по DDC/CI ----
    int brightnessCache = -1;
    bool wmiOk = true, ddcOk = true;

    public int GetBrightness(IntPtr monitor)
    {
        if (wmiOk)
        {
            try
            {
                using var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (System.Management.ManagementObject o in s.Get()) return brightnessCache = Convert.ToInt32(o["CurrentBrightness"]);
                wmiOk = false;
            }
            catch { wmiOk = false; }
        }
        if (ddcOk && monitor != IntPtr.Zero)
        {
            var pms = Physical(monitor);
            try
            {
                foreach (var pm in pms)
                    if (W32.GetMonitorBrightness(pm.hPhysicalMonitor, out uint min, out uint cur, out uint max) && max > min)
                        return brightnessCache = (int)Math.Round((cur - min) * 100.0 / (max - min));
                ddcOk = false;
            }
            finally { if (pms.Length > 0) W32.DestroyPhysicalMonitors((uint)pms.Length, pms); }
        }
        return brightnessCache;
    }

    public void SetBrightness(IntPtr monitor, int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        brightnessCache = percent;
        if (wmiOk)
        {
            try
            {
                using var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                foreach (System.Management.ManagementObject o in s.Get()) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent }); return; }
            }
            catch { wmiOk = false; }
        }
        if (ddcOk && monitor != IntPtr.Zero)
        {
            var pms = Physical(monitor);
            try
            {
                foreach (var pm in pms)
                    if (W32.GetMonitorBrightness(pm.hPhysicalMonitor, out uint min, out _, out uint max) && max > min)
                        W32.SetMonitorBrightness(pm.hPhysicalMonitor, (uint)(min + (max - min) * percent / 100));
            }
            finally { if (pms.Length > 0) W32.DestroyPhysicalMonitors((uint)pms.Length, pms); }
        }
    }

    static PHYSICAL_MONITOR[] Physical(IntPtr mon)
    {
        try
        {
            if (!W32.GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out uint n) || n == 0) return Array.Empty<PHYSICAL_MONITOR>();
            var arr = new PHYSICAL_MONITOR[n];
            return W32.GetPhysicalMonitorsFromHMONITOR(mon, n, arr) ? arr : Array.Empty<PHYSICAL_MONITOR>();
        }
        catch { return Array.Empty<PHYSICAL_MONITOR>(); }
    }
}

// ===================== Уведомления =====================
public sealed class AlertItem
{
    public string Glyph = "";
    public string Title = "";
    public string Text = "";
    public string App = "";
    public DateTime Time = DateTime.Now;
    public uint ToastId;
}

/// <summary>
/// Журнал событий острова + попытка читать уведомления Windows.
/// Windows отдаёт уведомления только приложениям с «удостоверением пакета»; если доступа нет — работает только журнал MyNotch.
/// </summary>
public sealed class AlertCenter
{
    public readonly List<AlertItem> Items = new();
    public string ToastStatus { get; private set; } = "Проверяю…";
    public bool ToastsAvailable { get; private set; }
    readonly HashSet<uint> seen = new();
    Windows.UI.Notifications.Management.UserNotificationListener listener;
    public event Action<AlertItem> Added;

    public void Add(AlertItem a)
    {
        Items.Insert(0, a);
        if (Power.Sleeping) Power.Missed++;
        if (Items.Count > 50) Items.RemoveAt(Items.Count - 1);
        Added?.Invoke(a);
    }

    public async Task InitToastsAsync()
    {
        try
        {
            listener = Windows.UI.Notifications.Management.UserNotificationListener.Current;
            var st = await listener.RequestAccessAsync();
            ToastsAvailable = st == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed;
            ToastStatus = ToastsAvailable ? "Уведомления Windows подключены" : "Windows не дала доступ к уведомлениям (разрешите в Параметрах → Конфиденциальность → Уведомления)";
            if (ToastsAvailable) foreach (var n in await listener.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast)) seen.Add(n.Id);
        }
        catch (Exception ex)
        {
            ToastsAvailable = false;
            ToastStatus = "Чтение уведомлений Windows недоступно для этой сборки — показываются события Floe";
            Log.Write("toasts: " + ex.Message);
        }
    }

    /// <summary>Опрос новых уведомлений (раз в несколько секунд, только когда доступ есть).</summary>
    public async Task PollAsync()
    {
        if (!ToastsAvailable || listener == null) return;
        try
        {
            foreach (var n in await listener.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast))
            {
                if (!seen.Add(n.Id)) continue;
                string app = "", title = "", body = "";
                try { app = n.AppInfo?.DisplayInfo?.DisplayName ?? ""; } catch { }
                try
                {
                    var binding = n.Notification?.Visual?.GetBinding(Windows.UI.Notifications.KnownNotificationBindings.ToastGeneric);
                    var texts = binding?.GetTextElements();
                    if (texts != null && texts.Count > 0) title = texts[0].Text;
                    if (texts != null && texts.Count > 1) body = string.Join(" ", texts.Skip(1).Select(t => t.Text));
                }
                catch { }
                if (Store.S.ExcludedApps.Any(x => x.Length > 0 && app.Contains(x, StringComparison.OrdinalIgnoreCase))) continue;
                if (Store.S.ToastsOnIsland && !Store.S.DoNotDisturb)
                {
                    string pt = string.IsNullOrEmpty(title) ? app : title, pb = string.IsNullOrEmpty(title) ? body : (app.Length > 0 ? app + " · " + body : body);
                    if (StreamMode.Active && Store.S.StreamHideToasts) { pt = app.Length > 0 ? app : "Уведомление"; pb = "Текст скрыт на время стрима"; }
                    AppHost.Dq?.TryEnqueue(() => AppHost.Island.ShowPeek("\uEA8F", pt, pb, Render.Themes.Accent, -1, null, 3800));
                }
                Add(new AlertItem { Glyph = "", App = app, Title = string.IsNullOrEmpty(title) ? app : title, Text = body, ToastId = n.Id });
            }
        }
        catch (Exception ex) { Log.Write("toasts poll: " + ex.Message); }
    }
}

// ===================== Сторож: возвращает панель задач, если приложение упало =====================
public static class Watchdog
{
    static string CleanFlag => System.IO.Path.Combine(Store.Dir, "clean_exit.flag");
    static string RestartLog => System.IO.Path.Combine(Store.Dir, "restarts.txt");

    public static void MarkRunning() { try { Directory.CreateDirectory(Store.Dir); File.Delete(CleanFlag); } catch { } }
    public static void MarkCleanExit() { try { File.WriteAllText(CleanFlag, DateTime.Now.ToString("s")); } catch { } }

    public static void StartFor(int pid)
    {
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath, $"--watchdog {pid}") { UseShellExecute = false, CreateNoWindow = true };
            var p = Process.Start(psi);
            if (p != null) p.PriorityClass = ProcessPriorityClass.Idle;
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    /// <summary>Режим сторожа: ждёт выхода основного процесса. Если выход аварийный — возвращает панель задач и перезапускает MyNotch.</summary>
    public static int Run(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.WaitForExit();
        }
        catch { }
        Thread.Sleep(400);
        if (File.Exists(CleanFlag)) return 0; // обычный выход
        Taskbar.Restore();
        Log.Write("Сторож: Floe завершился аварийно — панель задач восстановлена");
        try
        {
            var times = File.Exists(RestartLog) ? File.ReadAllLines(RestartLog).Select(l => DateTime.TryParse(l, out var d) ? d : DateTime.MinValue).Where(d => (DateTime.Now - d).TotalMinutes < 10).ToList() : new List<DateTime>();
            if (times.Count < 3)
            {
                times.Add(DateTime.Now);
                File.WriteAllLines(RestartLog, times.Select(d => d.ToString("s")));
                Process.Start(new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true });
            }
        }
        catch { }
        return 0;
    }
}

// ===================== Значок в трее (Win32) =====================
public sealed class Tray : IDisposable
{
    const int WM_TRAY = 0x8001;
    readonly IntPtr hwnd;
    readonly uint taskbarCreated;
    NOTIFYICONDATA nid;
    public Func<List<(int id, string text, bool check)>> MenuItems;
    public Action<int> Command;
    public Action LeftClick;

    public Tray(IntPtr hwnd)
    {
        this.hwnd = hwnd;
        taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = hwnd, uID = 1, uFlags = 1 | 2 | 4,
            uCallbackMessage = WM_TRAY, hIcon = CreateIcon(), szTip = "Floe", szInfo = "", szInfoTitle = ""
        };
        Native.Shell_NotifyIcon(0, ref nid);
    }

    public bool OnMessage(uint m, IntPtr w, IntPtr l)
    {
        if (m == taskbarCreated) { Native.Shell_NotifyIcon(0, ref nid); return false; }
        if (m != WM_TRAY) return false;
        int ev = (int)(l.ToInt64() & 0xFFFF);
        if (ev == 0x0202) LeftClick?.Invoke();
        else if (ev == 0x0205) ShowMenu();
        return true;
    }

    void ShowMenu()
    {
        var items = MenuItems?.Invoke();
        if (items == null) return;
        IntPtr menu = Native.CreatePopupMenu();
        foreach (var (id, text, check) in items)
        {
            if (id == 0) Native.AppendMenu(menu, 0x800, UIntPtr.Zero, null);
            else Native.AppendMenu(menu, check ? 0x8u : 0u, (UIntPtr)id, L.T(text));
        }
        Native.GetCursorPos(out POINT p);
        Native.SetForegroundWindow(hwnd);
        int cmd = Native.TrackPopupMenuEx(menu, 0x0100 | 0x0002, p.X, p.Y, hwnd, IntPtr.Zero);
        Native.PostMessage(hwnd, Native.WM_NULL, IntPtr.Zero, IntPtr.Zero);
        Native.DestroyMenu(menu);
        if (cmd > 0) Command?.Invoke(cmd);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr LoadImage(IntPtr inst, string name, uint type, int cx, int cy, uint flags);

    public static string IconPath => System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "MyNotch.ico");

    // значок программы: из файла иконки (размер под масштаб экрана), иначе — нарисованный
    static IntPtr CreateIcon()
    {
        try
        {
            if (File.Exists(IconPath))
            {
                int sz = Native.GetSystemMetrics(49); // SM_CXSMICON
                IntPtr h = LoadImage(IntPtr.Zero, IconPath, 1, sz > 0 ? sz : 16, sz > 0 ? sz : 16, 0x10 /*LOADFROMFILE*/);
                if (h != IntPtr.Zero) return h;
            }
        }
        catch { }
        return DrawIcon();
    }

    static IntPtr DrawIcon()
    {
        const int S = 32;
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = S, biHeight = -S, biPlanes = 1, biBitCount = 32 };
        IntPtr color = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out IntPtr bits, IntPtr.Zero, 0);
        var px = new byte[S * S * 4];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                double cx = x + 0.5, cy = y + 0.5;
                double dx = Math.Max(Math.Max(9 - cx, cx - 23), 0), dy = Math.Abs(cy - 16);
                double d = Math.Sqrt(dx * dx + dy * dy) - 7;
                double fill = Math.Clamp(0.5 - d, 0, 1);
                double ring = Math.Clamp(1 - Math.Abs(d + 0.75), 0, 1) * 0.85;
                double dot = Math.Clamp(3.2 - Math.Sqrt((cx - 22) * (cx - 22) + (cy - 16) * (cy - 16)), 0, 1);
                double r = 255 * ring, g = 255 * ring, b = 255 * ring;
                r = r * (1 - dot) + 48 * dot; g = g * (1 - dot) + 209 * dot; b = b * (1 - dot) + 88 * dot;
                double a = Math.Max(fill, Math.Max(ring, dot));
                int i = (y * S + x) * 4;
                px[i] = (byte)(b * a); px[i + 1] = (byte)(g * a); px[i + 2] = (byte)(r * a); px[i + 3] = (byte)(255 * a);
            }
        Marshal.Copy(px, 0, bits, px.Length);
        IntPtr mask = Native.CreateBitmap(S, S, 1, 1, IntPtr.Zero);
        var ii = new ICONINFO { fIcon = true, hbmColor = color, hbmMask = mask };
        IntPtr icon = Native.CreateIconIndirect(ref ii);
        Native.DeleteObject(color); Native.DeleteObject(mask);
        return icon;
    }

    public void Dispose()
    {
        Native.Shell_NotifyIcon(2, ref nid);
        if (nid.hIcon != IntPtr.Zero) Native.DestroyIcon(nid.hIcon);
    }
}

// ===================== Перетаскивание файлов (OLE) =====================
public sealed class DropTarget : IDropTarget
{
    public Action<bool> Hover;              // true — над окном тащат файлы
    public Action<string[]> Dropped;
    public Func<int, int, bool> Accepts;     // (x, y) в пикселях экрана → можно ли бросить сюда

    static bool HasFiles(IDataObject d)
    {
        var f = new FORMATETC { cfFormat = 15, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL };
        try { return d != null && d.QueryGetData(ref f) == 0; } catch { return false; }
    }

    bool active;

    public int DragEnter(IDataObject data, int keys, POINTL pt, ref int effect)
    {
        active = HasFiles(data);
        effect = active ? 1 : 0;
        if (active) Hover?.Invoke(true);
        return 0;
    }

    public int DragOver(int keys, POINTL pt, ref int effect)
    {
        effect = active && (Accepts == null || Accepts(pt.X, pt.Y)) ? 1 : 0;
        return 0;
    }

    public int DragLeave()
    {
        if (active) Hover?.Invoke(false);
        active = false;
        return 0;
    }

    public int Drop(IDataObject data, int keys, POINTL pt, ref int effect)
    {
        Hover?.Invoke(false);
        active = false;
        effect = 0;
        try
        {
            var f = new FORMATETC { cfFormat = 15, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL };
            data.GetData(ref f, out STGMEDIUM m);
            try
            {
                uint n = W32.DragQueryFile(m.unionmember, 0xFFFFFFFF, null, 0);
                var files = new List<string>();
                for (uint i = 0; i < n; i++)
                {
                    var sb = new StringBuilder(1024);
                    W32.DragQueryFile(m.unionmember, i, sb, sb.Capacity);
                    files.Add(sb.ToString());
                }
                effect = 1;
                Dropped?.Invoke(files.ToArray());
            }
            finally { W32.ReleaseStgMedium(ref m); }
        }
        catch (Exception ex) { Log.Write(ex); }
        return 0;
    }
}

public sealed class DropSource : IDropSource
{
    public int QueryContinueDrag(int escapePressed, int keys)
    {
        if (escapePressed != 0) return 0x40101;      // отмена
        if ((keys & 1) == 0) return 0x40100;         // кнопку отпустили — бросаем
        return 0;
    }
    public int GiveFeedback(int effect) => 0x40102;  // стандартные курсоры
}

public static class DragOut
{
    static readonly Guid BHID_DataObject = new("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");
    static readonly Guid IID_IDataObject = new("0000010e-0000-0000-C000-000000000046");
    static readonly Guid IID_IShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    /// <summary>Перетащить файл из островка в любую программу (Проводник, браузер, мессенджер).</summary>
    public static void File(string path)
    {
        try
        {
            Guid iid = IID_IShellItem;
            if (W32.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out IShellItem item) != 0 || item == null) return;
            Guid bhid = BHID_DataObject, did = IID_IDataObject;
            if (item.BindToHandler(IntPtr.Zero, ref bhid, ref did, out IntPtr pdo) != 0 || pdo == IntPtr.Zero) return;
            var data = (IDataObject)Marshal.GetObjectForIUnknown(pdo);
            Marshal.Release(pdo);
            W32.DoDragDrop(data, new DropSource(), 1 | 2 | 4, out _);
        }
        catch (Exception ex) { Log.Write(ex); }
    }
}

// ===================== Снимок экрана под островком (для настоящего размытия) =====================
public static class ScreenGrab
{
    /// <summary>Копирует участок экрана в картинку Skia. Окно острова при этом исключено из захвата.</summary>
    public static SKBitmap Grab(int x, int y, int w, int h)
    {
        if (w <= 0 || h <= 0) return null;
        IntPtr screen = W32.GetDC(IntPtr.Zero);
        IntPtr mem = Native.CreateCompatibleDC(screen);
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        IntPtr dib = Native.CreateDIBSection(mem, ref bi, 0, out IntPtr bits, IntPtr.Zero, 0);
        IntPtr old = W32.SelectObject(mem, dib);
        try
        {
            W32.BitBlt(mem, 0, 0, w, h, screen, x, y, 0x00CC0020 | 0x40000000); // SRCCOPY | CAPTUREBLT
            W32.GdiFlush();
            var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
            var buf = new byte[w * h * 4];
            Marshal.Copy(bits, buf, 0, buf.Length);
            Marshal.Copy(buf, 0, bmp.GetPixels(), buf.Length);
            return bmp;
        }
        catch { return null; }
        finally
        {
            W32.SelectObject(mem, old);
            Native.DeleteObject(dib);
            Native.DeleteDC(mem);
            W32.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
