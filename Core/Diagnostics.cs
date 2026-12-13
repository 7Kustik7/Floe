using System.Diagnostics;
using System.Text.Json;

namespace MyNotch.Core;

/// <summary>
/// Диагностика для Floe Studio: Floe по команде записывает своё состояние в status.json,
/// Studio показывает его на странице «Диагностика» и складывает в отчёт.
/// </summary>
public static class Diagnostics
{
    public static string StatusPath => Path.Combine(Store.Dir, "status.json");
    static readonly DateTime started = DateTime.Now;

    public static void WriteStatus()
    {
        try
        {
            using var p = Process.GetCurrentProcess();
            var j = AppHost.Jarvis;
            var m = AppHost.Media;
            var st = new Dictionary<string, object>
            {
                ["time"] = DateTime.Now.ToString("s"),
                ["version"] = AppHost.Version,
                ["windows"] = Environment.OSVersion.VersionString,
                ["uptimeMin"] = (int)(DateTime.Now - started).TotalMinutes,
                ["memoryMb"] = (int)(p.PrivateMemorySize64 / 1048576),
                ["workingSetMb"] = (int)(p.WorkingSet64 / 1048576),
                ["managedMb"] = (int)(GC.GetTotalMemory(false) / 1048576),
                ["sleeping"] = Power.Sleeping,
                ["jarvisOn"] = Store.S.Jarvis,
                ["jarvisState"] = j?.State.ToString() ?? "-",
                ["wake"] = string.IsNullOrEmpty(j?.WakeInfo) ? (Store.S.JarvisWake == 1 ? "клавиша" : "-") : j.WakeInfo,
                ["speechModel"] = VoskEngine.Ready ? "загружена" : string.IsNullOrEmpty(VoskEngine.Status) ? "не загружена" : VoskEngine.Status,
                ["voice"] = Store.S.JarvisVoice == "windows" ? "Windows" : PiperVoice.Ready(Store.S.JarvisVoice) ? "нейроголос готов" : string.IsNullOrEmpty(PiperVoice.Status) ? "нейроголос не скачан" : PiperVoice.Status,
                ["micRunning"] = j?.MicRunning ?? false,
                ["micError"] = j?.MicError ?? "",
                ["micLevel"] = Math.Round(AppHost.Audio?.MicLevel() ?? 0, 3),
                ["micMuted"] = AppHost.MicMuted,
                ["wakeWordEngine"] = j?.WakeEngine ?? "",
                ["gemini"] = !string.IsNullOrWhiteSpace(Store.S.GeminiKey),
                ["groq"] = !string.IsNullOrWhiteSpace(Store.S.GroqKey),
                ["music"] = m.HasSession ? MediaService.PrettyApp(m.SourceId) + (m.Playing ? " — играет" : " — пауза") : "нет",
                ["canSeek"] = m.HasSession && m.CanSeek,
                ["output"] = AppHost.Audio?.DefaultOutName ?? "",
            };
            File.WriteAllText(StatusPath, JsonSerializer.Serialize(st, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log.Write("диагностика: " + ex.Message); }
    }
}
