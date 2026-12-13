using System.Text.RegularExpressions;

namespace MyNotch.Core;

/// <summary>
/// Сценарии Джарвиса: «режим игры» → открыть Steam, Discord, громкость 40… Шаги — обычные фразы-команды.
/// </summary>
public static class Scenarios
{
    static string Norm(string s) => Regex.Replace((s ?? "").ToLowerInvariant().Replace('ё', 'е'), @"[^\p{L}\p{N} ]", " ").Trim();

    /// <summary>Есть ли в фразе вызов сценария: «режим игры», «включи режим учёба», «сценарий ночь», «game mode».</summary>
    public static Scenario Find(string text)
    {
        var list = Store.S.Scenarios;
        if (list == null || list.Count == 0) return null;
        string t = Regex.Replace(Norm(text), @"\s+", " ");
        var m = Regex.Match(t, @"^(включи |запусти |активируй |давай |start |run |turn on |enable )?(режим |сценарий |mode |scenario )?(.+?)( режим| mode)?$");
        if (!m.Success) return null;
        bool marked = m.Groups[2].Success || m.Groups[4].Success;
        string name = m.Groups[3].Value;
        Scenario best = null; double bestScore = 0;
        foreach (var sc in list)
        {
            string n = Norm(sc.Name);
            if (n.Length == 0) continue;
            double score = n == name ? 1 : PcControl.Similar(name, n);
            // «режим игры» ↔ «игра»: русские окончания
            if (score < 0.8 && name.Length >= 3 && n.Length >= 3 && name[..Math.Min(name.Length, n.Length - 1)] == n[..Math.Min(name.Length, n.Length - 1)]) score = Math.Max(score, 0.82);
            if (score > bestScore) { bestScore = score; best = sc; }
        }
        // без слова «режим» — только точное имя, чтобы «игра» в обычной фразе не запускала сценарий
        if (best == null) return null;
        if (marked ? bestScore >= 0.78 : bestScore >= 0.97) return best;
        return null;
    }

    public static Scenario ByName(string name) => Store.S.Scenarios?.FirstOrDefault(s => Norm(s.Name) == Norm(name));

    public static void RunByName(string name)
    {
        var sc = ByName(name);
        if (sc != null) _ = AppHost.Jarvis?.RunScenario(sc, true);
    }

    /// <summary>«создай режим игра: открой стим потом громкость 40» — сценарий голосом.</summary>
    public static string CreateFromVoice(string name, string steps)
    {
        var parts = Regex.Split(steps, @"\s*(?:,|;|\bпотом\b|\bзатем\b|\bа еще\b|\bthen\b)\s*").Where(p => p.Trim().Length > 1).Select(p => p.Trim()).ToList();
        if (parts.Count == 0 || name.Trim().Length == 0) return "Скажите так: создай режим работа — открой почту, потом громкость 30";
        var existing = ByName(name);
        if (existing != null) Store.S.Scenarios.Remove(existing);
        Store.S.Scenarios.Add(new Scenario { Name = name.Trim(), Commands = string.Join("; ", parts) });
        Store.Save();
        return $"Создал режим «{name.Trim()}»: {parts.Count} шаг" + (parts.Count is >= 2 and <= 4 ? "а" : parts.Count == 1 ? "" : "ов");
    }
}
