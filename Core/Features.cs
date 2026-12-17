using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Core;

// ============================================================================
// СТРИМИНГ: пока идёт трансляция или запись, островок и панель не попадают в кадр,
// а текст уведомлений и буфер обмена скрыты
// ============================================================================
public static class StreamMode
{
    public static bool Active { get; private set; }
    public static string App { get; private set; } = "";

    static readonly (string proc, string name)[] Apps =
    {
        ("obs64", "OBS"), ("obs32", "OBS"), ("obs", "OBS"), ("Streamlabs OBS", "Streamlabs"), ("Streamlabs Desktop", "Streamlabs"),
        ("XSplit.Core", "XSplit"), ("XSplitBroadcaster", "XSplit"), ("PRISMLiveStudio", "PRISM"), ("TwitchStudio", "Twitch Studio"),
        ("Meld Studio", "Meld"), ("vMix64", "vMix"), ("NVIDIA Share", "NVIDIA ShadowPlay"),
    };

    static string Running()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var p in Process.GetProcesses()) { names.Add(p.ProcessName); p.Dispose(); } } catch { }
        foreach (var (proc, name) in Apps) if (names.Contains(proc)) return name;
        return null;
    }

    public static void Poll()
    {
        int mode = Store.S.StreamMode;
        string app = mode == 2 ? "вручную" : mode == 1 ? Running() : null;
        bool on = app != null;
        if (on != Active)
        {
            Active = on; App = app ?? "";
            Log.Write(on ? $"стрим: режим включён ({App})" : "стрим: режим выключен");
            if (on) AppHost.Island?.ShowPeek("", L.T("Режим стрима"), Store.S.StreamHideIsland ? L.T("Островок не попадёт в запись и трансляцию") : App, new SKColor(255, 69, 58), -1, null, 3000);
        }
        Apply();
    }

    public static void Apply()
    {
        bool hide = Active && Store.S.StreamHideIsland;
        try { AppHost.Island?.ExcludeFromCapture(hide); } catch { }
        try { AppHost.Dock?.ExcludeFromCapture(hide); } catch { }
    }
}

// ============================================================================
// ИИ-АГЕНТЫ: Claude Code, Codex, Gemini CLI в терминалах и приложения Claude, ChatGPT.
// Агент «работает», пока заголовок его окна крутит спиннер; когда перестал — коротко сообщаем.
// ============================================================================
public sealed class AgentMonitor
{
    public sealed class Agent
    {
        public IntPtr Hwnd;
        public string Name = "", Title = "", Exe = "";
        public bool Cli;                    // в терминале (может «работать»), иначе — приложение
        public bool Working;
        public DateTime WorkStart, LastChange, Seen;
        internal string lastTitle = "";
        internal readonly Queue<DateTime> changes = new();
    }

    public readonly List<Agent> List = new();
    public bool AnyWorking => List.Any(a => a.Working);
    public Agent Busy => List.Where(a => a.Working).OrderBy(a => a.WorkStart).FirstOrDefault();
    public event Action<Agent, TimeSpan> Finished;

    static readonly HashSet<string> Terminals = new(StringComparer.OrdinalIgnoreCase)
    { "WindowsTerminal", "cmd", "powershell", "pwsh", "conhost", "OpenConsole", "wezterm-gui", "alacritty", "Code", "Cursor", "Windsurf", "Hyper", "Tabby", "mintty", "kitty", "WaveTerm", "Warp", "idea64", "rider64", "pycharm64", "webstorm64" };

    static readonly (string exe, string name)[] Desktop =
    { ("claude", "Claude"), ("ChatGPT", "ChatGPT"), ("Perplexity", "Perplexity"), ("Grok", "Grok"), ("DeepSeek", "DeepSeek") };

    const string Spinners = "✳✶✻✽✢·⠂⠐⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏◐◓◑◒";

    readonly Dictionary<uint, string> names = new();
    DateTime namesAt;

    string NameOf(uint pid)
    {
        if ((DateTime.Now - namesAt).TotalSeconds > 30) { names.Clear(); namesAt = DateTime.Now; }
        if (names.TryGetValue(pid, out var n)) return n;
        try { using var p = Process.GetProcessById((int)pid); n = p.ProcessName; } catch { n = ""; }
        names[pid] = n;
        return n;
    }

    static string CliName(string title)
    {
        string t = title.ToLowerInvariant();
        if (t.Contains("claude")) return "Claude Code";
        if (t.Contains("codex")) return "Codex";
        if (t.Contains("gemini")) return "Gemini CLI";
        if (t.Contains("aider")) return "Aider";
        if (t.Contains("opencode")) return "OpenCode";
        if (t.Contains("copilot")) return "Copilot CLI";
        if (t.Contains("qwen")) return "Qwen Code";
        string tt = title.TrimStart();
        if (tt.Length > 0 && "✳✶✻✽✢".IndexOf(tt[0]) >= 0) return "Claude Code";
        return null;
    }

    public static string Clean(string title)
    {
        var t = title.TrimStart();
        while (t.Length > 0 && (Spinners.IndexOf(t[0]) >= 0 || t[0] == ' ')) t = t[1..];
        return t.Replace(" - Windows Terminal", "").Trim();
    }

    public void Poll()
    {
        if (!Store.S.Agents) { if (List.Count > 0) List.Clear(); return; }
        var now = DateTime.Now;
        var seen = new HashSet<IntPtr>();
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            string title = Native.TitleOf(h);
            if (title.Length == 0) return true;
            Native.GetWindowThreadProcessId(h, out uint pid);
            string exe = NameOf(pid);
            if (exe.Length == 0) return true;
            string name = null; bool cli = false;
            if (Terminals.Contains(exe)) { name = CliName(title); cli = true; }
            else foreach (var (e, n) in Desktop) if (exe.Equals(e, StringComparison.OrdinalIgnoreCase)) { name = n; break; }
            if (name == null) return true;
            seen.Add(h);
            var a = List.FirstOrDefault(x => x.Hwnd == h);
            if (a == null) { a = new Agent { Hwnd = h, Name = name, Exe = exe, Cli = cli, lastTitle = title, Title = title, LastChange = now }; List.Add(a); }
            a.Seen = now; a.Title = title;
            if (cli && name != a.Name) a.Name = name;
            if (title != a.lastTitle) { a.lastTitle = title; a.LastChange = now; a.changes.Enqueue(now); }
            while (a.changes.Count > 0 && (now - a.changes.Peek()).TotalSeconds > 4) a.changes.Dequeue();
            if (cli)
            {
                bool spin = title.TrimStart().Length > 0 && Spinners.IndexOf(title.TrimStart()[0]) >= 0;
                bool working = a.changes.Count >= 2 || (spin && (now - a.LastChange).TotalSeconds < 3);
                if (working && !a.Working) { a.Working = true; a.WorkStart = now; }
                else if (!working && a.Working && (now - a.LastChange).TotalSeconds > 4)
                {
                    a.Working = false;
                    var dur = a.LastChange - a.WorkStart;
                    if (dur.TotalSeconds >= 8) Finished?.Invoke(a, dur);
                }
            }
            return true;
        }, IntPtr.Zero);
        List.RemoveAll(a => !seen.Contains(a.Hwnd));
    }
}

// ============================================================================
// ТЕЛЕФОН: веб-пульт по Wi-Fi. Открываете ссылку (или QR) на телефоне в той же сети —
// музыка, громкость, микрофон, буфер обмена, блокировка. Доступ — только по секретному коду в ссылке.
// ============================================================================
public sealed class PhoneServer
{
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);

    TcpListener listener;
    CancellationTokenSource cts;
    int port;
    public string Status { get; private set; } = "";

    public void Apply()
    {
        var s = Store.S;
        if (!s.PhoneOn) { Stop(); Status = ""; return; }
        if (string.IsNullOrEmpty(s.PhoneToken)) { s.PhoneToken = NewToken(); Store.SaveSoon(); }
        if (listener != null && port == s.PhonePort) return;
        Stop();
        try
        {
            port = s.PhonePort;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            cts = new CancellationTokenSource();
            _ = AcceptLoop(listener, cts.Token);
            Status = "Работает на порту " + port;
            Log.Write("телефон: пульт запущен, порт " + port);
        }
        catch (Exception ex) { listener = null; Status = "Порт " + s.PhonePort + " занят: " + ex.Message; Log.Write("телефон: " + Status); }
    }

    public void Stop()
    {
        try { cts?.Cancel(); listener?.Stop(); } catch { }
        listener = null; cts = null;
    }

    public static string NewToken()
    {
        const string abc = "abcdefghjkmnpqrstuvwxyz23456789";
        var b = new byte[10];
        System.Security.Cryptography.RandomNumberGenerator.Fill(b);
        var sb = new StringBuilder();
        foreach (var x in b) sb.Append(abc[x % abc.Length]);
        return sb.ToString();
    }

    async Task AcceptLoop(TcpListener l, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await l.AcceptTcpClientAsync(ct); } catch { break; }
            _ = Task.Run(() => Handle(c));
        }
    }

    async Task Handle(TcpClient client)
    {
        using var _ = client;
        try
        {
            // пульт — только для домашней сети: чужие адреса из интернета не обслуживаем
            var ip = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (ip == null || !IsLocal(ip)) return;
            if (Blocked(ip)) return;
            client.ReceiveTimeout = 5000; client.SendTimeout = 5000;
            var ns = client.GetStream();
            var buf = new byte[16384];
            int len = 0, headEnd = -1;
            while (headEnd < 0 && len < buf.Length)
            {
                int n = await ns.ReadAsync(buf.AsMemory(len, buf.Length - len));
                if (n <= 0) return;
                len += n;
                headEnd = IndexOf(buf, len, "\r\n\r\n");
            }
            if (headEnd < 0) return;
            string head = Encoding.ASCII.GetString(buf, 0, headEnd);
            var lines = head.Split("\r\n");
            var first = lines[0].Split(' ');
            if (first.Length < 2) return;
            string method = first[0], target = first[1];
            int clen = 0;
            foreach (var h in lines.Skip(1))
                if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(h[15..].Trim(), out clen);
            clen = Math.Min(clen, 200_000);
            var body = new byte[clen];
            int have = Math.Min(clen, len - headEnd - 4);
            if (have > 0) Array.Copy(buf, headEnd + 4, body, 0, have);
            while (have < clen) { int n = await ns.ReadAsync(body.AsMemory(have, clen - have)); if (n <= 0) break; have += n; }

            string path = target, query = "";
            int qi = target.IndexOf('?');
            if (qi >= 0) { path = target[..qi]; query = target[(qi + 1)..]; }
            var q = ParseQuery(query);
            q.TryGetValue("k", out var key);
            if (string.IsNullOrEmpty(key) || !SameToken(key, Store.S.PhoneToken))
            {
                Failed(ip);
                await Send(ns, 403, "text/html; charset=utf-8", Encoding.UTF8.GetBytes("<meta name=viewport content='width=device-width'><body style='font:16px system-ui;background:#111;color:#eee;padding:24px'>" + WebUtility.HtmlEncode(L.T("Откройте ссылку из Floe Studio → «Телефон» — в ней есть код доступа.")) + "</body>"));
                return;
            }
            switch (path)
            {
                case "/": await Send(ns, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page())); break;
                case "/api/state": await Send(ns, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(await OnUi(StateJson))); break;
                case "/api/cover":
                    var png = await OnUi(CoverPng);
                    if (png == null) await Send(ns, 404, "text/plain", Array.Empty<byte>());
                    else await Send(ns, 200, "image/png", png);
                    break;
                case "/api/cmd":
                    q.TryGetValue("c", out var cmd); q.TryGetValue("v", out var v); q.TryGetValue("w", out var w);
                    string text = method == "POST" ? Encoding.UTF8.GetString(body) : "";
                    string res;
                    if (cmd == "like" || cmd == "dislike")
                    {
                        // UI Automation — в фоновом потоке, чтобы островок не подвисал
                        res = await Task.Run(() => PlayerLikes.Rate(cmd == "like"));
                        string shown = L.T(res);
                        await OnUi(() => { AppHost.Island.ShowPeek(cmd == "like" ? "\uEB52" : "\uE8D8", L.T("Яндекс Музыка"), shown, cmd == "like" ? new SKColor(255, 80, 100) : Themes.Accent, -1, null, 2200); return 0; });
                        res = shown;
                    }
                    else res = await OnUi(() => Command(cmd ?? "", v ?? "", w ?? "", text));
                    await Send(ns, 200, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(res ?? "ok"));
                    break;
                case "/api/stream":
                {
                    int.TryParse(q.GetValueOrDefault("fps", "10"), out int fps);
                    int.TryParse(q.GetValueOrDefault("w", "1280"), out int sw);
                    int.TryParse(q.GetValueOrDefault("q", "60"), out int qq);
                    var mon = AppHost.Island?.Monitor ?? Monitors.Pick(-1);
                    client.SendTimeout = 15000;
                    await ScreenStream.Serve(ns, mon.Bounds, fps, sw, qq);
                    break;
                }
                case "/api/screen":
                    var jpg = await OnUi(ScreenJpeg);
                    if (jpg == null) await Send(ns, 404, "text/plain", Array.Empty<byte>());
                    else await Send(ns, 200, "image/jpeg", jpg);
                    break;
                default: await Send(ns, 404, "text/plain", Array.Empty<byte>()); break;
            }
        }
        catch { }
    }

    /// <summary>Локальная сеть: 10.x, 172.16–31.x, 192.168.x, 169.254.x, свой компьютер, IPv6 fe80::/fc00::.</summary>
    static bool IsLocal(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (ip.GetAddressBytes()[0] & 0xFE) == 0xFC;
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
    }

    // неверный код 10 раз — адрес отдыхает 10 минут (от подбора)
    static readonly Dictionary<string, (int n, DateTime until)> fails = new();
    static bool Blocked(IPAddress ip)
    {
        lock (fails) return fails.TryGetValue(ip.ToString(), out var f) && f.n >= 10 && DateTime.UtcNow < f.until;
    }
    static void Failed(IPAddress ip)
    {
        lock (fails)
        {
            string k = ip.ToString();
            var f = fails.TryGetValue(k, out var v) && DateTime.UtcNow < v.until ? v : (0, DateTime.UtcNow.AddMinutes(10));
            fails[k] = (f.Item1 + 1, f.Item2);
            if (fails.Count > 500) fails.Clear();
        }
    }
    static bool SameToken(string a, string b) =>
        b != null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    static int IndexOf(byte[] b, int len, string s)
    {
        for (int i = 0; i + s.Length <= len; i++)
        {
            bool ok = true;
            for (int j = 0; j < s.Length && ok; j++) ok = b[i + j] == s[j];
            if (ok) return i;
        }
        return -1;
    }

    static Dictionary<string, string> ParseQuery(string q)
    {
        var d = new Dictionary<string, string>();
        foreach (var part in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int e = part.IndexOf('=');
            string k = e < 0 ? part : part[..e], v = e < 0 ? "" : part[(e + 1)..];
            d[Uri.UnescapeDataString(k)] = Uri.UnescapeDataString(v.Replace('+', ' '));
        }
        return d;
    }

    static async Task Send(NetworkStream ns, int code, string type, byte[] data)
    {
        string status = code switch { 200 => "OK", 403 => "Forbidden", _ => "Not Found" };
        var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {status}\r\nContent-Type: {type}\r\nContent-Length: {data.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        await ns.WriteAsync(head);
        if (data.Length > 0) await ns.WriteAsync(data);
    }

    static Task<T> OnUi<T>(Func<T> f)
    {
        var tcs = new TaskCompletionSource<T>();
        if (AppHost.Dq == null || !AppHost.Dq.TryEnqueue(() => { try { tcs.SetResult(f()); } catch (Exception ex) { tcs.SetException(ex); } }))
            tcs.SetResult(default);
        return tcs.Task;
    }

    static string J(string s) => System.Text.Json.JsonSerializer.Serialize(s ?? "");

    static string StateJson()
    {
        var m = AppHost.Media; var a = AppHost.Audio; var c = AppHost.Calls;
        double pos = m.Position.TotalSeconds;
        if (m.Playing) pos += (DateTimeOffset.Now - m.PositionStamp).TotalSeconds;
        pos = Math.Clamp(pos, 0, Math.Max(0, m.Duration.TotalSeconds));
        var sb = new StringBuilder("{");
        sb.Append($"\"title\":{J(m.Title)},\"artist\":{J(m.Artist)},\"app\":{J(MediaService.PrettyApp(m.SourceId))},\"playing\":{(m.Playing ? "true" : "false")},");
        sb.Append($"\"has\":{(m.HasSession ? "true" : "false")},\"pos\":{pos.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},\"dur\":{m.Duration.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},\"cover\":{m.CoverVersion},");
        sb.Append($"\"vol\":{(int)Math.Round((a?.Volume ?? 0) * 100)},\"muted\":{((a?.Muted ?? false) ? "true" : "false")},\"mic\":{(AppHost.MicMuted ? "true" : "false")},");
        sb.Append($"\"call\":{(c.Active ? "true" : "false")},\"callApp\":{J(c.App)},\"callSec\":{(c.Active ? (int)(DateTime.Now - c.Since).TotalSeconds : 0)},");
        sb.Append($"\"pc\":{J(Environment.MachineName)},\"power\":{(Store.S.PhoneAllowPower ? "true" : "false")},");
        sb.Append($"\"shuffle\":{(m.Shuffle ? "true" : "false")},\"repeat\":{(int)m.Repeat},\"ym\":{(PlayerLikes.Current != PlayerLikes.Player.None ? "true" : "false")},");
        var st = AppHost.Stats; var bat = QuickSettings.Battery();
        sb.Append($"\"cpu\":{st?.Cpu ?? 0},\"ram\":{st?.Ram ?? 0},\"bat\":{(bat.present ? bat.percent : -1)},\"chg\":{(bat.charging ? "true" : "false")},");
        sb.Append("\"outs\":[");
        if (a != null)
        {
            bool first = true;
            foreach (var d in a.Outputs.Take(8)) { if (!first) sb.Append(','); first = false; sb.Append($"{{\"id\":{J(d.Id)},\"name\":{J(d.Name)},\"on\":{(d.Id == a.DefaultOutId ? "true" : "false")}}}"); }
        }
        sb.Append(']');
        sb.Append('}');
        return sb.ToString();
    }

    static byte[] CoverPng()
    {
        var b = AppHost.Media.Cover;
        if (b == null || b.Handle == IntPtr.Zero) return null;
        using var img = SKImage.FromBitmap(b);
        using var data = img.Encode(SKEncodedImageFormat.Png, 90);
        return data?.ToArray();
    }

    static byte[] ScreenJpeg()
    {
        var mon = AppHost.Island?.Monitor ?? Monitors.Pick(-1);
        var b = mon.Bounds;
        using var shot = ScreenGrab.Grab(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);
        if (shot == null) return null;
        int w = Math.Min(1280, shot.Width), h = (int)Math.Round(shot.Height * (w / (double)shot.Width));
        using var small = shot.Resize(new SKImageInfo(w, h), SKFilterQuality.Medium);
        using var img = SKImage.FromBitmap(small ?? shot);
        using var data = img.Encode(SKEncodedImageFormat.Jpeg, 72);
        return data?.ToArray();
    }

    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);

    static void Run(string file, string args)
    {
        try { Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Log.Write(ex); }
    }

    string Command(string c, string v, string w, string text)
    {
        var m = AppHost.Media; var a = AppHost.Audio;
        int.TryParse(v, out int iv); int.TryParse(w, out int iw);
        bool power = Store.S.PhoneAllowPower;
        switch (c)
        {
            // музыка
            case "play": m.PlayPause(); break;
            case "next": m.Next(); break;
            case "prev": m.Prev(); break;
            case "seek": if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sec)) m.Seek(TimeSpan.FromSeconds(Math.Max(0, sec))); break;
            case "shuffle": m.ToggleShuffle(); break;
            case "repeat": m.CycleRepeat(); break;
            // звук
            case "vol": if (a != null) { a.Volume = Math.Clamp(iv, 0, 100) / 100f; AppHost.VolumeTouchedByUs = Environment.TickCount64; } break;
            case "mute": if (a != null) a.Muted = !a.Muted; break;
            case "out": if (a != null && v.Length > 0) a.SetDefaultOutput(v); break;
            case "mic": AppHost.ToggleMic(); break;
            case "bright":
            {
                var mon = AppHost.Island?.Monitor?.Handle ?? IntPtr.Zero;
                int val = Math.Clamp(iv, 0, 100);
                Task.Run(() => AppHost.Quick.SetBrightness(mon, val));
                break;
            }
            // мышь и клавиатура
            case "move": RemoteInput.Move(iv, iw); break;
            case "click": RemoteInput.Click(false); break;
            case "rclick": RemoteInput.Click(true); break;
            case "scroll": RemoteInput.Scroll(iv); break;
            case "key": if (!RemoteInput.Press(v)) return "unknown key"; break;
            case "type": if (text.Length > 0) RemoteInput.Type(text); break;
            // касание по трансляции экрана: v, w — координаты от 0 до 10000
            case "tap": ScreenStream.TapAt((AppHost.Island?.Monitor ?? Monitors.Pick(-1)).Bounds, iv / 10000.0, iw / 10000.0, false); break;
            case "rtap": ScreenStream.TapAt((AppHost.Island?.Monitor ?? Monitors.Pick(-1)).Bounds, iv / 10000.0, iw / 10000.0, true); break;
            case "point": ScreenStream.PointAt((AppHost.Island?.Monitor ?? Monitors.Pick(-1)).Bounds, iv / 10000.0, iw / 10000.0); break;
            // буфер, ссылки
            case "clip":
                if (text.Length > 0)
                {
                    ClipboardIO.WriteText(AppHost.Island.Hwnd, text);
                    AppHost.Island.ShowPeek("\uE8EA", L.T("Текст с телефона"), text.Length > 60 ? text[..60] + "…" : text, Themes.Accent, -1, null, 2600);
                }
                break;
            case "getclip": return ClipboardIO.ReadText() ?? "";
            case "url":
            {
                string u = text.Trim();
                if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    u = u.Contains('.') && !u.Contains(' ') ? "https://" + u : "https://www.google.com/search?q=" + Uri.EscapeDataString(u);
                try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception ex) { return ex.Message; }
                AppHost.Island.ShowPeek("\uE774", L.T("Открыто с телефона"), u, Themes.Accent, -1, null, 2600);
                break;
            }
            // компьютер
            case "find": AppHost.Island.ShowPeek("\uE8EA", L.T("Вас ищут с телефона"), Environment.MachineName, Themes.Accent, -1, null, 4000); break;
            case "lock": if (power) LockWorkStation(); break;
            case "screenoff": if (power) SendMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2)); break;
            case "sleep": if (power) Task.Run(() => SetSuspendState(false, false, false)); break;
            case "shutdown": if (power) Run("shutdown.exe", "/s /t 30 /c \"Floe: выключение с телефона\""); break;
            case "restart": if (power) Run("shutdown.exe", "/r /t 30 /c \"Floe: перезагрузка с телефона\""); break;
            case "cancel": Run("shutdown.exe", "/a"); break;
        }
        return "ok";
    }

    // ---------- страница пульта ----------
    // [[текст]] — подпись в HTML, {{текст}} — строка для JavaScript; обе переводятся на язык интерфейса
    static string Page()
    {
        string html = PageHtml.Replace("%LANG%", L.Lang);
        html = System.Text.RegularExpressions.Regex.Replace(html, @"\{\{(.+?)\}\}", m => System.Text.Json.JsonSerializer.Serialize(L.T(m.Groups[1].Value)));
        html = System.Text.RegularExpressions.Regex.Replace(html, @"\[\[(.+?)\]\]", m => WebUtility.HtmlEncode(L.T(m.Groups[1].Value)));
        return html;
    }

    const string PageHtml = """
<!DOCTYPE html><html lang="%LANG%"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no">
<meta name="theme-color" content="#0b0b0d"><meta name="apple-mobile-web-app-capable" content="yes"><title>Floe</title>
<style>
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent;-webkit-user-select:none;user-select:none}
body{margin:0;background:#0b0b0d;color:#f2f2f4;font:15px -apple-system,system-ui,Segoe UI,Roboto,sans-serif;padding:14px 14px 96px;max-width:560px;margin:auto}
h1{font-size:12px;font-weight:600;color:#8a8a93;letter-spacing:.08em;text-transform:uppercase;margin:4px 4px 12px;display:flex;justify-content:space-between}
.card{background:#17171b;border:1px solid #232329;border-radius:22px;padding:16px;margin-bottom:12px}
.now{display:flex;gap:14px;align-items:center}
#cov{width:88px;height:88px;border-radius:16px;background:#26262c center/cover;flex:none}
#tt{font-weight:650;font-size:17px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#ar{color:#9a9aa3;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#src{color:#6c6c75;font-size:12px;margin-top:6px}
.tm{display:flex;justify-content:space-between;color:#7a7a83;font-size:12px}
.ctl{display:flex;justify-content:space-between;align-items:center;margin-top:8px}
button{font:inherit;color:inherit;background:#232329;border:0;border-radius:16px;padding:12px;cursor:pointer}
button:active{transform:scale(.95);background:#2e2e35}
.ctl button{width:54px;height:54px;border-radius:27px;font-size:20px}
.ctl .pp{width:72px;height:72px;border-radius:36px;background:#f2f2f4;color:#0b0b0d;font-size:26px}
.ctl .sm{width:44px;height:44px;font-size:16px;background:transparent;color:#8a8a93}.ctl .sm.on{color:#fff;background:#2a2a31}
.row{display:flex;align-items:center;gap:12px}
input[type=range]{flex:1;accent-color:#fff;height:30px;width:100%}
.grid{display:grid;grid-template-columns:1fr 1fr;gap:10px}.g3{grid-template-columns:1fr 1fr 1fr}
.grid button{display:flex;gap:8px;align-items:center;justify-content:center;min-height:52px}
.on{background:#3a1416!important;color:#ff6b6b}
.lk{background:#3a1620!important;color:#ff6b86}
textarea,input[type=text]{width:100%;background:#0f0f12;color:#eee;border:1px solid #2a2a30;border-radius:14px;padding:12px;font:inherit;-webkit-user-select:text;user-select:text}
textarea{min-height:70px;resize:vertical}
.lbl{color:#8a8a93;font-size:12px;margin:0 2px 10px;display:flex;justify-content:space-between}
#call{display:none;background:#10261a;border-color:#1d4a30;color:#7be0a0}
.dot{width:8px;height:8px;border-radius:4px;background:#30d158;display:inline-block;margin-right:8px}
#off{display:none;text-align:center;color:#ff8a80}
.chips{display:flex;flex-wrap:wrap;gap:8px}.chips button{padding:9px 14px;border-radius:12px;font-size:13px}.chips .sel{background:#f2f2f4;color:#0b0b0d}
#pad{height:300px;border-radius:22px;background:#121216;border:1px solid #26262c;touch-action:none;display:flex;align-items:center;justify-content:center;color:#4a4a52;font-size:13px;text-align:center;padding:20px}
.tab{display:none}.tab.show{display:block}
nav{position:fixed;left:0;right:0;bottom:0;background:rgba(14,14,17,.92);backdrop-filter:blur(14px);-webkit-backdrop-filter:blur(14px);border-top:1px solid #232329;display:flex;justify-content:center;padding:8px 8px calc(8px + env(safe-area-inset-bottom))}
nav button{flex:1;max-width:180px;background:transparent;color:#7a7a83;font-size:12px;display:flex;flex-direction:column;align-items:center;gap:2px;padding:8px}
nav button b{font-size:20px;font-weight:400}nav button.sel{color:#fff}
#shot{width:100%;border-radius:14px;margin-top:10px;display:none}
.stat{display:flex;gap:10px}.stat div{flex:1;background:#0f0f12;border-radius:14px;padding:10px;text-align:center}.stat b{display:block;font-size:20px}.stat span{color:#7a7a83;font-size:11px}
#toast{position:fixed;left:50%;bottom:92px;transform:translateX(-50%);background:#f2f2f4;color:#0b0b0d;padding:10px 16px;border-radius:14px;font-size:13px;opacity:0;transition:opacity .25s;pointer-events:none;max-width:90%;text-align:center}
</style></head><body>
<h1><span>Floe · <b id="pc"></b></span><span id="st"></span></h1>
<div id="off" class="card">[[Нет связи с компьютером — проверьте, что Floe запущен и телефон в той же сети Wi-Fi.]]</div>
<div id="call" class="card"><span class="dot"></span><b id="ca"></b> · <span id="cs"></span></div>

<div class="tab show" id="t0">
 <div class="card">
  <div class="now"><div id="cov"></div><div style="min-width:0;flex:1"><div id="tt">—</div><div id="ar"></div><div id="src"></div></div></div>
  <input id="seek" type="range" min="0" max="100" value="0" style="margin-top:12px" oninput="seeking=true" onchange="doSeek(this.value)">
  <div class="tm"><span id="p0">0:00</span><span id="p1">0:00</span></div>
  <div class="ctl"><button class="sm" id="shf" onclick="cmd('shuffle')">&#x1F500;</button><button onclick="cmd('prev')">&#x23EE;</button><button class="pp" id="pp" onclick="cmd('play')">&#x25B6;</button><button onclick="cmd('next')">&#x23ED;</button><button class="sm" id="rep" onclick="cmd('repeat')">&#x1F501;</button></div>
 </div>
 <div class="card grid" id="ymc">
  <button onclick="rate('dislike')">&#x1F44E; <span>[[Не нравится]]</span></button>
  <button id="lkb" onclick="rate('like')">&#x2665; <span>[[Нравится]]</span></button>
 </div>
 <div class="card">
  <div class="lbl"><span>[[Громкость]]</span><b id="vv"></b></div>
  <div class="row"><button id="mu" onclick="cmd('mute')" style="width:52px">&#x1F50A;</button><input id="vol" type="range" min="0" max="100" oninput="vol(this.value)"></div>
 </div>
 <div class="card"><div class="lbl"><span>[[Вывод звука]]</span></div><div class="chips" id="outs"></div></div>
 <div class="card grid"><button id="mic" onclick="cmd('mic')">&#x1F399; <span>[[Микрофон]]</span></button><button onclick="cmd('find')">&#x1F4E3; <span>[[Найти ПК]]</span></button></div>
</div>

<div class="tab" id="t1">
 <div id="pad">[[Водите пальцем — курсор. Касание — щелчок, двумя пальцами — правая кнопка и прокрутка.]]</div>
 <div class="grid" style="margin:10px 0 12px"><button onclick="cmd('click')">[[Левая кнопка]]</button><button onclick="cmd('rclick')">[[Правая кнопка]]</button></div>
 <div class="card">
  <div class="lbl"><span>[[Презентация]]</span></div>
  <div class="grid g3"><button onclick="key('left')" style="font-size:22px">&#x2190;</button><button onclick="key('f5')">[[Начать]]</button><button onclick="key('right')" style="font-size:22px">&#x2192;</button>
  <button onclick="key('shiftf5')">[[С текущего]]</button><button onclick="key('b')">[[Чёрный экран]]</button><button onclick="key('esc')">[[Выйти]]</button></div>
 </div>
 <div class="card">
  <div class="lbl"><span>[[Клавиатура]]</span></div>
  <div class="row"><input type="text" id="kt" placeholder="[[Текст для ввода…]]"><button onclick="typeText()">[[Ввести]]</button></div>
  <div class="grid g3" style="margin-top:10px"><button onclick="key('enter')">Enter</button><button onclick="key('backspace')">&#x232B;</button><button onclick="key('esc')">Esc</button>
  <button onclick="key('tab')">Tab</button><button onclick="key('space')">[[Пробел]]</button><button onclick="key('alttab')">Alt+Tab</button>
  <button onclick="key('up')">&#x2191;</button><button onclick="key('down')">&#x2193;</button><button onclick="key('f11')">F11</button></div>
 </div>
</div>

<div class="tab" id="t3">
 <div id="lv" style="position:relative;background:#000;border-radius:16px;overflow:hidden;touch-action:none">
  <img id="live" alt="" style="width:100%;display:block;min-height:180px;visibility:hidden">
  <div id="lvhint" style="position:absolute;inset:0;display:flex;align-items:center;justify-content:center;color:#6a6a72;font-size:13px">[[Подключаюсь к экрану…]]</div>
 </div>
 <div class="card" style="margin-top:12px">
  <div class="lbl"><span>[[Качество]]</span></div>
  <div class="chips" id="qs"><button data-q="0">[[Экономно]]</button><button data-q="1" class="sel">[[Обычно]]</button><button data-q="2">[[Плавно]]</button><button data-q="3">[[Чётко]]</button></div>
 </div>
 <div class="card grid">
  <button id="tch" onclick="touchMode=!touchMode;this.classList.toggle('lk',touchMode);toast(touchMode?{{Касание по картинке — щелчок, удержание — правая кнопка}}:{{Управление касанием выключено}})">&#x1F446; <span>[[Управлять касанием]]</span></button>
  <button onclick="full()">&#x26F6; <span>[[На весь экран]]</span></button>
 </div>
 <div class="lbl" style="margin:0 6px">[[Показывается монитор, на котором островок. Чем выше качество, тем больше нужен Wi-Fi.]]</div>
</div>

<div class="tab" id="t2">
 <div class="card"><div class="stat"><div><b id="cpu">—</b><span>CPU</span></div><div><b id="ram">—</b><span>RAM</span></div><div id="batw"><b id="bat">—</b><span>[[Батарея]]</span></div></div></div>
 <div class="card"><div class="lbl"><span>[[Яркость]]</span><b id="bv"></b></div><input id="bright" type="range" min="0" max="100" value="70" oninput="bright(this.value)"></div>
 <div class="card"><div class="lbl"><span>[[Экран компьютера]]</span></div><button style="width:100%" onclick="shot()">&#x1F4F8; [[Посмотреть, что на экране]]</button><img id="shot"></div>
 <div class="card">
  <div class="lbl"><span>[[Открыть на компьютере]]</span></div>
  <div class="row"><input type="text" id="url" placeholder="[[Ссылка или запрос]]"><button onclick="openUrl()">[[Открыть]]</button></div>
 </div>
 <div class="card">
  <div class="lbl"><span>[[Буфер обмена]]</span></div>
  <textarea id="tx" placeholder="[[Текст для компьютера…]]"></textarea>
  <div class="grid" style="margin-top:10px"><button onclick="sendClip()">[[На компьютер]]</button><button onclick="getClip()">[[С компьютера]]</button></div>
 </div>
 <div class="card grid pw">
  <button onclick="cmd('lock')">&#x1F512; <span>[[Заблокировать]]</span></button>
  <button onclick="cmd('screenoff')">&#x1F311; <span>[[Выключить экран]]</span></button>
  <button onclick="ask('sleep',{{Отправить компьютер в сон?}})">&#x1F4A4; <span>[[Сон]]</span></button>
  <button onclick="ask('restart',{{Перезагрузить компьютер через 30 секунд?}})">&#x1F504; <span>[[Перезагрузка]]</span></button>
  <button onclick="ask('shutdown',{{Выключить компьютер через 30 секунд?}})">&#x23FB; <span>[[Выключить]]</span></button>
  <button onclick="cmd('cancel');toast({{Выключение отменено}})">&#x270B; <span>[[Отменить выключение]]</span></button>
 </div>
</div>

<nav><button class="sel" onclick="tab(0)"><b>&#x266B;</b>[[Музыка]]</button><button onclick="tab(1)"><b>&#x1F5B1;</b>[[Пульт]]</button><button onclick="tab(3)"><b>&#x1F4FA;</b>[[Экран]]</button><button onclick="tab(2)"><b>&#x1F4BB;</b>[[Компьютер]]</button></nav>
<div id="toast"></div>
<script>
const K=new URLSearchParams(location.search).get('k');let S=null,cv=-1,vt=0,bt=0,last=Date.now(),seeking=false;
const $=i=>document.getElementById(i);
const f=s=>{s=Math.max(0,Math.floor(s));return Math.floor(s/60)+':'+String(s%60).padStart(2,'0')};
function q(c,v,w){return '/api/cmd?k='+K+'&c='+c+(v!=null?'&v='+encodeURIComponent(v):'')+(w!=null?'&w='+w:'')}
async function cmd(c,v,body,w){try{const r=await fetch(q(c,v,w),{method:body!=null?'POST':'GET',body});setTimeout(poll,150);return await r.text()}catch(e){}}
function toast(t){const e=$('toast');e.textContent=t;e.style.opacity=1;clearTimeout(e._t);e._t=setTimeout(()=>e.style.opacity=0,2200)}
const NAV=[0,1,3,2];
function tab(i){document.querySelectorAll('.tab').forEach(t=>t.classList.toggle('show',t.id=='t'+i));document.querySelectorAll('nav button').forEach((b,j)=>b.classList.toggle('sel',NAV[j]==i));try{localStorage.setItem('floeTab',i)}catch(e){}live(i==3)}
// трансляция экрана
const QS=[ [5,960,50],[10,1280,60],[15,1280,60],[8,1920,75] ];let qi=1,touchMode=false,living=false;
function live(on){const im=$('live');living=on&&!document.hidden;if(living){const c=QS[qi];$('lvhint').style.display='flex';im.style.visibility='hidden';im.onload=()=>{$('lvhint').style.display='none';im.style.visibility='visible'};im.src='/api/stream?k='+K+'&fps='+c[0]+'&w='+c[1]+'&q='+c[2]+'&t='+Date.now()}else{im.style.visibility='hidden';im.removeAttribute('src')}}
document.addEventListener('visibilitychange',()=>{const t=document.querySelector('.tab.show');live(t&&t.id=='t3')});
function full(){const e=$('lv');(e.requestFullscreen||e.webkitRequestFullscreen||function(){}).call(e);try{screen.orientation.lock('landscape')}catch(x){}}
document.querySelectorAll('#qs button').forEach(b=>b.onclick=()=>{qi=+b.dataset.q;document.querySelectorAll('#qs button').forEach(x=>x.classList.toggle('sel',x==b));live(true)});
(function(){const lv=$('lv');let t0=0,lt=null,moved=false,sx=0,sy=0,last=0;
 const pos=t=>{const r=$('live').getBoundingClientRect();return[Math.round(10000*(t.clientX-r.left)/r.width),Math.round(10000*(t.clientY-r.top)/r.height)]};
 lv.addEventListener('touchstart',e=>{if(!touchMode)return;e.preventDefault();const t=e.touches[0];sx=t.clientX;sy=t.clientY;moved=false;t0=Date.now();
  lt=setTimeout(()=>{const p=pos(t);cmd('rtap',p[0],null,p[1]);lt=null;moved=true;toast({{Правая кнопка}})},600)},{passive:false});
 lv.addEventListener('touchmove',e=>{if(!touchMode)return;e.preventDefault();const t=e.touches[0];if(Math.abs(t.clientX-sx)+Math.abs(t.clientY-sy)>8){moved=true;if(lt){clearTimeout(lt);lt=null}}
  if(moved&&Date.now()-last>60){last=Date.now();const p=pos(t);fetch(q('point',p[0],p[1]))}},{passive:false});
 lv.addEventListener('touchend',e=>{if(!touchMode)return;e.preventDefault();if(lt){clearTimeout(lt);lt=null;if(!moved){const p=pos(e.changedTouches[0]);cmd('tap',p[0],null,p[1])}}},{passive:false});})();
function vol(v){$('vv').textContent=v+'%';clearTimeout(vt);vt=setTimeout(()=>cmd('vol',v),120)}
function bright(v){$('bv').textContent=v+'%';clearTimeout(bt);bt=setTimeout(()=>cmd('bright',v),200)}
function doSeek(p){seeking=false;if(S&&S.dur>0)cmd('seek',(S.dur*p/100).toFixed(1))}
async function rate(c){const r=await cmd(c);if(r)toast(r)}
function key(k){cmd('key',k)}
async function typeText(){const t=$('kt').value;if(t){await cmd('type',null,t);$('kt').value=''}}
async function openUrl(){const u=$('url').value.trim();if(u){await cmd('url',null,u);$('url').value='';toast({{Открыто на компьютере}})}}
async function sendClip(){const t=$('tx').value;if(t){await cmd('clip',null,t);$('tx').value='';toast({{Отправлено}})}}
async function getClip(){const t=await cmd('getclip')||'';$('tx').value=t;try{await navigator.clipboard.writeText(t);toast({{Скопировано и на телефон}})}catch(e){}}
function ask(c,t){if(confirm(t))cmd(c)}
function shot(){const i=$('shot');i.src='/api/screen?k='+K+'&t='+Date.now();i.style.display='block'}
async function poll(){try{const r=await fetch('/api/state?k='+K,{cache:'no-store'});S=await r.json();last=Date.now();draw()}catch(e){}
 $('off').style.display=Date.now()-last>6000?'block':'none'}
function draw(){if(!S)return;$('pc').textContent=S.pc;$('tt').textContent=S.has?(S.title||'—'):{{Ничего не играет}};$('ar').textContent=S.artist||'';$('src').textContent=S.app||'';
 $('pp').innerHTML=S.playing?'&#x23F8;':'&#x25B6;';if(!seeking)$('seek').value=S.dur>0?100*S.pos/S.dur:0;$('p0').textContent=f(S.pos);$('p1').textContent=f(S.dur);
 $('shf').classList.toggle('on',!!S.shuffle);$('rep').classList.toggle('on',S.repeat>0);$('rep').innerHTML=S.repeat==1?'&#x1F502;':'&#x1F501;';
 $('ymc').style.display=S.ym?'grid':'none';
 if(S.cover!==cv){cv=S.cover;$('cov').style.backgroundImage='url(/api/cover?k='+K+'&v='+cv+')'}
 if(document.activeElement!==$('vol')){$('vol').value=S.vol;$('vv').textContent=S.vol+'%'}
 $('mu').classList.toggle('on',S.muted);$('mic').classList.toggle('on',S.mic);
 $('call').style.display=S.call?'block':'none';$('ca').textContent=S.callApp;$('cs').textContent=f(S.callSec);
 $('cpu').textContent=S.cpu+'%';$('ram').textContent=S.ram+'%';$('batw').style.display=S.bat<0?'none':'';$('bat').textContent=S.bat+'%'+(S.chg?' ⚡':'');
 const o=$('outs');const sig=JSON.stringify(S.outs);if(o._sig!==sig){o._sig=sig;o.innerHTML='';S.outs.forEach(d=>{const b=document.createElement('button');b.textContent=d.name;if(d.on)b.className='sel';b.onclick=()=>cmd('out',d.id);o.appendChild(b)})}
 document.querySelectorAll('.pw').forEach(b=>b.style.display=S.power?'':'none')}
// тачпад
(function(){const p=$('pad');let lx=0,ly=0,ax=0,ay=0,sy=0,moved=false,t0=0,fingers=0,busy=false;
 p.addEventListener('touchstart',e=>{e.preventDefault();fingers=e.touches.length;const t=e.touches[0];lx=t.clientX;ly=t.clientY;sy=ly;moved=false;t0=Date.now()},{passive:false});
 p.addEventListener('touchmove',e=>{e.preventDefault();const t=e.touches[0];const dx=t.clientX-lx,dy=t.clientY-ly;lx=t.clientX;ly=t.clientY;if(Math.abs(dx)+Math.abs(dy)>1)moved=true;
  if(e.touches.length>=2){const d=t.clientY-sy;if(Math.abs(d)>24){cmd('scroll',d>0?1:-1);sy=t.clientY}}else{ax+=dx*1.8;ay+=dy*1.8}},{passive:false});
 p.addEventListener('touchend',e=>{e.preventDefault();if(!moved&&Date.now()-t0<250){cmd(fingers>=2?'rclick':'click')}if(e.touches.length==0)fingers=0},{passive:false});
 setInterval(async()=>{if(busy||(Math.abs(ax)<1&&Math.abs(ay)<1))return;const x=Math.round(ax),y=Math.round(ay);ax-=x;ay-=y;busy=true;try{await fetch(q('move',x,y))}catch(e){}busy=false},30)})();
setInterval(()=>{if(S&&S.playing&&S.dur>0&&!seeking){S.pos=Math.min(S.dur,S.pos+1);$('p0').textContent=f(S.pos);$('seek').value=100*S.pos/S.dur}},1000);
try{const t=+localStorage.getItem('floeTab');if(t)tab(t)}catch(e){}
setInterval(poll,1500);poll();
</script></body></html>
""";
}
