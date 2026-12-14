using System.Globalization;
using System.Text.RegularExpressions;

namespace MyNotch.Core;

/// <summary>
/// Понимает время в тексте заметки: «через 30 мин», «через 2 часа», «в 18:30», «завтра 9:00»,
/// «завтра в 9», «послезавтра», «в пятницу в 10», «in 30 min», «tomorrow 9:00», «at 18:30».
/// Возвращает текст без слов про время и момент напоминания.
/// </summary>
public static class ReminderParser
{
    const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    static readonly Dictionary<string, int> Words = new()
    {
        ["одну"] = 1, ["один"] = 1, ["одна"] = 1, ["полчаса"] = 30, ["пару"] = 2, ["два"] = 2, ["две"] = 2, ["три"] = 3, ["четыре"] = 4, ["пять"] = 5,
        ["десять"] = 10, ["пятнадцать"] = 15, ["двадцать"] = 20, ["тридцать"] = 30, ["сорок"] = 40, ["пятьдесят"] = 50,
        ["a"] = 1, ["an"] = 1, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["five"] = 5, ["ten"] = 10, ["fifteen"] = 15, ["twenty"] = 20, ["thirty"] = 30,
    };

    static readonly string[] RuDays = { "воскресень", "понедельник", "вторник", "сред", "четверг", "пятниц", "суббот" };
    static readonly string[] EnDays = { "sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday" };

    static int? Num(string s)
    {
        s = s.Trim().ToLowerInvariant();
        if (int.TryParse(s, out int n)) return n;
        return Words.TryGetValue(s, out int w) ? w : null;
    }

    public static (string text, DateTime? due) Parse(string input, DateTime? nowOpt = null)
    {
        var now = nowOpt ?? DateTime.Now;
        string t = " " + (input ?? "").Trim() + " ";
        DateTime? due = null;
        Match m;

        // через N минут / часов / дней; in N minutes / hours
        m = Regex.Match(t, @"\s(через|in)\s+(полчаса|half an hour|(\d+|\p{L}+)\s*(минут\w*|мин|м|час\w*|ч|дн\w*|день|сут\w*|minutes?|mins?|hours?|hrs?|h|days?))(?=[\s,.!?])", O);
        if (m.Success)
        {
            if (Regex.IsMatch(m.Groups[2].Value, "^(полчаса|half an hour)$", O)) due = now.AddMinutes(30);
            else
            {
                int? n = Num(m.Groups[3].Value);
                string u = m.Groups[4].Value.ToLowerInvariant();
                if (n == null && Regex.IsMatch(m.Groups[3].Value, "^(минуту|час|день|hour|minute|day)$", O)) { n = 1; u = m.Groups[3].Value; }
                if (n != null)
                    due = u.StartsWith("ч") || u.StartsWith("h") ? now.AddHours(n.Value)
                        : u.StartsWith("д") || u.StartsWith("с") || u.StartsWith("day") ? now.AddDays(n.Value)
                        : now.AddMinutes(n.Value);
            }
            if (due != null) t = t.Remove(m.Index, m.Length);
        }
        else if ((m = Regex.Match(t, @"\s(через|in)\s+(час|минуту|день|an hour|a minute|a day)(?=[\s,.!?])", O)).Success)
        {
            string u = m.Groups[2].Value.ToLowerInvariant();
            due = u.Contains("час") || u.Contains("hour") ? now.AddHours(1) : u.Contains("мин") || u.Contains("minute") ? now.AddMinutes(1) : now.AddDays(1);
            t = t.Remove(m.Index, m.Length);
        }

        if (due == null)
        {
            // день: сегодня / завтра / послезавтра / в пятницу / tomorrow / on friday
            DateTime day = now.Date; bool dayGiven = false;
            if ((m = Regex.Match(t, @"\s(послезавтра|day after tomorrow)(?=[\s,.!?])", O)).Success) { day = now.Date.AddDays(2); dayGiven = true; t = t.Remove(m.Index, m.Length); }
            else if ((m = Regex.Match(t, @"\s(завтра|tomorrow)(?=[\s,.!?])", O)).Success) { day = now.Date.AddDays(1); dayGiven = true; t = t.Remove(m.Index, m.Length); }
            else if ((m = Regex.Match(t, @"\s(сегодня|today|tonight)(?=[\s,.!?])", O)).Success) { dayGiven = true; t = t.Remove(m.Index, m.Length); }
            else if ((m = Regex.Match(t, @"\s(во?\s+|on\s+)?(понедельник|вторник|среду|сред[ау]|четверг|пятницу|субботу|воскресенье|monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?=[\s,.!?])", O)).Success)
            {
                string w = m.Groups[2].Value.ToLowerInvariant();
                int dow = Array.FindIndex(RuDays, d => w.StartsWith(d));
                if (dow < 0) dow = Array.IndexOf(EnDays, w);
                if (dow >= 0)
                {
                    int add = ((dow - (int)now.DayOfWeek) + 7) % 7;
                    if (add == 0) add = 7;
                    day = now.Date.AddDays(add); dayGiven = true;
                    t = t.Remove(m.Index, m.Length);
                }
            }

            // время: в 18:30 / в 9 / в 9 утра / в 7 вечера / at 6pm / 18.30
            m = Regex.Match(t, @"\s(в|к|at|by)?\s*(\d{1,2})(?:[:.](\d{2}))?\s*(утра|дня|вечера|ночи|am|pm)?(?=[\s,.!?])", O);
            bool timeOk = m.Success && (m.Groups[1].Success || m.Groups[3].Success || m.Groups[4].Success);
            if (timeOk)
            {
                int hh = int.Parse(m.Groups[2].Value), mm = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
                string ap = m.Groups[4].Value.ToLowerInvariant();
                if ((ap is "дня" or "вечера" or "pm") && hh < 12) hh += 12;
                if ((ap is "ночи" or "am") && hh == 12) hh = 0;
                if (hh <= 23 && mm <= 59)
                {
                    var d = day.AddHours(hh).AddMinutes(mm);
                    // «в 9» без «утра» и уже прошло сегодня — значит, вечер или завтра
                    if (!dayGiven && d <= now)
                    {
                        if (ap.Length == 0 && hh < 12 && day.AddHours(hh + 12).AddMinutes(mm) > now) d = d.AddHours(12);
                        else d = d.AddDays(1);
                    }
                    due = d;
                    t = t.Remove(m.Index, m.Length);
                }
            }
            else if (dayGiven) due = day.AddHours(9);   // «завтра купить хлеб» — утром в 9
        }

        string text = Regex.Replace(t, @"\s+", " ").Trim().Trim(',', '-', '—', ' ');
        text = Regex.Replace(text, @"^(напомни(те)?( мне)?|remind me( to)?|не забыть|не забудь)\s+", "", O).Trim();
        if (text.Length > 0) text = char.ToUpper(text[0]) + text[1..];
        return (text, due);
    }

    /// <summary>«в 18:30», «завтра в 9:00», «в пт в 10:00».</summary>
    public static string When(DateTime due, DateTime? nowOpt = null)
    {
        var now = nowOpt ?? DateTime.Now;
        string hm = due.ToString("HH:mm");
        if (due.Date == now.Date) return "в " + hm;
        if (due.Date == now.Date.AddDays(1)) return "завтра в " + hm;
        return due.ToString("ddd d MMM", new CultureInfo("ru-RU")) + " в " + hm;
    }
}
