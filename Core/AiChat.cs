using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MyNotch.Core;

/// <summary>Вложение в ИИ-чат: картинка, PDF, Word, Excel, PowerPoint или текст.</summary>
public sealed class ChatFile
{
    public string Path = "", Name = "", Mime = "";
    public string Kind = "";           // image, pdf, office, text
    public long Size;
    public string Text;                // извлечённый текст (Office, текст, PDF для Groq)
}

public sealed class ChatMsg
{
    public string Role = "user";       // user / model
    public string Text = "";
    public List<ChatFile> Files = new();
    public bool Error;
}

/// <summary>
/// ИИ-чат острова: тот же бесплатный ключ Gemini или Groq, что у Джарвиса.
/// Gemini получает картинки и PDF как есть; документы Office превращаются в текст прямо на компьютере.
/// </summary>
public static class AiChat
{
    public static readonly List<ChatMsg> Messages = new();
    public static readonly List<ChatFile> Pending = new();
    public static bool Busy { get; private set; }
    public static event Action Changed;

    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(90) };
    const long MaxFile = 18 * 1024 * 1024;

    static string GemKey => Store.S.GeminiKey?.Trim() ?? "";
    static string GroqKey => Store.S.GroqKey?.Trim() ?? "";
    public static bool HasKey => GemKey.Length > 0 || GroqKey.Length > 0;

    static readonly Dictionary<string, string> Mimes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp", [".gif"] = "image/gif", [".bmp"] = "image/bmp",
        [".pdf"] = "application/pdf",
        [".docx"] = "office", [".xlsx"] = "office", [".pptx"] = "office",
        [".txt"] = "text", [".md"] = "text", [".csv"] = "text", [".json"] = "text", [".xml"] = "text", [".html"] = "text", [".htm"] = "text",
        [".cs"] = "text", [".py"] = "text", [".js"] = "text", [".ts"] = "text", [".log"] = "text", [".ini"] = "text", [".yml"] = "text", [".yaml"] = "text",
        [".ps1"] = "text", [".bat"] = "text", [".sql"] = "text", [".css"] = "text", [".java"] = "text", [".cpp"] = "text", [".h"] = "text", [".rtf"] = "text",
    };

    public static bool Supported(string path) => Mimes.ContainsKey(System.IO.Path.GetExtension(path));

    /// <summary>Добавить файлы к следующему сообщению. Возвращает текст ошибки или null.</summary>
    public static string Attach(IEnumerable<string> paths)
    {
        var bad = new List<string>();
        foreach (var p in paths)
        {
            try
            {
                if (!File.Exists(p) || !Supported(p)) { bad.Add(System.IO.Path.GetFileName(p)); continue; }
                var fi = new FileInfo(p);
                if (fi.Length > MaxFile) { bad.Add(fi.Name + " (больше 18 МБ)"); continue; }
                string kind = Mimes[fi.Extension];
                var f = new ChatFile { Path = p, Name = fi.Name, Size = fi.Length };
                if (kind.StartsWith("image/")) { f.Kind = "image"; f.Mime = kind; }
                else if (kind == "application/pdf") { f.Kind = "pdf"; f.Mime = kind; }
                else if (kind == "office") { f.Kind = "office"; f.Text = OfficeText(p); }
                else { f.Kind = "text"; f.Text = ReadText(p); }
                if (Pending.Count < 8 && !Pending.Any(x => x.Path == p)) { Pending.Add(f); AppHost.Island?.Mood(MyNotch.Render.Characters.Eating, 2.5); }
            }
            catch (Exception ex) { bad.Add(System.IO.Path.GetFileName(p) + " — " + ex.Message); }
        }
        Changed?.Invoke();
        return bad.Count == 0 ? null : "Не получилось добавить: " + string.Join(", ", bad);
    }

    public static void Clear() { if (Busy) return; Messages.Clear(); Pending.Clear(); Changed?.Invoke(); }

    static string ReadText(string p)
    {
        using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs, Encoding.UTF8, true);
        string s = sr.ReadToEnd();
        return s.Length > 120_000 ? s[..120_000] + "\n…(обрезано)" : s;
    }

    /// <summary>Текст из .docx, .xlsx, .pptx — это zip с XML внутри, библиотеки не нужны.</summary>
    public static string OfficeText(string path)
    {
        var sb = new StringBuilder();
        using var z = ZipFile.OpenRead(path);
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        IEnumerable<ZipArchiveEntry> parts = ext switch
        {
            ".docx" => z.Entries.Where(e => e.FullName == "word/document.xml"),
            ".pptx" => z.Entries.Where(e => Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$")).OrderBy(e => int.Parse(Regex.Match(e.FullName, @"\d+").Value)),
            _ => Enumerable.Empty<ZipArchiveEntry>(),
        };
        foreach (var e in parts)
        {
            if (ext == ".pptx") sb.AppendLine("— Слайд " + Regex.Match(e.FullName, @"\d+").Value);
            using var st = e.Open();
            var x = XDocument.Load(st);
            // абзацы Word (w:p) и PowerPoint (a:p) — с переносами строк
            foreach (var p in x.Descendants().Where(d => d.Name.LocalName == "p"))
            {
                string line = string.Concat(p.Descendants().Where(d => d.Name.LocalName == "t").Select(d => d.Value));
                if (line.Length > 0) sb.AppendLine(line);
            }
        }
        if (ext == ".xlsx")
        {
            var shared = new List<string>();
            var ss = z.GetEntry("xl/sharedStrings.xml");
            if (ss != null) using (var st = ss.Open())
                foreach (var si in XDocument.Load(st).Descendants().Where(d => d.Name.LocalName == "si"))
                    shared.Add(string.Concat(si.Descendants().Where(d => d.Name.LocalName == "t").Select(d => d.Value)));
            foreach (var sh in z.Entries.Where(e => Regex.IsMatch(e.FullName, @"^xl/worksheets/sheet\d+\.xml$")).OrderBy(e => e.FullName))
            {
                sb.AppendLine("— Лист " + Regex.Match(sh.FullName, @"\d+").Value);
                using var st = sh.Open();
                foreach (var row in XDocument.Load(st).Descendants().Where(d => d.Name.LocalName == "row"))
                {
                    var cells = new List<string>();
                    foreach (var cEl in row.Elements().Where(d => d.Name.LocalName == "c"))
                    {
                        string v = cEl.Elements().FirstOrDefault(d => d.Name.LocalName == "v")?.Value
                                   ?? string.Concat(cEl.Descendants().Where(d => d.Name.LocalName == "t").Select(d => d.Value));
                        if ((string)cEl.Attribute("t") == "s" && int.TryParse(v, out int si) && si < shared.Count) v = shared[si];
                        cells.Add(v);
                    }
                    if (cells.Any(c => c.Length > 0)) sb.AppendLine(string.Join("\t", cells));
                }
            }
        }
        string s = sb.ToString();
        return s.Length > 120_000 ? s[..120_000] + "\n…(обрезано)" : s;
    }

    /// <summary>Текст PDF — для Groq, который не принимает файлы. Простое извлечение без библиотек: потоки с текстом.</summary>
    static string PdfTextFallback(string path)
    {
        try
        {
            byte[] b = File.ReadAllBytes(path);
            var sb = new StringBuilder();
            string raw = Encoding.Latin1.GetString(b);
            foreach (Match m in Regex.Matches(raw, @"stream\r?\n(.*?)\r?\nendstream", RegexOptions.Singleline))
            {
                byte[] data = Encoding.Latin1.GetBytes(m.Groups[1].Value);
                string content;
                try
                {
                    using var ms = new MemoryStream(data, 2, Math.Max(0, data.Length - 2));     // zlib-заголовок
                    using var ds = new DeflateStream(ms, CompressionMode.Decompress);
                    using var outp = new MemoryStream(); ds.CopyTo(outp);
                    content = Encoding.Latin1.GetString(outp.ToArray());
                }
                catch { content = m.Groups[1].Value; }
                foreach (Match t in Regex.Matches(content, @"\((.*?)(?<!\\)\)\s*T[jJ]|\[(.*?)\]\s*TJ", RegexOptions.Singleline))
                {
                    string part = t.Groups[1].Success && t.Groups[1].Value.Length > 0 ? t.Groups[1].Value
                        : string.Concat(Regex.Matches(t.Groups[2].Value, @"\((.*?)(?<!\\)\)").Select(x => x.Groups[1].Value));
                    sb.Append(part.Replace("\\(", "(").Replace("\\)", ")")).Append(' ');
                }
                sb.AppendLine();
            }
            string s = Regex.Replace(sb.ToString(), @"[^\S\r\n]+", " ").Trim();
            return s.Length > 100 ? (s.Length > 120_000 ? s[..120_000] : s) : null;
        }
        catch { return null; }
    }

    const string SystemText = "Ты — помощник в программе Floe на компьютере пользователя. Отвечай на языке пользователя, по делу и без лишней воды. " +
                              "Если приложены файлы — опирайся на них. Можно использовать простой Markdown: списки, **жирный**, `код`.";

    public static async Task Send(string text)
    {
        text = (text ?? "").Trim();
        if (Busy || (text.Length == 0 && Pending.Count == 0)) return;
        var msg = new ChatMsg { Role = "user", Text = text.Length > 0 ? text : "Посмотри приложенные файлы и коротко расскажи, что в них.", Files = Pending.ToList() };
        Messages.Add(msg); Pending.Clear();
        var answer = new ChatMsg { Role = "model", Text = "" };
        Messages.Add(answer);
        Busy = true; Changed?.Invoke();
        try
        {
            if (!HasKey) throw new Exception("Нужен бесплатный ключ Gemini или Groq — Floe Studio → Джарвис → «Получить ключ».");
            bool needFiles = Messages.Any(m => m.Files.Any(f => f.Kind is "image" or "pdf"));
            bool gem = GemKey.Length > 0 && (Store.S.AiProvider == 0 || GroqKey.Length == 0 || needFiles);
            string res;
            try { res = gem ? await AskGemini() : await AskGroq(); }
            catch (Exception) when (gem && GroqKey.Length > 0) { res = await AskGroq(); }
            catch (Exception) when (!gem && GemKey.Length > 0) { res = await AskGemini(); }
            answer.Text = res.Trim();
        }
        catch (Exception ex) { answer.Text = ex.Message; answer.Error = true; Log.Write("чат: " + ex.Message); }
        finally { Busy = false; Changed?.Invoke(); }
    }

    static IEnumerable<ChatMsg> History() => Messages.Where(m => !m.Error && !(m.Role == "model" && m.Text.Length == 0)).TakeLast(16);

    static string FileNote(ChatFile f) => f.Kind is "office" or "text"
        ? $"\n\n[Файл «{f.Name}»]\n{f.Text}\n[конец файла]"
        : "";

    static readonly string[] GemModels = { "gemini-flash-latest", "gemini-2.5-flash", "gemini-2.0-flash", "gemini-flash-lite-latest" };

    static async Task<string> AskGemini()
    {
        var contents = new List<object>();
        foreach (var m in History())
        {
            var parts = new List<object>();
            foreach (var f in m.Files.Where(f => f.Kind is "image" or "pdf"))
                parts.Add(new { inline_data = new { mime_type = f.Mime, data = Convert.ToBase64String(await File.ReadAllBytesAsync(f.Path)) } });
            parts.Add(new { text = m.Text + string.Concat(m.Files.Select(FileNote)) });
            contents.Add(new { role = m.Role == "model" ? "model" : "user", parts });
        }
        string body = JsonSerializer.Serialize(new { system_instruction = new { parts = new[] { new { text = SystemText } } }, contents });
        Exception last = null;
        foreach (var model in GemModels)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent")
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            req.Headers.Add("x-goog-api-key", GemKey);
            using var res = await http.SendAsync(req);
            string json = await res.Content.ReadAsStringAsync();
            if ((int)res.StatusCode is 429 or 503 or 404 or 500) { last = new Exception(Err("Gemini", res.StatusCode, json)); continue; }
            if (!res.IsSuccessStatusCode) throw new Exception(Err("Gemini", res.StatusCode, json));
            using var d = JsonDocument.Parse(json);
            var sb = new StringBuilder();
            if (d.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0 &&
                cands[0].TryGetProperty("content", out var ct) && ct.TryGetProperty("parts", out var ps))
                foreach (var p in ps.EnumerateArray()) if (p.TryGetProperty("text", out var tx)) sb.Append(tx.GetString());
            if (sb.Length == 0) throw new Exception("Gemini не ответил — возможно, файл слишком большой или запрос заблокирован.");
            return sb.ToString();
        }
        throw last ?? new Exception("Gemini недоступен");
    }

    static async Task<string> AskGroq()
    {
        bool images = History().Any(m => m.Files.Any(f => f.Kind == "image"));
        string model = images ? "meta-llama/llama-4-scout-17b-16e-instruct" : "llama-3.3-70b-versatile";
        var msgs = new List<object> { new { role = "system", content = SystemText } };
        foreach (var m in History())
        {
            string txt = m.Text + string.Concat(m.Files.Select(FileNote));
            foreach (var f in m.Files.Where(f => f.Kind == "pdf"))
            {
                f.Text ??= PdfTextFallback(f.Path) ?? "";
                txt += f.Text.Length > 0 ? $"\n\n[PDF «{f.Name}»]\n{f.Text}\n[конец файла]" : $"\n\n[PDF «{f.Name}» не удалось прочитать без Gemini]";
            }
            var imgs = m.Files.Where(f => f.Kind == "image").ToList();
            if (m.Role == "user" && imgs.Count > 0)
            {
                var content = new List<object> { new { type = "text", text = txt } };
                foreach (var f in imgs.Take(5))
                    content.Add(new { type = "image_url", image_url = new { url = $"data:{f.Mime};base64,{Convert.ToBase64String(await File.ReadAllBytesAsync(f.Path))}" } });
                msgs.Add(new { role = "user", content });
            }
            else msgs.Add(new { role = m.Role == "model" ? "assistant" : "user", content = txt });
        }
        var req = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
        { Content = new StringContent(JsonSerializer.Serialize(new { model, messages = msgs, temperature = 0.5 }), Encoding.UTF8, "application/json") };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GroqKey);
        using var res = await http.SendAsync(req);
        string json = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Exception(Err("Groq", res.StatusCode, json));
        using var d = JsonDocument.Parse(json);
        return d.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
    }

    static string Err(string who, System.Net.HttpStatusCode code, string json)
    {
        int c = (int)code;
        if (c == 429) return who + ": лимит на сейчас исчерпан — попробуйте через минуту.";
        if (c is 401 or 403) return who + ": ключ не подходит — проверьте его в Floe Studio → Джарвис.";
        if (c == 413) return who + ": файл слишком большой.";
        string m = Regex.Match(json, "\"message\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
        return $"{who}: ошибка {c}" + (m.Length > 0 ? " — " + m : "");
    }

    /// <summary>Скопировать ответ без Markdown-разметки.</summary>
    public static string Plain(string md) => Regex.Replace(md ?? "", @"\*\*(.+?)\*\*|`([^`]+)`", m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
}
