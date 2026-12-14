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

    static string BrowserName(string w) => w switch
    {
        var x when x.StartsWith("edge") || x.StartsWith("эдж") => "Edge",
        var x when x.StartsWith("яндекс") => "Яндекс",
        var x when x.StartsWith("brave") || x.StartsWith("брейв") => "Brave",
        var x when x.StartsWith("браузер") => null,
        _ => "Chrome",
    };

    static Result English(string t)
    {
        Match m;
        t = Regex.Replace(t, @"^(hey |ok |okay )?(jarvis )?(please |can you |could you )?", "", O).Trim();
        t = Regex.Replace(t, @" please$", "", O);
        if (t.Length == 0) return null;
        if (Regex.IsMatch(t, @"^(next|skip)( track| song| one)?$|^play (the )?next( track| song)?$", O)) return R("Next track", new { @do = "media", cmd = "next" });
        if (Regex.IsMatch(t, @"^(previous|prev|go back|back|last)( track| song| one)?$|^play (the )?previous( track| song)?$", O)) return R("Previous track", new { @do = "media", cmd = "prev" });
        if (Regex.IsMatch(t, @"^(pause|stop)( the)?( music| song| playback)?$", O)) return R("Paused", new { @do = "media", cmd = "pause" });
        if (Regex.IsMatch(t, @"^(play|resume|continue|unpause)( the)?( music| song| playback)?$", O)) return R("Playing", new { @do = "media", cmd = "play" });
        if (Regex.IsMatch(t, @"^(like|i like)( this| it)?( song| track)?$|^(add to )?favorites$", O)) return R("Liked", new { @do = "media", cmd = "like" });
        if (Regex.IsMatch(t, @"^(dislike|i dont like)( this| it)?( song| track)?$", O)) return R("Disliked", new { @do = "media", cmd = "dislike" });
        if (Regex.IsMatch(t, @"^shuffle( on| off)?$", O)) return R("Shuffle", new { @do = "media", cmd = "shuffle" });
        if (Regex.IsMatch(t, @"^(repeat|loop)( on| off| this)?$", O)) return R("Repeat mode", new { @do = "media", cmd = "repeat" });
        if (Regex.IsMatch(t, @"^(restart|start over|from the (beginning|start)|play it again)$", O)) return R("From the start", new { @do = "media", cmd = "seek", to = 0 });
        if ((m = Regex.Match(t, @"^(fast forward|skip ahead|forward|rewind|go back|skip back)( by)?( (\d+) (seconds?|minutes?))?$", O)).Success)
        {
            bool back = m.Groups[1].Value is "rewind" or "go back" or "skip back";
            int secs = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) * (m.Groups[5].Value.StartsWith("min") ? 60 : 1) : 10;
            return R(back ? $"Back {secs} seconds" : $"Forward {secs} seconds", new { @do = "media", cmd = "seek", delta = back ? -secs : secs });
        }
        if (Regex.IsMatch(t, @"^(whats|what is) (playing|this song)|^what song is (this|playing)$", O))
        {
            var md = AppHost.Media;
            return md.HasSession && !string.IsNullOrEmpty(md.Title) ? R($"Now playing {md.Title} by {md.Artist}") : R("Nothing is playing");
        }
        if (Regex.IsMatch(t, @"^(volume up|louder|turn it up|turn up the volume|increase (the )?volume)$", O)) return R("Louder", new { @do = "volume", delta = 15 });
        if (Regex.IsMatch(t, @"^(volume down|quieter|turn it down|turn down the volume|decrease (the )?volume|lower (the )?volume)$", O)) return R("Quieter", new { @do = "volume", delta = -15 });
        if ((m = Regex.Match(t, @"^(set )?(the )?volume( to| at)? (\d+)( percent|%)?$", O)).Success) { int v = Math.Clamp(int.Parse(m.Groups[4].Value), 0, 100); return R($"Volume {v}%", new { @do = "volume", level = v }); }
        if (Regex.IsMatch(t, @"^(max volume|full volume|volume max)$", O)) return R("Volume 100%", new { @do = "volume", level = 100 });
        if (Regex.IsMatch(t, @"^(mute|mute (the )?sound|silence)$", O)) return R("Muted", new { @do = "mute", on = true });
        if (Regex.IsMatch(t, @"^(unmute|unmute (the )?sound|sound on)$", O)) return R("Sound on", new { @do = "mute", on = false });
        if (Regex.IsMatch(t, @"^(mute|turn off) (the )?mic(rophone)?$", O)) return R("Microphone off", new { @do = "mic", on = false });
        if (Regex.IsMatch(t, @"^(unmute|turn on) (the )?mic(rophone)?$", O)) return R("Microphone on", new { @do = "mic", on = true });
        if ((m = Regex.Match(t, @"^(set )?(the )?brightness( to| at)? (\d+)( percent|%)?$", O)).Success) { int b = Math.Clamp(int.Parse(m.Groups[4].Value), 0, 100); return R($"Brightness {b}%", new { @do = "brightness", level = b }); }
        if (Regex.IsMatch(t, @"^(whats the time|what time is it|what is the time|time)$", O)) return R("It's " + DateTime.Now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture));
        if (Regex.IsMatch(t, @"^(whats the date|what is the date|what day is it|whats today|what is today)$", O)) return R("Today is " + DateTime.Now.ToString("dddd, MMMM d", System.Globalization.CultureInfo.InvariantCulture));
        if ((m = Regex.Match(t, @"^(set (a )?)?timer( for)? (\d+) (seconds?|minutes?|hours?)$", O)).Success)
        {
            int n = int.Parse(m.Groups[4].Value); string u = m.Groups[5].Value;
            int minutes = u.StartsWith("hour") ? n * 60 : u.StartsWith("sec") ? Math.Max(1, (int)Math.Ceiling(n / 60.0)) : n;
            return R($"Timer for {minutes} min", new { @do = "timer", minutes, label = "" });
        }
        if (Regex.IsMatch(t, @"^(take a )?screenshot$", O)) return R("Select an area", new { @do = "screenshot" });
        if (Regex.IsMatch(t, @"^lock( the)?( computer| pc| screen)?$", O)) return R("Locking", new { @do = "lock" });
        if (Regex.IsMatch(t, @"^(show (the )?desktop|minimize (all|everything))$", O)) return R("Done", new { @do = "desktop" });
        if (Regex.IsMatch(t, @"^close (this |the )?window$", O)) return R("Closing", new { @do = "close_window" });
        if (Regex.IsMatch(t, @"^(new tab|open (a )?new tab)$", O)) return R("New tab", new { @do = "key", keys = "ctrl+t" });
        if (Regex.IsMatch(t, @"^close (this |the )?tab$", O)) return R("Closing tab", new { @do = "key", keys = "ctrl+w" });
        if ((m = Regex.Match(t, @"^scroll (down|up)$", O)).Success) return R("", new { @do = "scroll", dir = m.Groups[1].Value == "up" ? -1 : 1 });
        if (Regex.IsMatch(t, @"^(press )?enter$", O)) return R("", new { @do = "key", keys = "enter" });
        if ((m = Regex.Match(t, @"^(click|press|tap)( on)?( the)? (.+?)( button)?$", O)).Success) return R("", new { @do = "click", name = m.Groups[4].Value });
        if ((m = Regex.Match(t, @"^(type|write) (.+)$", O)).Success) return R("", new { @do = "type", text = m.Groups[2].Value });
        if ((m = Regex.Match(t, @"^(search|google)( for)? (.+?)( on youtube)?$", O)).Success)
            return m.Groups[4].Success ? R("Searching YouTube", new { @do = "youtube", query = m.Groups[3].Value }) : R("Searching", new { @do = "search", query = m.Groups[3].Value });
        if ((m = Regex.Match(t, @"^(play|find) (.+) on youtube$", O)).Success) return R("Searching YouTube", new { @do = "youtube", query = m.Groups[2].Value });
        if ((m = Regex.Match(t, @"^find (my )?(file|folder|document) (.+)$", O)).Success) return R("", new { @do = "find", query = m.Groups[3].Value });
        if ((m = Regex.Match(t, @"^(open|show)( my| the)? (downloads|documents|desktop|pictures|photos|videos|music|recycle bin|this pc|file explorer|explorer)( folder)?$", O)).Success)
        {
            string w = m.Groups[3].Value switch { "photos" => "pictures", "recycle bin" => "корзину", "this pc" or "file explorer" or "explorer" => "этот компьютер", var x => x };
            return R("", new { @do = "open", what = w, folder = true });
        }
        if ((m = Regex.Match(t, @"^open (the )?(folder|file) (.+)$", O)).Success) return R("", new { @do = "open", what = m.Groups[3].Value, folder = m.Groups[2].Value == "folder" });
        if ((m = Regex.Match(t, @"^(open|launch|start) (chrome|edge|brave)( with| in)? (profile|account) (.+)$", O)).Success)
            return R("", new { @do = "browser_profile", name = m.Groups[5].Value, browser = m.Groups[2].Value switch { "edge" => "Edge", "brave" => "Brave", _ => "Chrome" } });
        if ((m = Regex.Match(t, @"^(open|launch|start) (chrome|edge|brave|(the )?browser)$", O)).Success)
            return R("", new { @do = "browser_open", browser = m.Groups[2].Value switch { "edge" => "Edge", "brave" => "Brave", "chrome" => "Chrome", _ => null } });
        if ((m = Regex.Match(t, @"^(log ?in|sign in|switch)( to)? steam (as|to|account) (.+)$", O)).Success) return R("", new { @do = "steam_account", name = m.Groups[4].Value });
        if ((m = Regex.Match(t, @"^(open|show)( the)? steam (library|friends|downloads|store)$", O)).Success)
            return R("Opening Steam", new { @do = "open_url", url = m.Groups[3].Value switch { "library" => "steam://open/games", "friends" => "steam://open/friends", "downloads" => "steam://open/downloads", _ => "steam://store" } });
        if (Regex.IsMatch(t, @"^(open|launch|start) steam$", O)) return R("", new { @do = "steam_open" });
        if ((m = Regex.Match(t, @"^(open|launch|start|run) (.+)$", O)).Success)
        {
            string what = m.Groups[2].Value.Trim();
            foreach (var (p, url, name) in Sites)
                if (Regex.IsMatch(what, "^(" + p + ")", O)) return R("Opening " + name, new { @do = "open_url", url });
            var hit = Launcher.Search(what, 3).FirstOrDefault(i => i.Kind == "app");
            if (hit != null) return R("Opening " + hit.Name, new { @do = "open_app", name = hit.Name });
        }
        return null;
    }

    static string J(object o) => JsonSerializer.Serialize(o);
    static Result R(string say, params object[] actions) => new(say, J(actions));

    public static Result Match(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        // убираем обращение и вежливость: «Джарвис, пожалуйста, открой…»
        string t = Regex.Replace(text.ToLowerInvariant().Replace('ё', 'е').Replace("'", "").Replace("’", ""), @"(?<!\p{L})(джарвис|жарвис|джарвиз|jarvis|пожалуйста|please|мне|ка|давай)(?!\p{L})", " ", O);
        t = Regex.Replace(t, @"[^\p{L}\p{N}%+\- ]", " ");
        t = Regex.Replace(t, @"\s+", " ").Trim();
        if (t.Length == 0) return null;
        Match m;

        // ---- сценарии: «режим игры», «создай режим работа открой почту потом громкость 30»
        if ((m = Regex.Match(t, @"^(создай|сделай|запомни|create|make)( новый| new)? (режим|сценарий|mode|scenario) (\S+?)( из| это| is)? (.+)$", O)).Success)
            return R("", new { @do = "scenario_create", name = m.Groups[4].Value, steps = text.Contains(':') ? text[(text.IndexOf(':') + 1)..] : m.Groups[6].Value });
        var sc = Scenarios.Find(t);
        if (sc != null) return R("", new { @do = "scenario", name = sc.Name });

        // ---- напоминания: «напомни через 30 минут позвонить маме», «remind me tomorrow at 9 to call John»
        if (Regex.IsMatch(t, @"^(напомни(те)?|поставь напоминание|запиши|заметка|remind me|note)\b", O))
        {
            var (txt, due) = ReminderParser.Parse(text);
            txt = Regex.Replace(txt, @"^(поставь напоминание|запиши|заметка|note)\s*", "", O).Trim();
            if (txt.Length > 0) txt = char.ToUpper(txt[0]) + txt[1..];
            if (txt.Length == 0 || Regex.IsMatch(t, @"^(напомни(те)?|remind me|запиши|заметка|note)$", O)) return R("Что напомнить?");
            if (due == null) return R("Записал в дела: " + txt, new { @do = "remind", text = txt });
            return R("Напомню " + ReminderParser.When(due.Value) + ": " + txt, new { @do = "remind", text = txt, due = due.Value.ToString("o") });
        }

        // ---- не беспокоить
        if (Regex.IsMatch(t, @"^((включи|поставь) )?(режим )?не беспокоить$|^((turn on|enable) )?do not disturb( on)?$", O)) return R("Не беспокою — уведомления только в журнал", new { @do = "dnd", on = true });
        if (Regex.IsMatch(t, @"^(выключи|отключи|сними|убери) (режим )?не беспокоить$|^(беспокоить можно|можно беспокоить)$|^(turn off|disable) do not disturb$|^do not disturb off$", O)) return R("Уведомления снова показываю", new { @do = "dnd", on = false });

        // ---- English
        if (Regex.IsMatch(t, @"^[a-z0-9 %+\-]+$", O))
        {
            var en = English(t);
            if (en != null) return en;
        }

        // ---- музыка
        if (Regex.IsMatch(t, @"^(перемешай|вперемешку|включи перемешивание|случайный порядок)$", O)) return R("Перемешиваю", new { @do = "media", cmd = "shuffle" });
        if (Regex.IsMatch(t, @"^(повтор|повторяй|на повтор|поставь на повтор|включи повтор)$", O)) return R("Режим повтора", new { @do = "media", cmd = "repeat" });
        if (Regex.IsMatch(t, @"^(громкость )?(на )?(полную|максимум)$|^максимальная громкость$", O)) return R("Громкость 100%", new { @do = "volume", level = 100 });
        if (Regex.IsMatch(t, @"^(заново|еще раз)$", O)) return R("С начала", new { @do = "media", cmd = "seek", to = 0 });

        // ---- перемотка
        if (Regex.IsMatch(t, @"^((перемотай|включи|поставь|верни)( трек| песню)? (на |в )?начало|с начала|сначала)$", O)) return R("С начала", new { @do = "media", cmd = "seek", to = 0 });
        if ((m = Regex.Match(t, @"^(перемотай|промотай|поставь|включи) (на |с )?(\d{1,2})[ :](\d{2})$", O)).Success)
        {
            int to = int.Parse(m.Groups[3].Value) * 60 + int.Parse(m.Groups[4].Value);
            return R("", new { @do = "media", cmd = "seek", to });
        }
        if ((m = Regex.Match(t, @"^(перемотай|промотай|мотни|отмотай|прокрути|перемотка)( трек| песню)?( вперед| назад)?( на)?( (.+?) ?(секунд\w*|сек|минут\w*|минуту))?( вперед| назад)?$", O)).Success)
        {
            bool back = m.Groups[1].Value == "отмотай" || m.Groups[3].Value.Contains("назад") || m.Groups[8].Value.Contains("назад");
            int secs = 10;
            if (m.Groups[5].Success)
            {
                string unit = m.Groups[7].Value;
                int k = Num(m.Groups[6].Value + " ") ?? (unit.StartsWith("мин") ? 1 : 10);
                secs = unit.StartsWith("мин") ? k * 60 : k;
            }
            return R(back ? $"Назад на {secs} с" : $"Вперёд на {secs} с", new { @do = "media", cmd = "seek", delta = back ? -secs : secs });
        }

        if (Regex.IsMatch(t, @"^(следующ\w*( трек| песн\w*)?|дальше|переключи( трек| песн\w*)?|скип|next|некст|пропусти( трек| песн\w*)?|другую( песню)?|другой трек|включи (другую|следующ\w*)( песню| трек)?)$", O)) return R("Следующий трек", new { @do = "media", cmd = "next" });
        if (Regex.IsMatch(t, @"^(предыдущ\w*( трек| песн\w*)?|назад|верни( трек| песн\w*)?|вернись|прошл\w+( трек| песн\w*)?|включи (предыдущ|прошл)\w*( трек| песн\w*)?)$", O)) return R("Предыдущий трек", new { @do = "media", cmd = "prev" });
        if (Regex.IsMatch(t, @"^(пауза|стоп|стой|замри|останови\w*( музыку)?|поставь на паузу|хватит|выключи музыку)$", O)) return R("Пауза", new { @do = "media", cmd = "pause" });
        if (Regex.IsMatch(t, @"^(играй|играть|плей|продолжи\w*|включи музыку|включи|play|воспроизвед\w+|сними с паузы)$", O)) return R("Продолжаю", new { @do = "media", cmd = "play" });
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
        if ((m = Regex.Match(t, @"^(открой|покажи) (буфер( обмена)?|виджеты|музыку|быстрый запуск|систему|уведомления|агентов|чат|ии чат|дела|заметки)$", O)).Success)
        {
            string tab = m.Groups[2].Value switch { var s when s.StartsWith("буфер") => "clipboard", "виджеты" => "widgets", "музыку" => "music", "быстрый запуск" => "launcher", "систему" => "system", "уведомления" => "alerts", "чат" or "ии чат" => "chat", "дела" or "заметки" => "widgets", _ => "agents" };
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
        if ((m = Regex.Match(t, @"^(найди|загугли|поищи|погугли|найди в интернете)( в интернете| в гугле)? (?!(мой |мою |мои )?(файл|папк|документ|фото|видео))(.+)$", O)).Success)
            return R("Ищу", new { @do = "search", query = m.Groups[5].Value });

        // ---- ответ на вопрос Джарвиса «какой профиль / какой аккаунт / какой файл»
        if ((m = Regex.Match(t, @"^(открой |давай |запусти )?(перв|втор|трет|четверт|пят|1|2|3|4|5)\w*( файл| папку| вариант| пункт)?$", O)).Success && Jarvis.LastFound.Count > 0)
        {
            string w = m.Groups[2].Value;
            int idx = w switch { "перв" or "1" => 0, "втор" or "2" => 1, "трет" or "3" => 2, "четверт" or "4" => 3, _ => 4 };
            return R("Открываю", new { @do = "open_found", index = idx });
        }

        // ---- Steam: войти под другим аккаунтом
        if ((m = Regex.Match(t, @"^(зайди|войди|залогинься|открой|запусти|переключи\w*)( в| на)? (стим|steam)( аккаунт| профиль)? (под|на|в|с)( аккаунт\w*| профил\w*| учетк\w*)? (?!библиотек|друз|загрузк|магазин|игр|главн)(.+)$", O)).Success)
            return R("", new { @do = "steam_account", name = m.Groups[7].Value });
        if ((m = Regex.Match(t, @"^(переключи|смени|поменяй) (аккаунт|профиль|учетку) (в |на )?(стим\w*|steam) (на )?(.+)$", O)).Success)
            return R("", new { @do = "steam_account", name = m.Groups[6].Value });
        if (Regex.IsMatch(t, @"^(открой|запусти|включи) (стим|steam)$", O)) return R("", new { @do = "steam_open" });

        // ---- браузер в нужном профиле
        const string Br = @"(хром|chrome|гугл хром|браузер|edge|эдж|яндекс браузер|яндекс|brave|брейв)";
        if ((m = Regex.Match(t, @"^(открой|запусти|включи) " + Br + @" (в |на |с )?(профил\w*|аккаунт\w*|пользовател\w*) (.+)$", O)).Success)
            return R("", new { @do = "browser_profile", name = m.Groups[5].Value, browser = BrowserName(m.Groups[2].Value) });
        if ((m = Regex.Match(t, @"^(открой|запусти) (профил\w*|аккаунт\w*) (.+?) (в|на) " + Br + @"\w*$", O)).Success)
            return R("", new { @do = "browser_profile", name = m.Groups[3].Value, browser = BrowserName(m.Groups[5].Value) });
        if ((m = Regex.Match(t, @"^(открой|запусти|включи) " + Br + "$", O)).Success)
            return R("", new { @do = "browser_open", browser = BrowserName(m.Groups[2].Value) });

        // ---- файлы и папки
        if ((m = Regex.Match(t, @"^(найди|поищи|где) (мой |мою |мои )?(файл\w*|папк\w*|документ\w*|фото\w*|видео) (.+)$", O)).Success)
            return R("", new { @do = "find", query = m.Groups[4].Value });
        if ((m = Regex.Match(t, @"^(открой|покажи|зайди в) (папку|файл|документ) (.+)$", O)).Success)
            return R("", new { @do = "open", what = m.Groups[3].Value, folder = m.Groups[2].Value == "папку" });
        if ((m = Regex.Match(t, @"^(открой|покажи|зайди в) (мои |мой )?(загрузки|скачанное|скачанные|документы|рабочий стол|изображения|картинки|фотографии|видео|музыку|скриншоты|корзину|этот компьютер|мой компьютер|компьютер|проводник|диск \S)$", O)).Success)
            return R("", new { @do = "open", what = m.Groups[3].Value == "проводник" ? "этот компьютер" : m.Groups[3].Value, folder = true });

        // ---- нажать, листать, клавиши — в активном окне
        if ((m = Regex.Match(t, @"^(прокрути|листай|пролистай|скролл\w*|мотай)( страницу)? (вниз|вверх|ниже|выше)( еще)?$", O)).Success)
            return R("", new { @do = "scroll", dir = m.Groups[3].Value.StartsWith("вв") || m.Groups[3].Value == "выше" ? -1 : 1 });
        if (Regex.IsMatch(t, @"^(нажми )?(энтер|enter|ввод)$", O)) return R("", new { @do = "key", keys = "enter" });
        if (Regex.IsMatch(t, @"^(нажми )?(эскейп|escape|esc|отмена)$", O)) return R("", new { @do = "key", keys = "esc" });
        if (Regex.IsMatch(t, @"^(открой )?нов\w+ вкладк\w*$", O)) return R("Новая вкладка", new { @do = "key", keys = "ctrl+t" });
        if (Regex.IsMatch(t, @"^(закрой|закрыть) вкладк\w*$", O)) return R("Закрываю вкладку", new { @do = "key", keys = "ctrl+w" });
        if (Regex.IsMatch(t, @"^(следующ\w+|соседн\w+) вкладк\w*$", O)) return R("", new { @do = "key", keys = "ctrl+tab" });
        if (Regex.IsMatch(t, @"^(предыдущ\w+) вкладк\w*$", O)) return R("", new { @do = "key", keys = "ctrl+shift+tab" });
        if (Regex.IsMatch(t, @"^(обнови|перезагрузи) (страницу|вкладку)$", O)) return R("Обновляю", new { @do = "key", keys = "f5" });
        if (Regex.IsMatch(t, @"^(вернись|назад на страницу|страница назад)$", O)) return R("", new { @do = "key", keys = "alt+left" });
        if (Regex.IsMatch(t, @"^(переключи окно|другое окно|предыдущее окно)$", O)) return R("", new { @do = "key", keys = "alt+tab" });
        if (Regex.IsMatch(t, @"^(на весь экран|полный экран|разверни окно)$", O)) return R("", new { @do = "key", keys = "f11" });
        if ((m = Regex.Match(t, @"^(нажми|кликни|щелкни|тыкни)( на)?( кнопку)? (.+)$", O)).Success)
            return R("", new { @do = "click", name = m.Groups[4].Value });
        if ((m = Regex.Match(t, @"^(напиши|напечатай|введи) (.+)$", O)).Success)
            return R("", new { @do = "type", text = m.Groups[2].Value });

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
