using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using Windows.Graphics.Imaging;

namespace MyNotch.Core;

// ===================== Нагрузка системы =====================
public sealed class SystemStats
{
    long lastIdle, lastKernel, lastUser;
    public int Cpu { get; private set; }
    public int Ram { get; private set; }
    public double RamUsedGb { get; private set; }

    public void Update()
    {
        if (Native.GetSystemTimes(out long idle, out long kernel, out long user))
        {
            long di = idle - lastIdle, total = (kernel - lastKernel) + (user - lastUser);
            if (lastKernel != 0 && total > 0) Cpu = (int)Math.Round(Math.Clamp((total - di) * 100.0 / total, 0, 100));
            lastIdle = idle; lastKernel = kernel; lastUser = user;
        }
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (Native.GlobalMemoryStatusEx(ref m))
        {
            Ram = (int)m.dwMemoryLoad;
            RamUsedGb = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
        }
    }
}

// ===================== Звонки: какое приложение сейчас слушает микрофон =====================
public sealed class CallMonitor
{
    public bool Active { get; private set; }
    public string App { get; private set; } = "";
    public DateTime Since { get; private set; }
    public event Action Changed;

    const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

    DateTime lastSeen;
    bool loggedSessErr, loggedRegErr;

    public void Poll()
    {
        string app = null, via = "";
        try
        {
            // настоящие программы для звонков (Telegram, Discord, WeChat…) важнее браузера, который держит микрофон просто так
            var apps = FromSessions();
            app = apps.FirstOrDefault(a => !Browsers.Contains(a)) ?? apps.FirstOrDefault();
            if (app != null) via = "запись с микрофона";
        }
        catch (Exception ex) { if (!loggedSessErr) { loggedSessErr = true; Log.Write("звонки (сеансы): " + ex.Message); } }
        if (app == null)
        {
            try { app = Find(); if (app != null) via = "доступ к микрофону"; }
            catch (Exception ex) { if (!loggedRegErr) { loggedRegErr = true; Log.Write("звонки (реестр): " + ex.Message); } }
        }
        var now = DateTime.Now;
        // браузер держит микрофон и просто так (вкладка с разрешением, расширение) — звонком считаем,
        // только если вкладка похожа на звонок или в микрофон действительно говорят
        if (app != null && !Active && Browsers.Contains(app) && !BrowserCallLikely(app, now)) app = null;
        // идущий звонок в браузере: если 3 минуты никто не говорит, а микрофон всё ещё занят — это уже не звонок
        if (app != null && Active && Browsers.Contains(app))
        {
            EnsureMeter();
            if (Store.S.BrowserCalls == 1 && (now - lastVoiceAt).TotalMinutes > 3) app = null;
        }
        if (app != null)
        {
            lastSeen = now;
            if (!Active)
            {
                Active = true; Since = now; App = app; lastVoiceAt = now;
                Log.Write($"звонок: начался — {app} ({via})");
                Changed?.Invoke();
            }
            else if (app != App) { App = app; Changed?.Invoke(); }
        }
        // Discord и другие на мгновение «отпускают» микрофон — не считаем это концом звонка, иначе секундомер сбросится
        else if (Active && (now - lastSeen).TotalSeconds > 8)
        {
            Active = false;
            Log.Write($"звонок: закончился — {App}, {(int)(now - Since).TotalMinutes} мин {(now - Since).Seconds} с");
            App = "";
            Changed?.Invoke();
        }
    }

    static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
    { "Chrome", "Edge", "msedge", "Firefox", "opera", "brave", "browser", "vivaldi", "Yandex" };

    // ---- браузер: звонком считаем, только когда в микрофон реально говорят ----
    DispatcherQueueTimer meter;
    readonly Queue<(DateTime t, bool loud)> frames = new();
    float noise = 0.01f;
    DateTime meterNeededAt, lastVoiceAt;
    bool loggedBrowserWait;

    void EnsureMeter()
    {
        meterNeededAt = DateTime.Now;
        if (meter != null) { if (!meter.IsRunning) meter.Start(); return; }
        meter = AppHost.Dq.CreateTimer();
        meter.Interval = TimeSpan.FromMilliseconds(100);
        meter.Tick += (_, _) =>
        {
            var now = DateTime.Now;
            if ((now - meterNeededAt).TotalSeconds > 3) { meter.Stop(); frames.Clear(); return; }   // больше не нужен
            float lvl = 0;
            try { lvl = AppHost.Audio.MicMuted ? 0 : AppHost.Audio.MicLevel(); } catch { }
            // фон комнаты подстраивается медленно, голос — заметно громче фона
            if (lvl < noise * 2.5f || lvl < 0.02f) noise = noise * 0.97f + lvl * 0.03f;
            float thr = Math.Max(0.05f, noise * 3.5f);
            frames.Enqueue((now, lvl > thr));
            if (lvl > thr) lastVoiceAt = now;
            while (frames.Count > 0 && (now - frames.Peek().t).TotalSeconds > 10) frames.Dequeue();
        };
        meter.Start();
    }

    bool BrowserCallLikely(string app, DateTime now)
    {
        int mode = Store.S.BrowserCalls;                // 0 — не считать, 1 — когда говорю, 2 — всегда
        if (mode == 2) return true;
        if (mode == 0) return false;
        EnsureMeter();
        // голос: не меньше 1,5 с речи за последние 10 с, и в трёх разных секундах
        int loud = 0; var secs = new HashSet<long>();
        foreach (var f in frames) if (f.loud) { loud++; secs.Add(f.t.Ticks / TimeSpan.TicksPerSecond); }
        if (loud >= 15 && secs.Count >= 3) { frames.Clear(); loggedBrowserWait = false; Log.Write($"звонок: в {app} слышен голос — считаю звонком"); return true; }
        if (!loggedBrowserWait) { loggedBrowserWait = true; Log.Write($"микрофон: {app} держит микрофон, но голоса нет — пока не считаю звонком"); }
        return false;
    }

    // Программы, которые держат микрофон постоянно, — это не звонок
    static readonly HashSet<string> Ignore = new(StringComparer.OrdinalIgnoreCase)
    { "Floe", "audiodg", "svchost", "NVIDIA Broadcast", "nvcontainer", "RzSynapse", "Razer Synapse", "RazerAppEngine", "SteelSeriesGG", "LGHUB", "lghub_agent", "obs64", "obs32" };

    static readonly Dictionary<string, string> Friendly = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Telegram"] = "Telegram", ["AyuGram"] = "Telegram", ["Weixin"] = "WeChat", ["WeChat"] = "WeChat", ["WeChatAppEx"] = "WeChat", ["Viber"] = "Viber", ["slack"] = "Slack", ["Discord"] = "Discord", ["DiscordPTB"] = "Discord", ["DiscordCanary"] = "Discord",
        ["WhatsApp"] = "WhatsApp", ["WhatsApp.Root"] = "WhatsApp", ["msedgewebview2"] = "WhatsApp", ["Zoom"] = "Zoom", ["ms-teams"] = "Teams",
        ["Teams"] = "Teams", ["Skype"] = "Skype", ["chrome"] = "Chrome", ["msedge"] = "Edge", ["firefox"] = "Firefox", ["browser"] = "Yandex", ["steamwebhelper"] = "Steam", ["steam"] = "Steam"
    };

    static string lastSeenSet = "";

    /// <summary>Подробная проверка для журнала: кто пишет с микрофона (сеансы записи и реестр Windows).</summary>
    public static string Diagnose()
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            var pids = AppHost.Audio.CapturingPids();
            sb.Append("сеансы записи: ");
            sb.Append(pids.Count == 0 ? "нет" : string.Join(", ", pids.Select(p => { try { using var pr = System.Diagnostics.Process.GetProcessById((int)p); return pr.ProcessName + "#" + p; } catch { return "?#" + p; } })));
        }
        catch (Exception ex) { sb.Append("сеансы: ошибка " + ex.Message); }
        sb.Append(" · реестр: ");
        try
        {
            var inUse = new List<string>();
            using var root = Registry.CurrentUser.OpenSubKey(Root);
            if (root == null) sb.Append("раздела нет");
            else
            {
                foreach (var name in root.GetSubKeyNames())
                {
                    if (name == "NonPackaged")
                    {
                        using var np = root.OpenSubKey(name);
                        foreach (var n2 in np?.GetSubKeyNames() ?? Array.Empty<string>()) { using var k = np.OpenSubKey(n2); if (InUse(k)) inUse.Add(System.IO.Path.GetFileName(n2.Replace('#', '\\'))); }
                    }
                    else { using var k = root.OpenSubKey(name); if (InUse(k)) inUse.Add(name); }
                }
                sb.Append(inUse.Count == 0 ? "никто" : string.Join(", ", inUse));
            }
        }
        catch (Exception ex) { sb.Append("ошибка " + ex.Message); }
        return sb.ToString();
    }

    // Прямая проверка: какие программы прямо сейчас записывают звук с микрофона
    static List<string> FromSessions()
    {
        var res = new List<string>();
        var all = AppHost.Audio.CapturingPids();
        string set = string.Join(",", all.OrderBy(p => p));
        if (set != lastSeenSet) { lastSeenSet = set; Log.Write("микрофон: " + Diagnose()); }
        foreach (uint pid in all)
        {
            if (pid == (uint)Environment.ProcessId) continue;
            string name;
            try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); name = p.ProcessName; } catch { continue; }
            if (Ignore.Contains(name)) continue;
            string f = Friendly.TryGetValue(name, out var fr) ? fr : name;
            if (!res.Contains(f)) res.Add(f);
        }
        return res;
    }

    static string Find()
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root);
        if (root == null) return null;
        foreach (var name in root.GetSubKeyNames())
        {
            if (name == "NonPackaged")
            {
                using var np = root.OpenSubKey(name);
                if (np == null) continue;
                foreach (var n2 in np.GetSubKeyNames())
                {
                    using var k = np.OpenSubKey(n2);
                    if (InUse(k))
                    {
                        string path = n2.Replace('#', '\\');
                        if (path.EndsWith("Floe.exe", StringComparison.OrdinalIgnoreCase)) continue;
                        return System.IO.Path.GetFileNameWithoutExtension(path);
                    }
                }
            }
            else
            {
                using var k = root.OpenSubKey(name);
                if (InUse(k))
                {
                    string s = name.Split('_')[0];
                    int dot = s.LastIndexOf('.');
                    return dot >= 0 && dot < s.Length - 1 ? s[(dot + 1)..] : s;
                }
            }
        }
        return null;
    }

    static bool InUse(RegistryKey k)
    {
        if (k == null) return false;
        return k.GetValue("LastUsedTimeStart") is long start && start > 0 && k.GetValue("LastUsedTimeStop") is long stop && stop == 0;
    }
}

// ===================== Погода (Open-Meteo, без ключей) =====================
// ===================== Погода на курорте Амирсой (верх и низ трасс) =====================
/// <summary>
/// Open-Meteo для точных координат курорта и двух высот: низ трасс 1630 м и верх 2290 м.
/// (У Gismeteo нет бесплатного открытого API — их данные доступны только по платному ключу.)
/// </summary>
public sealed class SkiWeather
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public bool Ok { get; private set; }
    public Resort Current => Store.S.Resorts.Count == 0 ? null : Store.S.Resorts[Math.Clamp(Store.S.ResortIndex, 0, Store.S.Resorts.Count - 1)];
    string loadedKey = "";
    public double TopTemp, TopFeels, BaseTemp, WindKmh, SnowDepthCm, NewSnowCm;
    public string Emoji { get; private set; } = "🏔️";
    public string Text { get; private set; } = "Загрузка…";
    public DateTime Updated { get; private set; }
    public event Action Changed;

    public async Task RefreshAsync(bool force = false)
    {
        var rs = Current;
        if (rs == null) { Ok = false; Text = "Добавьте курорт в Floe Studio"; Changed?.Invoke(); return; }
        string key = FormattableString.Invariant($"{rs.Lat}|{rs.Lon}|{rs.Base}|{rs.Top}");
        if (!force && Ok && key == loadedKey && (DateTime.Now - Updated).TotalMinutes < 25) return;
        double Lat = rs.Lat, Lon = rs.Lon;
        try
        {
            // Open-Meteo пересчитывает погоду на нужную высоту — так получаются верх и низ трасс
            string top = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={Lat}&longitude={Lon}&elevation={rs.Top}&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_speed_10m,snow_depth&daily=snowfall_sum&forecast_days=1&timezone=auto");
            string bas = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={Lat}&longitude={Lon}&elevation={rs.Base}&current=temperature_2m&timezone=auto");
            var tTop = http.GetStringAsync(top);
            var tBase = http.GetStringAsync(bas);
            using (var d = JsonDocument.Parse(await tTop))
            {
                var c = d.RootElement.GetProperty("current");
                TopTemp = c.GetProperty("temperature_2m").GetDouble();
                TopFeels = c.GetProperty("apparent_temperature").GetDouble();
                WindKmh = c.GetProperty("wind_speed_10m").GetDouble();
                SnowDepthCm = c.TryGetProperty("snow_depth", out var sd) && sd.ValueKind == JsonValueKind.Number ? sd.GetDouble() * 100 : 0;
                (Emoji, Text) = WeatherService.Describe(c.GetProperty("weather_code").GetInt32(), c.GetProperty("is_day").GetInt32() == 1);
                var daily = d.RootElement.GetProperty("daily");
                NewSnowCm = daily.TryGetProperty("snowfall_sum", out var sf) && sf.GetArrayLength() > 0 && sf[0].ValueKind == JsonValueKind.Number ? sf[0].GetDouble() : 0;
            }
            using (var d = JsonDocument.Parse(await tBase)) BaseTemp = d.RootElement.GetProperty("current").GetProperty("temperature_2m").GetDouble();
            Ok = true; Updated = DateTime.Now; loadedKey = key;
        }
        catch (Exception ex) { Ok = false; Text = "Нет связи"; Log.Write("ski: " + ex.Message); }
        Changed?.Invoke();
    }
}

public sealed class WeatherService
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public bool Ok { get; private set; }
    public double Temp { get; private set; }
    public double Feels { get; private set; }
    public string Emoji { get; private set; } = "🌡️";
    public string Text { get; private set; } = "Загрузка…";
    public string City { get; private set; } = "";
    public DateTime Updated { get; private set; }
    public event Action Changed;

    public async Task RefreshAsync(bool force = false)
    {
        if (!force && Ok && (DateTime.Now - Updated).TotalMinutes < 25) return;
        var s = Store.S;
        try
        {
            if (!s.HasCoords || force)
            {
                string url = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=ru&name=" + Uri.EscapeDataString(s.City ?? "");
                using var geo = JsonDocument.Parse(await http.GetStringAsync(url));
                if (geo.RootElement.TryGetProperty("results", out var res) && res.GetArrayLength() > 0)
                {
                    var r0 = res[0];
                    s.Lat = r0.GetProperty("latitude").GetDouble();
                    s.Lon = r0.GetProperty("longitude").GetDouble();
                    s.CityName = r0.TryGetProperty("name", out var nm) ? nm.GetString() : s.City;
                    s.HasCoords = true;
                    Store.SaveSoon();
                }
                else { Ok = false; Text = "Город не найден"; Changed?.Invoke(); return; }
            }
            string w = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={s.Lat}&longitude={s.Lon}&current=temperature_2m,apparent_temperature,weather_code,is_day&timezone=auto");
            using var doc = JsonDocument.Parse(await http.GetStringAsync(w));
            var c = doc.RootElement.GetProperty("current");
            Temp = c.GetProperty("temperature_2m").GetDouble();
            Feels = c.GetProperty("apparent_temperature").GetDouble();
            int code = c.GetProperty("weather_code").GetInt32();
            bool day = c.GetProperty("is_day").GetInt32() == 1;
            (Emoji, Text) = Describe(code, day);
            City = s.CityName;
            Ok = true;
            Updated = DateTime.Now;
        }
        catch (Exception ex) { Log.Write("weather: " + ex.Message); if (!Ok) Text = "Нет сети"; }
        Changed?.Invoke();
    }

    public static (string, string) Describe(int code, bool day) => code switch
    {
        0 => (day ? "☀️" : "🌙", "Ясно"),
        1 or 2 => (day ? "🌤️" : "☁️", "Малооблачно"),
        3 => ("☁️", "Пасмурно"),
        45 or 48 => ("🌫️", "Туман"),
        >= 51 and <= 57 => ("🌦️", "Морось"),
        >= 61 and <= 67 => ("🌧️", "Дождь"),
        >= 71 and <= 77 => ("🌨️", "Снег"),
        >= 80 and <= 82 => ("🌧️", "Ливень"),
        85 or 86 => ("🌨️", "Снегопад"),
        >= 95 => ("⛈️", "Гроза"),
        _ => ("🌡️", "—")
    };
}

// ===================== Синхронные тексты песен (LRCLIB) =====================
public sealed class LyricsService
{
    static readonly HttpClient http = CreateClient();
    static HttpClient CreateClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Floe/3.0 (personal use)");
        return h;
    }

    static readonly Regex Stamp = new(@"\[(\d+):(\d+(?:[.:]\d+)?)\]", RegexOptions.Compiled);
    string key = "";
    public List<(TimeSpan t, string text)> Lines { get; private set; }
    public bool Loading { get; private set; }
    public event Action Changed;

    /// <summary>true — строки с точным временем; false — обычный текст, время строк примерное.</summary>
    public bool Synced { get; private set; }
    public string Source { get; private set; } = "";

    public async Task LoadAsync(string artist, string title, TimeSpan duration)
    {
        string k = artist + "|" + title;
        if (k == key) return;
        key = k; Lines = null; Synced = false; Source = "";
        if (string.IsNullOrWhiteSpace(title)) { Changed?.Invoke(); return; }
        Loading = true; Changed?.Invoke();
        try
        {
            var (synced, plain, src) = await FindAsync(artist ?? "", title, duration);
            if (k != key) return;
            if (synced != null) { Lines = Parse(synced); Synced = true; Source = src; }
            else if (plain != null) { Lines = Spread(plain, duration); Synced = false; Source = src; }
            if (Lines != null && Lines.Count == 0) Lines = null;
        }
        catch (Exception ex) { Log.Write("lyrics: " + ex.Message); }
        finally { if (k == key) { Loading = false; Changed?.Invoke(); } }
    }

    // Чистим название: «(feat. …)», «[Remix]», «- Live», второстепенные исполнители
    // Чистим название: «(Slowed)», «(Sped Up)», «(feat. …)», «[Remix]», «- Live», «prod. by …»
    static readonly string Junk = @"slowed|sped|speed\s*up|reverb|nightcore|bass\s*boost|8d|feat|ft\.|prod|remix|live|version|edit|remaster|official|explicit|lyrics|ремикс|при уч|замедл|ускор";
    static string CleanTitle(string t)
    {
        t = Regex.Replace(t, @"\s*[\(\[][^\)\]]*(" + Junk + @")[^\)\]]*[\)\]]?", "", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"\s+[-–—|]\s+(" + Junk + @").*$", "", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"\s+(prod\.?|feat\.?|ft\.)\s.*$", "", RegexOptions.IgnoreCase);
        return t.Trim();
    }
    /// <summary>Замедленная или ускоренная версия — время строк оригинала нужно растянуть под её длительность.</summary>
    static bool Altered(string t) => Regex.IsMatch(t, @"slowed|sped|speed\s*up|nightcore|замедл|ускор", RegexOptions.IgnoreCase);

    static string MainArtist(string a)
    {
        var parts = Regex.Split(a, @"\s*(,|&| feat\.? | ft\.? | x | и )\s*", RegexOptions.IgnoreCase);
        return parts.Length > 0 ? parts[0].Trim() : a;
    }
    static string Norm(string s) => Regex.Replace(s.ToLowerInvariant().Replace('ё', 'е'), @"[^\p{L}\p{N}]+", "");

    async Task<(string synced, string plain, string src)> FindAsync(string artist, string title, TimeSpan duration)
    {
        string plain = null, plainSrc = null;
        string ct = CleanTitle(title), ma = MainArtist(artist);

        // 1) LRCLIB: точное совпадение, затем поиск по очищенному названию
        bool altered = Altered(title);
        foreach (var (a, t) in new[] { (artist, title), (ma, ct) }.Distinct())
        {
            try
            {
                string q = "artist_name=" + Uri.EscapeDataString(a) + "&track_name=" + Uri.EscapeDataString(t);
                bool useDur = duration.TotalSeconds > 5 && !altered;
                var resp = await http.GetAsync("https://lrclib.net/api/get?" + q + (useDur ? "&duration=" + (int)duration.TotalSeconds : ""));
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                    if (Str(doc.RootElement, "syncedLyrics") is string sl) return (Rescale(sl, doc.RootElement, duration, altered), null, "LRCLIB");
                    plain ??= Str(doc.RootElement, "plainLyrics"); plainSrc ??= plain != null ? "LRCLIB" : null;
                }
            }
            catch { }
        }
        foreach (string q in new[] { ma + " " + ct, ct }.Distinct())
        {
            try
            {
                using var doc = JsonDocument.Parse(await http.GetStringAsync("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q)));
                string nt = Norm(ct), na = Norm(ma);
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    string tn = Norm(Str(item, "trackName") ?? ""), an = Norm(Str(item, "artistName") ?? "");
                    // в базе названия бывают записаны с мусором («Пролетают дни - Каспер (prod. …»), поэтому ищем вхождение
                    bool titleOk = nt.Length > 0 && (tn.Contains(nt) || (tn.Length > 3 && nt.Contains(tn)));
                    bool artistOk = na.Length == 0 || an.Contains(na) || na.Contains(an) || tn.Contains(na);
                    if (!titleOk || !artistOk) continue;
                    if (Str(item, "syncedLyrics") is string sl) return (Rescale(sl, item, duration, altered), null, "LRCLIB");
                    if (plain == null && Str(item, "plainLyrics") is string pl) { plain = pl; plainSrc = "LRCLIB"; }
                }
            }
            catch { }
            if (plain != null) break;
        }
        if (plain != null) return (null, plain, plainSrc);

        // 2) Genius — много русских песен, текст без времени строк
        // (Genius закрыл доступ для программ — отвечает 403, поэтому не используется)

        // 3) lyrics.ovh
        try
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.lyrics.ovh/v1/" + Uri.EscapeDataString(ma) + "/" + Uri.EscapeDataString(ct)));
            if (Str(doc.RootElement, "lyrics") is string l && l.Trim().Length > 0) return (null, l, "lyrics.ovh");
        }
        catch { }
        return (null, null, "");
    }

    // Для замедленной/ускоренной версии растягиваем метки времени: [мм:сс.xx] × (наша длительность / оригинальная)
    static string Rescale(string lrc, JsonElement item, TimeSpan ours, bool altered)
    {
        if (!altered || ours.TotalSeconds < 10 || !item.TryGetProperty("duration", out var d) || d.ValueKind != JsonValueKind.Number) return lrc;
        double k = ours.TotalSeconds / Math.Max(1, d.GetDouble());
        if (k < 0.5 || k > 2 || Math.Abs(k - 1) < 0.02) return lrc;
        return Stamp.Replace(lrc, m =>
        {
            double sec = int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value.Replace(':', '.'), System.Globalization.CultureInfo.InvariantCulture);
            var t = TimeSpan.FromSeconds(sec * k);
            return $"[{(int)t.TotalMinutes:00}:{t.Seconds:00}.{t.Milliseconds / 10:00}]";
        });
    }

    static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString().Trim().Length > 0 ? v.GetString() : null;

    static readonly HttpClient web = CreateWeb();
    static HttpClient CreateWeb()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36");
        h.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ru,en;q=0.8");
        return h;
    }

    static async Task<string> GeniusAsync(string artist, string title)
    {
        using var doc = JsonDocument.Parse(await web.GetStringAsync("https://genius.com/api/search/multi?per_page=5&q=" + Uri.EscapeDataString(artist + " " + title)));
        string nt = Norm(title), na = Norm(artist), url = null;
        foreach (var sec in doc.RootElement.GetProperty("response").GetProperty("sections").EnumerateArray())
        {
            if (!sec.TryGetProperty("hits", out var hits)) continue;
            foreach (var hit in hits.EnumerateArray())
            {
                if (Str(hit, "type") != "song" || !hit.TryGetProperty("result", out var r)) continue;
                string t = Norm(Str(r, "title") ?? ""), ar = Norm(r.TryGetProperty("primary_artist", out var pa) ? Str(pa, "name") ?? "" : "");
                bool titleOk = t.Length > 0 && (t.Contains(nt) || nt.Contains(t));
                bool artistOk = na.Length == 0 || ar.Contains(na) || na.Contains(ar);
                if (titleOk && artistOk) { url = Str(r, "url"); break; }
            }
            if (url != null) break;
        }
        if (url == null) return null;
        string html = await web.GetStringAsync(url);
        var sb = new StringBuilder();
        foreach (Match m in Regex.Matches(html, "<div[^>]*data-lyrics-container=\"true\"[^>]*>(.*?)</div>(?=\\s*(<div[^>]*data-lyrics-container|<div[^>]*class=\"[^\"]*(LyricsFooter|RightSidebar|Lyrics__Footer)))", RegexOptions.Singleline))
            sb.Append(m.Groups[1].Value).Append("<br/>");
        if (sb.Length == 0)
            foreach (Match m in Regex.Matches(html, "<div[^>]*data-lyrics-container=\"true\"[^>]*>(.*?)</div>", RegexOptions.Singleline))
                sb.Append(m.Groups[1].Value).Append("<br/>");
        if (sb.Length == 0) return null;
        string text = Regex.Replace(sb.ToString(), @"<br\s*/?>", "\n");
        text = Regex.Replace(text, "<[^>]+>", "");
        text = System.Net.WebUtility.HtmlDecode(text);
        return text.Trim().Length > 0 ? text : null;
    }

    // Обычный текст без времени: раскладываем строки по длительности песни (пропуская вступление)
    static List<(TimeSpan, string)> Spread(string text, TimeSpan duration)
    {
        var lines = text.Replace("\r", "").Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !(l.StartsWith("[") && l.EndsWith("]")))   // [Куплет 1], [Припев]
            .ToList();
        var list = new List<(TimeSpan, string)>();
        if (lines.Count == 0) return list;
        double total = duration.TotalSeconds > 20 ? duration.TotalSeconds : 180;
        double start = total * 0.07, span = total * 0.86;
        for (int i = 0; i < lines.Count; i++) list.Add((TimeSpan.FromSeconds(start + span * i / lines.Count), lines[i]));
        return list;
    }

    static List<(TimeSpan, string)> Parse(string lrc)
    {
        var list = new List<(TimeSpan, string)>();
        foreach (var raw in lrc.Split('\n'))
        {
            var ms = Stamp.Matches(raw);
            if (ms.Count == 0) continue;
            string text = Stamp.Replace(raw, "").Trim();
            foreach (Match m in ms)
            {
                double sec = double.Parse(m.Groups[2].Value.Replace(':', '.'), System.Globalization.CultureInfo.InvariantCulture);
                list.Add((TimeSpan.FromMinutes(int.Parse(m.Groups[1].Value)) + TimeSpan.FromSeconds(sec), text));
            }
        }
        list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return list;
    }

    public int IndexAt(TimeSpan pos)
    {
        if (Lines == null || Lines.Count == 0) return -1;
        int idx = -1;
        for (int i = 0; i < Lines.Count; i++) { if (Lines[i].t <= pos + TimeSpan.FromMilliseconds(250)) idx = i; else break; }
        return idx;
    }
}

// ===================== Буфер обмена (Win32 — работает без фокуса) =====================
public static class ClipboardIO
{
    static uint excludeFmt;

    public static string ReadText()
    {
        if (excludeFmt == 0) excludeFmt = Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        for (int i = 0; i < 6; i++)
        {
            if (Native.OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    if (Native.IsClipboardFormatAvailable(excludeFmt)) return null; // менеджеры паролей просят не запоминать
                    if (!Native.IsClipboardFormatAvailable(13)) return null;
                    IntPtr h = Native.GetClipboardData(13);
                    if (h == IntPtr.Zero) return null;
                    IntPtr p = Native.GlobalLock(h);
                    if (p == IntPtr.Zero) return null;
                    try { return Marshal.PtrToStringUni(p); } finally { Native.GlobalUnlock(h); }
                }
                finally { Native.CloseClipboard(); }
            }
            Thread.Sleep(25);
        }
        return null;
    }

    public static bool WriteText(IntPtr owner, string text)
    {
        for (int i = 0; i < 6; i++)
        {
            if (Native.OpenClipboard(owner))
            {
                try
                {
                    Native.EmptyClipboard();
                    byte[] bytes = Encoding.Unicode.GetBytes(text + "\0");
                    IntPtr h = Native.GlobalAlloc(0x0002, (UIntPtr)bytes.Length);
                    IntPtr p = Native.GlobalLock(h);
                    Marshal.Copy(bytes, 0, p, bytes.Length);
                    Native.GlobalUnlock(h);
                    Native.SetClipboardData(13, h);
                    return true;
                }
                finally { Native.CloseClipboard(); }
            }
            Thread.Sleep(25);
        }
        return false;
    }
}

// ===================== Энергосбережение и сон в играх =====================
public static class Power
{
    public static bool Sleeping { get; private set; }
    public static IntPtr IslandMonitor;
    public static event Action<bool> SleepChanged;
    static DispatcherQueueTimer poll, soon;
    static WinEventProc proc;
    static IntPtr hook;
    static readonly uint myPid = (uint)Environment.ProcessId;
    static bool efficiency;
    static readonly HashSet<string> SystemOverlays = new(StringComparer.OrdinalIgnoreCase)
    { "explorer", "ScreenClippingHost", "SnippingTool", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp", "LockApp", "TextInputHost" };

    public static void Start(DispatcherQueue dq)
    {
        poll = dq.CreateTimer();
        poll.Interval = TimeSpan.FromSeconds(3);
        poll.Tick += (s, e) => Check();
        poll.Start();
        soon = dq.CreateTimer();
        soon.Interval = TimeSpan.FromMilliseconds(700);
        soon.IsRepeating = false;
        soon.Tick += (s, e) => Check();
        proc = (h, ev, hwnd, idObj, idChild, th, time) => { soon.Stop(); soon.Start(); };
        hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND
        SetPriority(false);
        Check();
    }

    public static void Stop() { if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook); poll?.Stop(); }

    // ---- игры: что запущено, сколько играли, что пропустили ----
    public static string GameName { get; private set; } = "";
    public static DateTime GameSince;
    public static int Missed;
    static bool sleepByLock;

    static string ForegroundName()
    {
        try
        {
            IntPtr f = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(f, out uint pid);
            using var p = System.Diagnostics.Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch { return ""; }
    }

    static bool InList(List<string> list, string name) =>
        name.Length > 0 && list.Any(x => x.Length > 0 && (name.Equals(x.Replace(".exe", "", StringComparison.OrdinalIgnoreCase), StringComparison.OrdinalIgnoreCase) || name.Contains(x, StringComparison.OrdinalIgnoreCase)));

    public static void Check()
    {
        string fgName = ForegroundName();
        bool fs;
        if (InList(Store.S.GameIgnore, fgName)) fs = false;
        else if (InList(Store.S.GameApps, fgName)) fs = true;
        else fs = Store.S.SleepInFullscreen && IsFullscreen();
        if (fs == Sleeping) return;
        Sleeping = fs;
        if (fs)
        {
            sleepByLock = Native.SHQueryUserNotificationState(out int qs) == 0 && qs == 1;
            GameName = fgName; GameSince = DateTime.Now; Missed = 0;
        }
        else ReportGame();
        try
        {
            IntPtr f = Native.GetForegroundWindow();
            Log.Write(fs ? $"Сон: полный экран — {Native.ClassOf(f)} «{Native.TitleOf(f)}»" : "Сон: проснулся");
        }
        catch { }
        SetPriority(fs);
        SetEfficiency(fs || efficiency);
        if (fs) Trim();
        SleepChanged?.Invoke(fs);
    }

    static bool FullscreenOnIslandMonitor()
    {
        if (IslandMonitor == IntPtr.Zero) return true;
        IntPtr f = Native.GetForegroundWindow();
        return f == IntPtr.Zero || Native.MonitorFromWindow(f, 2) == IslandMonitor;
    }

    static bool IsFullscreen()
    {
        if (Native.SHQueryUserNotificationState(out int st) == 0)
        {
            // 1 — экран заблокирован, 2 — полноэкранное приложение, 3 — игра DirectX, 4 — режим презентации
            if (st == 1 || st == 4) return true;
            if ((st == 2 || st == 3) && FullscreenOnIslandMonitor()) return true;
        }
        IntPtr f = Native.GetForegroundWindow();
        if (f == IntPtr.Zero) return false;
        string cls = Native.ClassOf(f);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        Native.GetWindowThreadProcessId(f, out uint pid);
        if (pid == myPid) return false;
        // системные наложения (Alt+Tab, «Ножницы», Пуск, поиск) — не игра
        if (cls is "XamlExplorerHostIslandWindow" or "ForegroundStaging" or "MultitaskingViewFrame" or "Windows.UI.Core.CoreWindow") return false;
        try
        {
            using var proc = System.Diagnostics.Process.GetProcessById((int)pid);
            if (SystemOverlays.Contains(proc.ProcessName)) return false;
        }
        catch { }
        // развёрнутое окно — это не игра: панель Windows скрыта, поэтому оно и так занимает весь экран
        if (Native.IsZoomed(f)) return false;
        if (!Native.GetWindowRect(f, out RECT r)) return false;
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        IntPtr mon = Native.MonitorFromWindow(f, 2);
        if (IslandMonitor != IntPtr.Zero && mon != IslandMonitor) return false; // полный экран на другом мониторе не мешает
        if (!Native.GetMonitorInfo(mon, ref mi)) return false;
        return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top && r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
    }

    static void ReportGame()
    {
        var dur = DateTime.Now - GameSince;
        if (!Store.S.GameReport || sleepByLock || dur.TotalMinutes < 3 || GameName.Length == 0) return;
        string name = GameName, len = L.Dur(new TimeSpan(dur.Hours + dur.Days * 24, dur.Minutes, 0));
        int missed = Missed;
        Log.Write($"игра: {name} — {len}, уведомлений пропущено {missed}");
        AppHost.Dq?.TryEnqueue(() =>
        {
            string sub = missed > 0 ? L.T("Пока вы играли, пришло уведомлений: ") + missed : L.T("Floe спал и не мешал");
            AppHost.Island?.ShowPeek("\uE7FC", name + " · " + len, sub, new SkiaSharp.SKColor(120, 200, 255), -1, null, 5000);
        });
    }

    /// <summary>Режим эффективности Windows 11 (EcoQoS): процесс работает на медленных ядрах и почти не тратит энергию.</summary>
    public static void SetIdle(bool idle)
    {
        efficiency = idle;
        if (!Sleeping) SetEfficiency(idle);
    }

    static void SetEfficiency(bool on)
    {
        try
        {
            var st = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = on ? 1u : 0u };
            Native.SetProcessInformation(Native.GetCurrentProcess(), 4, ref st, (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
        }
        catch { }
    }

    static void SetPriority(bool sleeping)
    {
        // В фоне — ниже обычного, во сне — самый низкий: игры и другие программы всегда важнее
        Native.SetPriorityClass(Native.GetCurrentProcess(), sleeping ? 0x40u : 0x4000u);
    }

    public static void Trim()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Optimized, false);
            Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
        }
        catch { }
    }
}

// ===================== Обычная панель задач Windows =====================
public static class Taskbar
{
    static APPBARDATA New() => new() { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };

    public static bool IsAutoHide()
    {
        var d = New();
        return (Native.SHAppBarMessage(4, ref d).ToInt64() & 1) != 0;
    }

    static void SetAutoHide(bool on)
    {
        var d = New();
        d.hWnd = TrayService.RealTray();
        d.lParam = new IntPtr(on ? 1 : 2);
        Native.SHAppBarMessage(10, ref d);
    }

    const string Key = @"Software\Floe";

    public static void Hide()
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        if (k.GetValue("TbChanged") is not int c || c == 0)
        {
            k.SetValue("TbPrevAutoHide", IsAutoHide() ? 1 : 0, RegistryValueKind.DWord);
            k.SetValue("TbChanged", 1, RegistryValueKind.DWord);
        }
        SetAutoHide(true);
        HideWindows();
    }

    static IEnumerable<IntPtr> TrayWindows()
    {
        var main = TrayService.RealTray();
        if (main != IntPtr.Zero) yield return main;
        IntPtr h = IntPtr.Zero;
        while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return h;
    }

    /// <summary>Спрятать панель Windows целиком, чтобы она не выезжала у нижнего края.</summary>
    public static void HideWindows()
    {
        foreach (var h in TrayWindows()) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, 0);
    }

    public static void Restore()
    {
        foreach (var h in TrayWindows()) Native.ShowWindow(h, 5);
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (k.GetValue("TbChanged") is int c && c == 1)
            {
                SetAutoHide(k.GetValue("TbPrevAutoHide") is int p && p == 1);
                k.SetValue("TbChanged", 0, RegistryValueKind.DWord);
            }
        }
        catch { }
    }
}

