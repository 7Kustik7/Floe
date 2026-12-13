using System.Text.Json;
using System.Text.RegularExpressions;

namespace MyNotch.Core;

/// <summary>
/// Быстрые команды Джарвиса: распознаются прямо в Floe, без ИИ — выполняются мгновенно и не тратят лимиты.
/// Всё, что сюда не подошло, уходит умному режиму (Gemini/Groq).
/// </summary>
public static class LocalCommands
{
    public sealed record Result(string Say, string ActionsJson);

    static readonly RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    static readonly Dictionary<string, int> Nums = new()
    {
        ["ноль"] = 0, ["один"] = 1, ["одну"] = 1, ["одна"] = 1, ["две"] = 2, ["два"] = 2, ["три"] = 3, ["четыре"] = 4, ["пять"] = 5, ["шесть"] = 6,
        ["семь"] = 7, ["восемь"] = 8, ["девять"] = 9, ["десять"] = 10, ["пятнадцать"] = 15, ["двадцать"] = 20, ["двадцать пять"] = 25, ["тридцать"] = 30,
        ["сорок"] = 40, ["сорок пять"] = 45, ["пятьдесят"] = 50, ["шестьдесят"] = 60, ["семьдесят"] = 70, ["восемьдесят"] = 80, ["девяносто"] = 90,
        ["сто"] = 100, ["максимум"] = 100, ["полную"] = 100, ["половину"] = 50, ["полчаса"] = 30, ["час"] = 60,
    };

    static int? Num(string s)
    {
        var m = Regex.Match(s, @"\d+");
        if (m.Success) return int.Parse(m.Value);
        foreach (var kv in Nums.OrderByDescending(k => k.Key.Length))
            if (Regex.IsMatch(s, $@"(?<!\p{{L}}){kv.Key}(?!\p{{L}})", O)) return kv.Value;
        return null;
    }

    static readonly (string pattern, string url, string name)[] Sites =
    {
        ("ютуб|youtube", "https://www.youtube.com", "YouTube"),
        ("вконтакте|вк\b|vk\b", "https://vk.com", "ВКонтакте"),
        ("инстаграм|instagram", "https://www.instagram.com", "Instagram"),
        ("гугл|google", "https://www.google.com", "Google"),
        ("почт[ау]|gmail|джимейл", "https://mail.google.com", "почту"),
        ("яндекс музык|yandex music", "https://music.yandex.ru", "Яндекс Музыку"),
        ("чат ?gpt|чатгпт", "https://chatgpt.com", "ChatGPT"),
        ("переводчик|translate", "https://translate.google.com", "переводчик"),
        ("карты|карту", "https://yandex.uz/maps", "карты"),
    };

    static string J(object o) => JsonSerializer.Serialize(o);
    static Result R(string say, params object[] actions) => new(say, J(actions));

    public static Result Match(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        // убираем обращение и вежливость: «Джарвис, пожалуйста, открой…»
        string t = Regex.Replace(text.ToLowerInvariant().Replace('ё', 'е'), @"(?<!\p{L})(джарвис|жарвис|джарвиз|jarvis|пожалуйста|please|мне|ка|давай)(?!\p{L})", " ", O);
        t = Regex.Replace(t, @"[^\p{L}\p{N}%+\- ]", " ");
        t = Regex.Replace(t, @"\s+", " ").Trim();
        if (t.Length == 0) return null;
        Match m;

        // ---- музыка
        if (Regex.IsMatch(t, @"^(следующ\w*( трек| песн\w*)?|дальше|переключи( трек| песн\w*)?|скип|next)$", O)) return R("Следующий трек", new { @do = "media", cmd = "next" });
        if (Regex.IsMatch(t, @"^(предыдущ\w*( трек| песн\w*)?|назад|верни( трек| песн\w*)?|прошл\w+ (трек|песн\w*))$", O)) return R("Предыдущий трек", new { @do = "media", cmd = "prev" });
        if (Regex.IsMatch(t, @"^(пауза|стоп|останови\w*( музыку)?|поставь на паузу|хватит|выключи музыку)$", O)) return R("Пауза", new { @do = "media", cmd = "pause" });
        if (Regex.IsMatch(t, @"^(играй|продолжи\w*|включи музыку|play|воспроизвед\w+|сними с паузы)$", O)) return R("Продолжаю", new { @do = "media", cmd = "play" });
        if (Regex.IsMatch(t, @"^(лайк|нравится|мне нравится|поставь лайк|в избранное|лайкни)$", O)) return R("Лайк поставлен", new { @do = "media", cmd = "like" });
        if (Regex.IsMatch(t, @"^(дизлайк|не нравится|поставь дизлайк|убери (этот )?трек)$", O)) return R("Убираю", new { @do = "media", cmd = "dislike" });
        if (Regex.IsMatch(t, @"(что|какая) (сейчас )?(играет|за песня|песня)", O))
        {
            var md = AppHost.Media;
            return md.HasSession && !string.IsNullOrEmpty(md.Title) ? R($"Сейчас играет «{md.Title}» — {md.Artist}") : R("Сейчас ничего не играет");
        }

        // ---- звук
        if (Regex.IsMatch(t, @"^(выключи звук|без звука|замолчи|mute|отключи звук)$", O)) return R("Звук выключен", new { @do = "mute", on = true });
        if (Regex.IsMatch(t, @"^(включи звук|верни звук|unmute)$", O)) return R("Звук включён", new { @do = "mute", on = false });
        if ((m = Regex.Match(t, @"^(громкость|звук|сделай звук|поставь громкость)( на)? (.+?)( процент\w*|%)?$", O)).Success && Num(m.Groups[3].Value) is int vol)
            return R($"Громкость {Math.Clamp(vol, 0, 100)}%", new { @do = "volume", level = Math.Clamp(vol, 0, 100) });
        if (Regex.IsMatch(t, @"^(сделай )?(по)?громче( еще)?$|^прибав\w+( звук)?$|^увеличь (звук|громкость)$", O)) return R("Громче", new { @do = "volume", delta = 15 });
        if (Regex.IsMatch(t, @"^(сделай )?(по)?тише( еще)?$|^убав\w+( звук)?$|^уменьши (звук|громкость)$", O)) return R("Тише", new { @do = "volume", delta = -15 });

        // ---- микрофон, яркость
        if (Regex.IsMatch(t, @"^(выключи|отключи|заглуши) микрофон$", O)) return R("Микрофон выключен", new { @do = "mic", on = false });
        if (Regex.IsMatch(t, @"^(включи) микрофон$", O)) return R("Микрофон включён", new { @do = "mic", on = true });
        if ((m = Regex.Match(t, @"^яркость( на)? (.+?)( процент\w*|%)?$", O)).Success && Num(m.Groups[2].Value) is int br)
            return R($"Яркость {Math.Clamp(br, 0, 100)}%", new { @do = "brightness", level = Math.Clamp(br, 0, 100) });
        if (Regex.IsMatch(t, @"^(сделай )?(по)?ярче$", O)) return R("Ярче", new { @do = "brightness", level = 90 });
        if (Regex.IsMatch(t, @"^(сделай )?(по)?темнее$", O)) return R("Темнее", new { @do = "brightness", level = 35 });

        // ---- окна и система
        if (Regex.IsMatch(t, @"(скриншот|снимок экрана|сфоткай экран|заскринь)", O)) return R("Выделите область", new { @do = "screenshot" });
        if (Regex.IsMatch(t, @"^(заблокируй|блокировка|заблокировать)( компьютер| пк| экран)?$", O)) return R("Блокирую", new { @do = "lock" });
        if (Regex.IsMatch(t, @"^(выключи|погаси) (экран|монитор)$", O)) return R("Выключаю экран", new { @do = "screen_off" });
        if (Regex.IsMatch(t, @"^(сверни все|сверни окна|покажи рабочий стол|рабочий стол)$", O)) return R("Сворачиваю", new { @do = "desktop" });
        if (Regex.IsMatch(t, @"^(закрой|закрыть) (это )?(окно|это|его)$", O)) return R("Закрываю", new { @do = "close_window" });
        if ((m = Regex.Match(t, @"^(открой|покажи) (буфер( обмена)?|виджеты|музыку|быстрый запуск|систему|уведомления|агентов)$", O)).Success)
        {
            string tab = m.Groups[2].Value switch { var s when s.StartsWith("буфер") => "clipboard", "виджеты" => "widgets", "музыку" => "music", "быстрый запуск" => "launcher", "систему" => "system", "уведомления" => "alerts", _ => "agents" };
            return R("Открываю", new { @do = "island", tab });
        }

        // ---- время, дата, погода
        if (Regex.IsMatch(t, @"(сколько (сейчас )?времени|который (сейчас )?час|время сейчас|сколько время)", O))
            return R("Сейчас " + DateTime.Now.ToString("H:mm"));
        if (Regex.IsMatch(t, @"(какое (сегодня )?число|какой (сегодня )?день|какая (сегодня )?дата)", O))
            return R("Сегодня " + DateTime.Now.ToString("dddd, d MMMM", new System.Globalization.CultureInfo("ru-RU")));
        if (Regex.IsMatch(t, @"(какая )?погода|холодно ли|сколько градусов", O) && t.Split(' ').Length <= 5)
        {
            var w = AppHost.Weather;
            if (w != null && w.Ok) return R($"{w.City}: {Math.Round(w.Temp)} градусов, {w.Text.ToLowerInvariant()}, ощущается как {Math.Round(w.Feels)}");
        }

        // ---- таймер
        if ((m = Regex.Match(t, @"(таймер|напомни|засеки)\w*( на| через)? (.+?) (секунд\w*|минут\w*|час\w*)", O)).Success && Num(m.Groups[3].Value + " ") is int n)
        {
            string unit = m.Groups[4].Value;
            int minutes = unit.StartsWith("час") ? n * 60 : unit.StartsWith("секунд") ? Math.Max(1, (int)Math.Ceiling(n / 60.0)) : n;
            string label = Regex.Match(t, @"(про|чтобы|что) (.+)$", O) is { Success: true } lm ? lm.Groups[2].Value : "";
            return R($"Таймер на {minutes} мин", new { @do = "timer", minutes, label });
        }
        if ((m = Regex.Match(t, @"^(таймер|засеки) (полчаса|час)$", O)).Success)
            return R(m.Groups[2].Value == "час" ? "Таймер на час" : "Таймер на полчаса", new { @do = "timer", minutes = m.Groups[2].Value == "час" ? 60 : 30, label = "" });

        // ---- поиск
        if ((m = Regex.Match(t, @"^(найди|включи|поставь|открой) на (ютубе|youtube) (.+)$", O)).Success || (m = Regex.Match(t, @"^(ютуб|youtube) (.+)$", O)).Success)
        {
            string q = m.Groups[m.Groups.Count - 1].Value;
            return R("Ищу на YouTube", new { @do = "youtube", query = q });
        }
        if ((m = Regex.Match(t, @"^(найди|загугли|поищи|погугли|найди в интернете)( в интернете| в гугле)? (.+)$", O)).Success)
            return R("Ищу", new { @do = "search", query = m.Groups[3].Value });

        // ---- Steam, Discord и настройки Windows — сразу в нужный раздел
        if (Regex.IsMatch(t, @"(стим|steam)", O) && Regex.IsMatch(t, @"^(открой|покажи|запусти|зайди)", O))
        {
            if (Regex.IsMatch(t, @"библиотек|игры|мои игры", O)) return R("Открываю библиотеку Steam", new { @do = "open_url", url = "steam://open/games" });
            if (Regex.IsMatch(t, @"друз|друг", O)) return R("Открываю друзей в Steam", new { @do = "open_url", url = "steam://open/friends" });
            if (Regex.IsMatch(t, @"загрузк|скачиван", O)) return R("Открываю загрузки Steam", new { @do = "open_url", url = "steam://open/downloads" });
            if (Regex.IsMatch(t, @"магазин|стор|store", O)) return R("Открываю магазин Steam", new { @do = "open_url", url = "steam://store" });
            return R("Открываю Steam", new { @do = "open_url", url = "steam://open/main" });
        }
        if ((m = Regex.Match(t, @"^(открой|покажи) (настройки|параметры)( windows| виндовс)?( (звука|звук|экрана|экран|дисплея|блютуз|bluetooth|wi fi|вайфай|wifi|сети|обои|фона|приложений|программ))?$", O)).Success)
        {
            string sec = m.Groups[5].Value;
            string url = sec switch
            {
                var x when x.StartsWith("звук") => "ms-settings:sound",
                var x when x.StartsWith("экран") || x.StartsWith("диспле") => "ms-settings:display",
                var x when x.StartsWith("блю") || x == "bluetooth" => "ms-settings:bluetooth",
                var x when x.Contains("fi") || x.StartsWith("вай") || x.StartsWith("сет") => "ms-settings:network-wifi",
                var x when x.StartsWith("обо") || x.StartsWith("фон") => "ms-settings:personalization-background",
                var x when x.StartsWith("прилож") || x.StartsWith("програм") => "ms-settings:appsfeatures",
                _ => "ms-settings:"
            };
            return R("Открываю настройки", new { @do = "open_url", url });
        }
        if (Regex.IsMatch(t, @"^(открой|запусти) (дискорд|discord)$", O)) return R("Открываю Discord", new { @do = "open_app", name = "Discord" });

        // ---- открыть сайт или программу
        if ((m = Regex.Match(t, @"^(открой|запусти|включи|открыть|запустить) (.+)$", O)).Success)
        {
            string what = m.Groups[2].Value.Trim();
            foreach (var (p, url, name) in Sites)
                if (Regex.IsMatch(what, "^(" + p + ")", O)) return R("Открываю " + name, new { @do = "open_url", url });
            var hit = Launcher.Search(what, 3).FirstOrDefault(i => i.Kind == "app");
            if (hit != null) return R("Открываю " + hit.Name, new { @do = "open_app", name = hit.Name });
            return null;   // не нашли программу — пусть ИИ разберётся
        }
        return null;
    }
}
