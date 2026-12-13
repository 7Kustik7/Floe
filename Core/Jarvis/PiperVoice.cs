using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace MyNotch.Core;

/// <summary>
/// Нейросетевой голос Джарвиса — Piper (MIT), работает на компьютере без интернета.
/// Программа и голос скачиваются один раз при первом включении (~22 МБ + ~63 МБ).
/// </summary>
public static class PiperVoice
{
    public static readonly (string id, string name)[] Voices =
    {
        ("dmitri", "Дмитрий"), ("denis", "Денис"), ("ruslan", "Руслан"), ("irina", "Ирина"),
    };

    const string EngineUrl = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";
    static string VoiceUrl(string id) => $"https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0/ru/ru_RU/{id}/medium/ru_RU-{id}-medium.onnx";

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Floe", "voice");
    static string Exe => Path.Combine(Dir, "piper", "piper.exe");
    static string Model(string id) => Path.Combine(Dir, $"ru_RU-{id}-medium.onnx");

    public static string Status { get; private set; } = "";
    public static bool Ready(string id) => File.Exists(Exe) && File.Exists(Model(id)) && File.Exists(Model(id) + ".json");

    static Task<bool> loading;
    static string loadingId;

    /// <summary>Скачать программу и голос, если их ещё нет.</summary>
    public static Task<bool> EnsureAsync(string id)
    {
        if (Ready(id)) return Task.FromResult(true);
        if (loading != null && !loading.IsCompleted && loadingId == id) return loading;
        loadingId = id;
        return loading = Task.Run(() => Download(id));
    }

    static async Task<bool> Download(string id)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            if (!File.Exists(Exe))
            {
                Status = "скачиваю голосовой движок…";
                string zip = Path.Combine(Dir, "piper.zip");
                await Fetch(http, EngineUrl, zip);
                string tmp = Path.Combine(Dir, "piper_tmp");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                ZipFile.ExtractToDirectory(zip, tmp);
                string src = Directory.GetFiles(tmp, "piper.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (src == null) throw new Exception("в архиве нет piper.exe");
                string target = Path.Combine(Dir, "piper");
                if (Directory.Exists(target)) Directory.Delete(target, true);
                Directory.Move(Path.GetDirectoryName(src), target);
                try { Directory.Delete(tmp, true); File.Delete(zip); } catch { }
            }
            if (!File.Exists(Model(id)) || !File.Exists(Model(id) + ".json"))
            {
                Status = "скачиваю голос…";
                await Fetch(http, VoiceUrl(id) + ".json", Model(id) + ".json");
                await Fetch(http, VoiceUrl(id), Model(id));
            }
            Status = "";
            Log.Write("джарвис: нейроголос «" + id + "» готов");
            return Ready(id);
        }
        catch (Exception ex)
        {
            Status = "не скачался: " + ex.Message;
            Log.Write("джарвис: нейроголос не скачался — " + ex.Message);
            return false;
        }
    }

    static async Task Fetch(HttpClient http, string url, string path)
    {
        string part = path + ".part";
        using (var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
        {
            r.EnsureSuccessStatusCode();
            await using var src = await r.Content.ReadAsStreamAsync();
            await using var dst = File.Create(part);
            await src.CopyToAsync(dst);
        }
        if (File.Exists(path)) File.Delete(path);
        File.Move(part, path);
    }

    /// <summary>Озвучить текст в wav-файл. Возвращает путь или null.</summary>
    public static async Task<string> Synthesize(string id, string text)
    {
        if (!Ready(id)) return null;
        string wav = Path.Combine(Path.GetTempPath(), "floe_voice_" + Environment.TickCount64 + ".wav");
        var psi = new ProcessStartInfo(Exe, $"--model \"{Model(id)}\" --output_file \"{wav}\" --length_scale 0.95 --sentence_silence 0.15")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            WorkingDirectory = Path.GetDirectoryName(Exe),
        };
        using var p = Process.Start(psi);
        if (p == null) return null;
        _ = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync();
        // Piper читает построчно и каждую строку пишет в тот же файл заново — поэтому всё одной строкой
        await p.StandardInput.WriteLineAsync(text.Replace('\r', ' ').Replace('\n', ' '));
        p.StandardInput.Close();
        var exited = await Task.Run(() => p.WaitForExit(20000));
        if (!exited) { try { p.Kill(); } catch { } return null; }
        // старые файлы — убираем
        try { foreach (var f in Directory.GetFiles(Path.GetTempPath(), "floe_voice_*.wav")) if (f != wav && File.GetCreationTime(f) < DateTime.Now.AddMinutes(-2)) File.Delete(f); } catch { }
        return File.Exists(wav) && new FileInfo(wav).Length > 1000 ? wav : null;
    }
}
