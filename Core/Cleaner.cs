using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MyNotch.Core;

/// <summary>
/// Очистка памяти и диска (вкладка «Система»).
/// Память: просим Windows выгрузить неиспользуемые страницы программ (EmptyWorkingSet) — это безопасно,
/// программы ничего не теряют, просто страницы при необходимости подгрузятся снова.
/// Диск: временные файлы, отчёты о сбоях и кэш шейдеров старше суток; занятые файлы пропускаются.
/// </summary>
public static class Cleaner
{
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
    [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int cls, ref int info, int len);

    public record AppMem(string Name, int Count, long Bytes, int[] Pids);

    public static volatile bool Busy;
    public static long LastFreed = -1;
    public static DateTime LastClean = DateTime.MinValue;
    public static List<AppMem> Top = new();
    static DateTime topAt = DateTime.MinValue;
    static bool topBusy;
    public static event Action Changed;

    // ----- память -----

    public static (double usedGb, double totalGb, double freeGb, int load) Memory()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!Native.GlobalMemoryStatusEx(ref m)) return (0, 0, 0, 0);
        double total = m.ullTotalPhys / 1073741824.0, free = m.ullAvailPhys / 1073741824.0;
        return (total - free, total, free, (int)m.dwMemoryLoad);
    }

    static ulong Avail()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return Native.GlobalMemoryStatusEx(ref m) ? m.ullAvailPhys : 0;
    }

    static int Trim(IEnumerable<int> pids)
    {
        int n = 0;
        foreach (int pid in pids)
        {
            IntPtr h = Native.OpenProcess(0x1000 | 0x0100, false, (uint)pid); // QUERY_LIMITED_INFORMATION | SET_QUOTA
            if (h == IntPtr.Zero) continue;
            try { if (EmptyWorkingSet(h)) n++; } finally { Native.CloseHandle(h); }
        }
        return n;
    }

    /// <summary>Очистить память всех программ. deep — ещё и сбросить резервный список (нужны права администратора).</summary>
    public static void CleanRam(bool deep, bool quiet = false)
    {
        if (Busy) return;
        Busy = true; Changed?.Invoke();
        Task.Run(() =>
        {
            ulong before = Avail();
            var pids = Process.GetProcesses().Select(p => { int id = p.Id; p.Dispose(); return id; }).Where(id => id > 4).ToList();
            Trim(pids);
            bool deepOk = true;
            if (deep)
            {
                int cmd = 4; // MemoryPurgeStandbyList
                deepOk = NtSetSystemInformation(80, ref cmd, 4) == 0;
            }
            Thread.Sleep(600);
            long freed = (long)Avail() - (long)before;
            AppHost.Dq?.TryEnqueue(() =>
            {
                LastFreed = Math.Max(0, freed); LastClean = DateTime.Now; Busy = false;
                topAt = DateTime.MinValue;
                if (!quiet)
                {
                    string sub = "Освобождено " + Size(LastFreed) + (deep && !deepOk ? " · для глубокой очистки запустите Floe от администратора" : "");
                    AppHost.Notify("", "Память очищена", sub, new SkiaSharp.SKColor(48, 209, 88));
                }
                Changed?.Invoke();
            });
        });
    }

    public static void TrimApp(AppMem a)
    {
        Task.Run(() =>
        {
            ulong before = Avail();
            Trim(a.Pids);
            Thread.Sleep(300);
            long freed = Math.Max(0, (long)Avail() - (long)before);
            AppHost.Dq?.TryEnqueue(() => { LastFreed = freed; topAt = DateTime.MinValue; AppHost.Notify("", a.Name + ": память сжата", "Освобождено " + Size(freed), new SkiaSharp.SKColor(48, 209, 88), true); Changed?.Invoke(); });
        });
    }

    /// <summary>Самые «тяжёлые» программы (раз в 3 секунды, в фоне).</summary>
    public static void RefreshTop()
    {
        if (topBusy || (DateTime.Now - topAt).TotalSeconds < 3) return;
        topBusy = true; topAt = DateTime.Now;
        Task.Run(() =>
        {
            var list = new List<AppMem>();
            try
            {
                var groups = new Dictionary<string, (int n, long b, List<int> pids)>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id <= 4 || p.ProcessName is "Idle" or "System" or "Memory Compression" or "Registry") continue;
                        long ws = p.WorkingSet64;
                        if (!groups.TryGetValue(p.ProcessName, out var g)) g = (0, 0, new List<int>());
                        g.pids.Add(p.Id);
                        groups[p.ProcessName] = (g.n + 1, g.b + ws, g.pids);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                list = groups.OrderByDescending(g => g.Value.b).Take(3)
                    .Select(g => new AppMem(Pretty(g.Key), g.Value.n, g.Value.b, g.Value.pids.ToArray())).ToList();
            }
            catch { }
            AppHost.Dq?.TryEnqueue(() => { Top = list; topBusy = false; Changed?.Invoke(); });
        });
    }

    static string Pretty(string n) => n.Length > 0 ? char.ToUpperInvariant(n[0]) + n[1..] : n;

    /// <summary>«Держать память свободной»: если занято больше 80%, тихо чистим (не чаще раза в 10 минут).</summary>
    public static void AutoCheck()
    {
        if (!Store.S.KeepRamLow || Busy) return;
        if ((DateTime.Now - LastClean).TotalMinutes < 10) return;
        if (Memory().load >= 80) CleanRam(false, quiet: true);
    }

    // ----- диск -----

    public static long DiskBytes = -1;
    public static int DiskFiles;
    public static bool DiskBusy;
    static readonly TimeSpan MinAge = TimeSpan.FromDays(1);

    static IEnumerable<string> Folders()
    {
        string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.GetTempPath();
        yield return Path.Combine(la, "CrashDumps");
        yield return Path.Combine(la, "D3DSCache");
        yield return Path.Combine(la, "NVIDIA", "DXCache");
        yield return Path.Combine(la, "NVIDIA", "GLCache");
        yield return Path.Combine(la, "AMD", "DxCache");
        yield return Path.Combine(la, "AMD", "DxcCache");
        yield return Path.Combine(la, "Microsoft", "Windows", "WER", "ReportArchive");
        yield return Path.Combine(la, "Microsoft", "Windows", "WER", "ReportQueue");
    }

    static IEnumerable<FileInfo> Candidates()
    {
        var now = DateTime.Now;
        foreach (var dir in Folders())
        {
            if (!Directory.Exists(dir)) continue;
            IEnumerable<FileInfo> files;
            try { files = new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint }); }
            catch { continue; }
            foreach (var f in files)
            {
                bool ok;
                try { ok = now - f.LastWriteTime > MinAge; } catch { ok = false; }
                if (ok) yield return f;
            }
        }
    }

    public static void Scan()
    {
        if (DiskBusy) return;
        DiskBusy = true; Changed?.Invoke();
        Task.Run(() =>
        {
            long b = 0; int n = 0;
            try { foreach (var f in Candidates()) { try { b += f.Length; n++; } catch { } } } catch { }
            AppHost.Dq?.TryEnqueue(() => { DiskBytes = b; DiskFiles = n; DiskBusy = false; Changed?.Invoke(); });
        });
    }

    public static void CleanDisk()
    {
        if (DiskBusy) return;
        DiskBusy = true; Changed?.Invoke();
        Task.Run(() =>
        {
            long freed = 0; int n = 0;
            foreach (var f in Candidates().ToList())
            {
                try { long len = f.Length; f.Delete(); freed += len; n++; } catch { } // занятые файлы пропускаем
            }
            foreach (var dir in Folders())
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var d in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length))
                        try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
                }
                catch { }
            }
            AppHost.Dq?.TryEnqueue(() =>
            {
                DiskBusy = false;
                AppHost.Notify("", "Диск очищен", $"Удалено {n} файлов · {Size(freed)}", new SkiaSharp.SKColor(48, 209, 88));
                Scan();
            });
        });
    }

    public static double FreeDiskGb()
    {
        try { return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace / 1073741824.0; } catch { return 0; }
    }

    public static string Size(long b) =>
        b >= 1L << 30 ? (b / 1073741824.0).ToString("0.00") + " ГБ" : b >= 1 << 20 ? (b / 1048576.0).ToString("0") + " МБ" : (b / 1024.0).ToString("0") + " КБ";
}
