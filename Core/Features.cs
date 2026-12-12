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
            if (key != Store.S.PhoneToken || string.IsNullOrEmpty(key))
            {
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
                    q.TryGetValue("c", out var cmd); q.TryGetValue("v", out var v);
                    string text = method == "POST" ? Encoding.UTF8.GetString(body) : "";
                    string res = await OnUi(() => Command(cmd ?? "", v ?? "", text));
                    await Send(ns, 200, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(res ?? "ok"));
                    break;
                default: await Send(ns, 404, "text/plain", Array.Empty<byte>()); break;
            }
        }
        catch { }
    }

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
        sb.Append($"\"pc\":{J(Environment.MachineName)},\"power\":{(Store.S.PhoneAllowPower ? "true" : "false")}");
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

    string Command(string c, string v, string text)
    {
        var m = AppHost.Media; var a = AppHost.Audio;
        switch (c)
        {
            case "play": m.PlayPause(); break;
            case "next": m.Next(); break;
            case "prev": m.Prev(); break;
            case "vol": if (int.TryParse(v, out int vol) && a != null) { a.Volume = Math.Clamp(vol, 0, 100) / 100f; AppHost.VolumeTouchedByUs = Environment.TickCount64; } break;
            case "mute": if (a != null) a.Muted = !a.Muted; break;
            case "mic": AppHost.ToggleMic(); break;
            case "clip":
                if (text.Length > 0)
                {
                    ClipboardIO.WriteText(AppHost.Island.Hwnd, text);
                    AppHost.Island.ShowPeek("", L.T("Текст с телефона"), text.Length > 60 ? text[..60] + "…" : text, Themes.Accent, -1, null, 2600);
                }
                break;
            case "getclip": return ClipboardIO.ReadText() ?? "";
            case "lock": if (Store.S.PhoneAllowPower) LockWorkStation(); break;
            case "screenoff": if (Store.S.PhoneAllowPower) SendMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2)); break;
            case "find": AppHost.Island.ShowPeek("", L.T("Вас ищут с телефона"), Environment.MachineName, Themes.Accent, -1, null, 4000); break;
        }
        return "ok";
    }

    // ---------- страница пульта ----------
    static string Page()
    {
        string T(string s) => WebUtility.HtmlEncode(L.T(s));
        string Js(string s) => System.Text.Json.JsonSerializer.Serialize(L.T(s));
        string lang = L.Lang;
        return @"<!DOCTYPE html><html lang='" + lang + @"'><head><meta charset='utf-8'>
<meta name='viewport' content='width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no'>
<meta name='theme-color' content='#0b0b0d'><title>Floe</title>
<style>
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent}
body{margin:0;background:#0b0b0d;color:#f2f2f4;font:15px -apple-system,system-ui,Segoe UI,Roboto,sans-serif;padding:18px 16px 40px;max-width:520px;margin:auto}
h1{font-size:13px;font-weight:600;color:#8a8a93;letter-spacing:.08em;text-transform:uppercase;margin:6px 4px 14px;display:flex;justify-content:space-between}
.card{background:#17171b;border:1px solid #232329;border-radius:22px;padding:16px;margin-bottom:12px}
.now{display:flex;gap:14px;align-items:center}
#cov{width:84px;height:84px;border-radius:16px;background:#26262c center/cover;flex:none}
#tt{font-weight:650;font-size:17px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#ar{color:#9a9aa3;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#src{color:#6c6c75;font-size:12px;margin-top:6px}
.bar{height:4px;background:#2a2a30;border-radius:2px;margin:16px 0 6px;overflow:hidden}.bar i{display:block;height:100%;width:0;background:#fff;border-radius:2px}
.tm{display:flex;justify-content:space-between;color:#7a7a83;font-size:12px}
.ctl{display:flex;justify-content:center;gap:22px;margin-top:10px}
button{font:inherit;color:inherit;background:#232329;border:0;border-radius:16px;padding:14px;cursor:pointer}
button:active{transform:scale(.96);background:#2e2e35}
.ctl button{width:62px;height:62px;border-radius:31px;font-size:22px}
.ctl .pp{width:74px;height:74px;border-radius:37px;background:#f2f2f4;color:#0b0b0d;font-size:26px}
.row{display:flex;align-items:center;gap:12px}
input[type=range]{flex:1;accent-color:#fff;height:28px}
.grid{display:grid;grid-template-columns:1fr 1fr;gap:10px}
.grid button{display:flex;gap:8px;align-items:center;justify-content:center;min-height:52px}
.on{background:#3a1416!important;color:#ff6b6b}
textarea{width:100%;min-height:74px;background:#0f0f12;color:#eee;border:1px solid #2a2a30;border-radius:14px;padding:12px;font:inherit;resize:vertical}
.lbl{color:#8a8a93;font-size:12px;margin:0 2px 10px}
#call{display:none;background:#10261a;border-color:#1d4a30;color:#7be0a0}
.dot{width:8px;height:8px;border-radius:4px;background:#30d158;display:inline-block;margin-right:8px}
#off{display:none;text-align:center;color:#ff8a80}
</style></head><body>
<h1><span>Floe · <b id='pc'></b></span><span id='st'></span></h1>
<div id='off' class='card'>" + T("Нет связи с компьютером — проверьте, что Floe запущен и телефон в той же сети Wi-Fi.") + @"</div>
<div id='call' class='card'><span class='dot'></span><b id='ca'></b> · <span id='cs'></span></div>
<div class='card'>
 <div class='now'><div id='cov'></div><div style='min-width:0;flex:1'><div id='tt'>—</div><div id='ar'></div><div id='src'></div></div></div>
 <div class='bar'><i id='pb'></i></div><div class='tm'><span id='p0'>0:00</span><span id='p1'>0:00</span></div>
 <div class='ctl'><button onclick=""cmd('prev')"">&#x23EE;</button><button class='pp' id='pp' onclick=""cmd('play')"">&#x25B6;</button><button onclick=""cmd('next')"">&#x23ED;</button></div>
</div>
<div class='card'>
 <div class='lbl'>" + T("Громкость") + @" <b id='vv'></b></div>
 <div class='row'><button id='mu' onclick=""cmd('mute')"" style='width:52px'>&#x1F50A;</button><input id='vol' type='range' min='0' max='100' oninput='vol(this.value)'></div>
</div>
<div class='card grid'>
 <button id='mic' onclick=""cmd('mic')"">&#x1F399; <span>" + T("Микрофон") + @"</span></button>
 <button onclick=""cmd('find')"">&#x1F4E3; <span>" + T("Найти ПК") + @"</span></button>
 <button class='pw' onclick=""cmd('lock')"">&#x1F512; <span>" + T("Заблокировать") + @"</span></button>
 <button class='pw' onclick=""cmd('screenoff')"">&#x1F311; <span>" + T("Выключить экран") + @"</span></button>
</div>
<div class='card'>
 <div class='lbl'>" + T("Буфер обмена") + @"</div>
 <textarea id='tx' placeholder='" + T("Текст для компьютера…") + @"'></textarea>
 <div class='grid' style='margin-top:10px'><button onclick='sendClip()'>" + T("На компьютер") + @"</button><button onclick='getClip()'>" + T("С компьютера") + @"</button></div>
</div>
<script>
const K=new URLSearchParams(location.search).get('k');let S=null,cv=-1,vt=0,last=Date.now();
const $=i=>document.getElementById(i);
const f=s=>{s=Math.max(0,Math.floor(s));return Math.floor(s/60)+':'+String(s%60).padStart(2,'0')};
async function cmd(c,v,body){try{const r=await fetch('/api/cmd?k='+K+'&c='+c+(v!=null?'&v='+v:''),{method:body!=null?'POST':'GET',body});setTimeout(poll,150);return await r.text()}catch(e){}}
function vol(v){$('vv').textContent=v+'%';clearTimeout(vt);vt=setTimeout(()=>cmd('vol',v),120)}
async function sendClip(){const t=$('tx').value;if(t){await cmd('clip',null,t);$('tx').value=''}}
async function getClip(){$('tx').value=await cmd('getclip')||''}
async function poll(){try{const r=await fetch('/api/state?k='+K,{cache:'no-store'});S=await r.json();last=Date.now();draw()}catch(e){}
 $('off').style.display=Date.now()-last>6000?'block':'none'}
function draw(){if(!S)return;$('pc').textContent=S.pc;$('tt').textContent=S.has?(S.title||'—'):" + Js("Ничего не играет") + @";$('ar').textContent=S.artist||'';$('src').textContent=S.app||'';
 $('pp').innerHTML=S.playing?'&#x23F8;':'&#x25B6;';$('pb').style.width=(S.dur>0?100*S.pos/S.dur:0)+'%';$('p0').textContent=f(S.pos);$('p1').textContent=f(S.dur);
 if(S.cover!==cv){cv=S.cover;$('cov').style.backgroundImage='url(/api/cover?k='+K+'&v='+cv+')'}
 if(document.activeElement!==$('vol')){$('vol').value=S.vol;$('vv').textContent=S.vol+'%'}
 $('mu').classList.toggle('on',S.muted);$('mic').classList.toggle('on',S.mic);
 $('call').style.display=S.call?'block':'none';$('ca').textContent=S.callApp;$('cs').textContent=f(S.callSec);
 document.querySelectorAll('.pw').forEach(b=>b.style.display=S.power?'':'none')}
setInterval(()=>{if(S&&S.playing&&S.dur>0){S.pos=Math.min(S.dur,S.pos+1);draw()}},1000);
setInterval(poll,1500);poll();
</script></body></html>";
    }
}
