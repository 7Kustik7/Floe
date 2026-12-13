using System.IO.Compression;
using System.Text.Json;

namespace MyNotch.Core;

/// <summary>
/// Распознавание речи прямо на компьютере (Vosk, малая русская модель ~45 МБ, Apache 2.0).
/// Слово «Джарвис» и быстрые команды понимаются мгновенно и без интернета; модель скачивается один раз.
/// </summary>
public static class VoskEngine
{
    const string ModelName = "vosk-model-small-ru-0.22";
    const string ModelUrl = "https://alphacephei.com/vosk/models/" + ModelName + ".zip";

    static Vosk.Model model;
    static Task loading;
    public static string Status { get; private set; } = "";
    public static bool Ready => model != null;

    static string Dir => Path.Combine(Store.Dir, "speech");
    static string ModelDir => Path.Combine(Dir, ModelName);

    /// <summary>Загрузить модель (скачать при первом запуске). Можно вызывать сколько угодно раз.</summary>
    public static Task EnsureAsync()
    {
        if (model != null) return Task.CompletedTask;
        return loading ??= Task.Run(async () =>
        {
            try
            {
                if (!File.Exists(Path.Combine(ModelDir, "am", "final.mdl")))
                {
                    Status = "Скачиваю распознавание речи (45 МБ)…";
                    AppHost.Dq?.TryEnqueue(() => AppHost.Island?.ShowPeek("", L.T("Джарвис"), L.T(Status), Jarvis.Cyan, -1, null, 4000));
                    Log.Write("джарвис: скачиваю модель распознавания " + ModelName);
                    Directory.CreateDirectory(Dir);
                    string zip = Path.Combine(Dir, ModelName + ".zip");
                    using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                    using (var res = await http.GetAsync(ModelUrl, HttpCompletionOption.ResponseHeadersRead))
                    {
                        res.EnsureSuccessStatusCode();
                        await using var fs = File.Create(zip);
                        await res.Content.CopyToAsync(fs);
                    }
                    if (Directory.Exists(ModelDir)) Directory.Delete(ModelDir, true);
                    ZipFile.ExtractToDirectory(zip, Dir, true);
                    File.Delete(zip);
                }
                Vosk.Vosk.SetLogLevel(-1);
                model = new Vosk.Model(ModelDir);
                Status = "Готово";
                Log.Write("джарвис: распознавание на компьютере готово");
            }
            catch (Exception ex)
            {
                Status = "Не удалось: " + ex.Message;
                Log.Write("джарвис: Vosk — " + ex.Message);
                loading = null;   // попробуем в следующий раз
            }
        });
    }

    public static Vosk.VoskRecognizer NewRecognizer() => model == null ? null : new Vosk.VoskRecognizer(model, MicRecorder.Rate);

    /// <summary>Распознаватель только для коротких фраз из списка — для команд без «Джарвис».</summary>
    public static Vosk.VoskRecognizer NewGrammarRecognizer(IEnumerable<string> phrases)
    {
        if (model == null) return null;
        var list = phrases.Append("[unk]").ToArray();
        var r = new Vosk.VoskRecognizer(model, MicRecorder.Rate, JsonSerializer.Serialize(list));
        r.SetWords(true);
        return r;
    }

    /// <summary>Текст и средняя уверенность распознавания.</summary>
    public static (string text, double conf) TextConf(string json)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            string t = d.RootElement.TryGetProperty("text", out var tv) ? tv.GetString() ?? "" : "";
            double sum = 0; int n = 0;
            if (d.RootElement.TryGetProperty("result", out var rs) && rs.ValueKind == JsonValueKind.Array)
                foreach (var w in rs.EnumerateArray()) if (w.TryGetProperty("conf", out var c)) { sum += c.GetDouble(); n++; }
            return (t, n > 0 ? sum / n : 1);
        }
        catch { return ("", 0); }
    }

    public static string Text(string json, bool partial)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            return d.RootElement.TryGetProperty(partial ? "partial" : "text", out var t) ? t.GetString() ?? "" : "";
        }
        catch { return ""; }
    }

    /// <summary>Распознать готовую запись целиком (для фразы после клавиши).</summary>
    public static string Transcribe(byte[] pcm)
    {
        using var r = NewRecognizer();
        if (r == null) return null;
        r.AcceptWaveform(pcm, pcm.Length);
        return Text(r.FinalResult(), false);
    }
}
