using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MyNotch.Core;

/// <summary>Микрофон и камера заняты другой программой — цветные точки на пилюле, как в iPhone.</summary>
public static class PrivacyDots
{
    public static bool Mic { get; private set; }
    public static bool Cam { get; private set; }
    static long at;
    const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public static void Poll()
    {
        long now = Environment.TickCount64;
        if (now - at < 2000) return;
        at = now;
        try { Mic = InUse("microphone"); Cam = InUse("webcam"); } catch { }
    }

    static bool InUse(string cap)
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root + cap);
        if (root == null) return false;
        foreach (var name in root.GetSubKeyNames())
        {
            if (name == "NonPackaged")
            {
                using var np = root.OpenSubKey(name);
                if (np == null) continue;
                foreach (var n2 in np.GetSubKeyNames())
                {
                    if (n2.EndsWith("Floe.exe", StringComparison.OrdinalIgnoreCase)) continue;   // свой микрофон (Джарвис) не считаем
                    using var k = np.OpenSubKey(n2);
                    if (Busy(k)) return true;
                }
            }
            else { using var k = root.OpenSubKey(name); if (Busy(k)) return true; }
        }
        return false;
    }

    static bool Busy(RegistryKey k) => k != null && k.GetValue("LastUsedTimeStart") is long s && s > 0 && k.GetValue("LastUsedTimeStop") is long e && e == 0;
}

/// <summary>Идущая загрузка в папку «Загрузки»: браузеры пишут во временные файлы .crdownload / .part.</summary>
public static class DownloadWatch
{
    public sealed class Item { public string Name = ""; public long Size; public double Speed; public DateTime Seen; }
    public static Item Current { get; private set; }
    public static bool Active => Current != null && (DateTime.Now - Current.Seen).TotalSeconds < 4;
    public static event Action<string> Finished;

    static readonly string[] Ext = { ".crdownload", ".part", ".download", ".partial", ".opdownload", ".!ut" };
    static readonly Dictionary<string, (long size, DateTime t)> last = new();
    static long at;
    static string lastName;

    public static void Poll()
    {
        long now = Environment.TickCount64;
        if (now - at < 1000) return;
        at = now;
        try
        {
            string dir = PcControl.Downloads;
            if (!Directory.Exists(dir)) return;
            Item best = null;
            var seen = new HashSet<string>();
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (Array.IndexOf(Ext, ext) < 0) continue;
                var fi = new FileInfo(f);
                seen.Add(f);
                if ((DateTime.Now - fi.LastWriteTime).TotalSeconds > 20) continue;   // брошенный обрывок
                double speed = 0;
                if (last.TryGetValue(f, out var prev))
                {
                    double dt = (DateTime.Now - prev.t).TotalSeconds;
                    if (dt > 0.2) speed = Math.Max(0, (fi.Length - prev.size) / dt);
                }
                last[f] = (fi.Length, DateTime.Now);
                string name = Path.GetFileNameWithoutExtension(f);
                if (name.StartsWith("Unconfirmed ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Не подтверждено", StringComparison.OrdinalIgnoreCase)) name = "Загрузка…";
                var it = new Item { Name = name, Size = fi.Length, Speed = speed, Seen = DateTime.Now };
                if (best == null || it.Speed > best.Speed) best = it;
            }
            foreach (var k in last.Keys.Where(k => !seen.Contains(k)).ToList()) last.Remove(k);
            if (best != null)
            {
                if (Current != null && Current.Name == best.Name && best.Speed == 0) best.Speed = Current.Speed * 0.6;
                Current = best; lastName = best.Name;
            }
            else if (Current != null && (DateTime.Now - Current.Seen).TotalSeconds > 3)
            {
                Current = null;
                if (lastName != null) { string n = lastName; lastName = null; AppHost.Dq?.TryEnqueue(() => Finished?.Invoke(n)); }
            }
        }
        catch { }
    }

    public static string Size(double b) => b >= 1 << 30 ? $"{b / (1 << 30):0.0} ГБ" : b >= 1 << 20 ? $"{b / (1 << 20):0} МБ" : $"{b / 1024:0} КБ";
}

/// <summary>Сколько пользователь ничего не трогал — для «сна» персонажа.</summary>
public static class IdleTime
{
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO p);

    public static double Seconds
    {
        get
        {
            var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref li)) return 0;
            return unchecked((uint)Environment.TickCount - li.dwTime) / 1000.0;
        }
    }
}
