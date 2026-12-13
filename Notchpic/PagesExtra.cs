using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Страницы: обои, стриминг, игры, ИИ-агенты, телефон, лёгкая привязка окон.</summary>
public sealed partial class MainWindow
{
    readonly TextField geminiField = new() { Placeholder = "Вставьте ключ Gemini (AQ.… или AIza…)" };
    readonly TextField groqField = new() { Placeholder = "Вставьте ключ Groq (начинается с gsk_…)" };

    // ======================= Джарвис =======================
    void PageJarvis()
    {
        Header("Джарвис");
        Note("Голосовой помощник: скажите «Джарвис» — и попросите что угодно. «Открой Chrome», «сделай потише», «следующий трек», «поставь таймер на 10 минут», «что такое метафора?». Отвечает голосом, а на островке видно, что он слушает и думает.");
        RowToggle("jon", "Джарвис", "Включить голосового помощника", S.Jarvis, v => S.Jarvis = v);
        RowSeg("jwake", "Как позвать", "«Слово» — микрофон слушает постоянно (около 100–150 МБ памяти на распознавание). «Только клавиша» с ключом ИИ — лёгкий режим, память почти не нужна", new[] { "Слово «Джарвис»", "Только клавиша" }, S.JarvisWake, i => S.JarvisWake = i, 380);
        RowKey("kjarvis", "Позвать Джарвиса", S.KeyJarvis, k => S.KeyJarvis = k);
        RowToggle("jnoname", "Команды без имени", "Как у Алисы, без «Джарвис»: «играй», «стоп», «дальше», «прошлый трек», «заново», «перемотай», «громче», «тише», «на полную», «лайк», «перемешай», «что играет». Срабатывает только на короткую фразу целиком", S.JarvisNoName, v => S.JarvisNoName = v);
        Row("Проверить", "Floe начнёт слушать — скажите что-нибудь", 150, 34, r => Button(pc, "jtest", r, "Слушать", () => { Changed(); Bridge.Send(Bridge.JarvisListen); }, true, "\uE720"));

        Note("Слово «Джарвис» и быстрые команды распознаются прямо на компьютере, без интернета. При первом включении Floe один раз скачает модель распознавания речи (45 МБ).");
        Group("Быстрые команды — мгновенно, без ИИ");
        Note("«открой Chrome / YouTube / почту», «открой библиотеку / друзей / загрузки Steam», «открой настройки звука», «следующий трек», «пауза», «играй», «лайк», «дизлайк», «что играет», «громче», «тише», «громкость 30», «выключи звук», «яркость 50», «выключи микрофон», «таймер на 10 минут», «который час», «какое число», «какая погода», «найди …», «найди на ютубе …», «скриншот», «сверни всё», «закрой окно», «заблокируй компьютер», «открой буфер обмена», «открой загрузки / документы / диск D», «открой папку …», «открой файл …», «найди файл …» → «открой второй», «открой Chrome профиль Работа», «зайди в Steam под …», «нажми Отправить», «листай вниз», «новая вкладка», «нажми энтер». Всё остальное — вопросы и сложные просьбы — уходит ИИ.");
        Group("Мозг — бесплатный ключ ИИ");
        Note("Чтобы Джарвис понимал речь и отвечал, нужен ключ одного из сервисов. Оба дают бесплатный ключ. Хватит любого; если есть оба — второй станет запасным.");
        RowSeg("jprov", "Основной", null, new[] { "Gemini (Google)", "Groq" }, S.AiProvider, i => S.AiProvider = i, 330);
        KeyRows("gem", "Gemini", "Хорошо понимает русский и сразу слышит голос. На бесплатном уровне Google может использовать запросы для улучшения своих сервисов.",
            "https://aistudio.google.com/apikey", geminiField, () => S.GeminiKey, v => S.GeminiKey = v, @"^(AIza|AQ\.)[0-9A-Za-z_\-\.]{20,}$");
        KeyRows("grq", "Groq", "Очень быстрый, бесплатно без банковской карты. Речь распознаёт Whisper.",
            "https://console.groq.com/keys", groqField, () => S.GroqKey, v => S.GroqKey = v, @"^gsk_[0-9A-Za-z_\-]{20,}$");

        Group("Голос");
        RowToggle("jspeak", "Отвечать голосом", "Иначе — только текст на островке", S.JarvisSpeak, v => S.JarvisSpeak = v);
        {
            string[] ids = { "dmitri", "denis", "ruslan", "irina", "windows" };
            int cur = Math.Max(0, Array.IndexOf(ids, S.JarvisVoice));
            RowSeg("jvoice", "Голос", "Нейроголоса работают на компьютере без интернета — Floe один раз скачает голос (~85 МБ)", new[] { "Дмитрий", "Денис", "Руслан", "Ирина", "Windows" }, cur, i => S.JarvisVoice = ids[i], 430);
            if (S.JarvisVoice == "windows")
                RowSeg("jmale", "Голос Windows", "Если русского нет — Параметры → Время и язык → Речь → Добавить голоса", new[] { "Мужской", "Женский" }, S.JarvisMale ? 0 : 1, i => S.JarvisMale = i == 0, 260);
        }
        Group("Разговор");
        {
            int[] secs = { 0, 3, 5, 8, 15 };
            int cur = Array.IndexOf(secs, S.JarvisFollow); if (cur < 0) cur = 2;
            RowSeg("jfollow", "Ждать продолжения", "Как Алиса: после ответа Джарвис ещё немного слушает — можно сказать следующую просьбу без «Джарвис»", new[] { "Нет", "3 с", "5 с", "8 с", "15 с" }, cur, i => S.JarvisFollow = secs[i], 330);
        }
        RowToggle("jask", "Спрашивать профиль", "«Открой Chrome» или «открой Steam» — если профилей или аккаунтов несколько, Джарвис спросит, какой", S.JarvisAskProfile, v => S.JarvisAskProfile = v);
        RowToggle("jchime", "Звук, когда начинает слушать", null, S.JarvisChime, v => S.JarvisChime = v);
        RowToggle("jeng", "Понимать английский", "«Jarvis, next track», «open Chrome», «set a timer for 5 minutes». Английскую речь распознаёт облако — нужен ключ ИИ. Выключите, если русские фразы путаются", S.JarvisEnglish, v => S.JarvisEnglish = v);
        ScenarioRows();
        PorcupineRows();
        Note("Щелчок по островку, пока Джарвис говорит, — замолчать. Опасных действий (удалить файлы, выключить компьютер) он не выполняет.");
    }

    void KeyRows(string id, string name, string desc, string url, TextField f, Func<string> get, Action<string> set, string pattern)
    {
        bool has = !string.IsNullOrEmpty(get());
        if (has)
        {
            string k = get();
            Row(name + " — ключ сохранён", "…" + (k.Length > 6 ? k[^6..] : k), 150, 34, r => Button(pc, id + "del", r, "Убрать", () => { set(""); Changed(); }));
            return;
        }
        Row(name, desc, 170, 34, r => Button(pc, id + "get", r, "Получить ключ", () => { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }, true));
        void Save()
        {
            string v = f.Text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(v, pattern)) { keyError = id; Invalidate(); return; }
            keyError = null; set(v); f.Text = ""; f.Caret = 0; Changed();
        }
        f.Submit = Save;
        Row("Ключ " + name, null, 330, 36, r =>
        {
            Field(pc, id + "fld", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), f);
            Button(pc, id + "sv", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "Сохранить", Save, true);
        });
        if (keyError == id) Note("Это не похоже на ключ " + name + " — скопируйте его целиком.");
    }
    string keyError;

    readonly TextField ymField = new() { Placeholder = "Вставьте сюда адрес страницы после входа" };
    const string YmAuthUrl = "https://oauth.yandex.ru/authorize?response_type=token&client_id=23cabbbdc6cd418abb4b39c32c41195d";

    // ======================= Яндекс Музыка (на странице «Вырез и островок») =======================
    void YandexMusicRows()
    {
        Group("Яндекс Музыка");
        bool has = !string.IsNullOrEmpty(S.YmToken);
        Note(has
            ? "Вход выполнен: ♥ и 👎 работают, даже когда окно Яндекс Музыки свёрнуто или закрыто другими окнами."
            : "Чтобы ♥ и 👎 на островке и в пульте работали, даже когда окно с музыкой свёрнуто, войдите в Яндекс. Без входа Floe нажимает кнопки прямо в окне плеера — тогда оно должно быть видно на экране.");
        if (has)
        {
            Row("Аккаунт Яндекса подключён", "Ключ хранится только на этом компьютере", 150, 34, r => Button(pc, "ymout", r, "Выйти", () => { S.YmToken = ""; Changed(); }));
            return;
        }
        Row("1. Войдите в Яндекс", "Откроется страница Яндекса; разрешите доступ для «Яндекс Музыки»", 150, 34, r => Button(pc, "ymauth", r, "Открыть", () =>
        {
            try { Process.Start(new ProcessStartInfo(YmAuthUrl) { UseShellExecute = true }); } catch { }
        }, true));
        ymField.Submit = SaveYm;
        Row("2. Скопируйте адрес страницы", "После входа скопируйте всю строку адреса из браузера и вставьте сюда", 330, 36, r =>
        {
            Field(pc, "ymtok", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), ymField);
            Button(pc, "ymsave", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "Сохранить", SaveYm, true);
        });
        if (ymError) Note("В этом адресе нет ключа. Скопируйте строку целиком — в ней должно быть «access_token=».");
    }

    void SaveYm()
    {
        string input = ymField.Text.Trim();
        var m = System.Text.RegularExpressions.Regex.Match(input, @"access_token=([^&\s]+)");
        string tok = m.Success ? m.Groups[1].Value : (System.Text.RegularExpressions.Regex.IsMatch(input, @"^[A-Za-z0-9_\-]{20,}$") ? input : "");
        if (tok.Length == 0) { ymError = true; Invalidate(); return; }
        ymError = false;
        S.YmToken = tok; ymField.Text = ""; ymField.Caret = 0;
        Changed();
    }
    bool ymError;

    readonly TextField gameAdd = new() { Placeholder = "Программа, например RobloxPlayerBeta" };
    readonly TextField gameIgn = new() { Placeholder = "Программа, например vlc" };

    // ======================= Обои =======================
    void PageWallpaper()
    {
        Header("Обои");
        Note("Видео вместо обычных обоев рабочего стола — играет за значками. Декодирует сама Windows на видеокарте, поэтому почти не тратит процессор. В играх, при развёрнутых окнах и от батареи видео встаёт на паузу.");
        Block(150, "обои видео живые", DrawWallpaperCard);
        RowToggle("wpon", "Живые обои", "Включить видео на рабочем столе", S.WallpaperOn, v => S.WallpaperOn = v);
        RowSeg("wpfit", "Заполнение", "Как вписать видео в экран", new[] { "Заполнить", "Вписать", "Растянуть" }, S.WallpaperFit, i => S.WallpaperFit = i, 330);
        RowToggle("wpall", "На всех мониторах", "Иначе — только на основном", S.WallpaperAllMonitors, v => S.WallpaperAllMonitors = v);
        Group("Звук");
        RowToggle("wpsnd", "Звук видео", "Обычно обои играют без звука", S.WallpaperSound, v => S.WallpaperSound = v);
        if (S.WallpaperSound) RowSlider("wpvol", "Громкость обоев", null, S.WallpaperVolume, 0, 100, 5, Pct, v => { S.WallpaperVolume = (int)v; Changed(true); });
        Group("Экономия");
        RowToggle("wpmax", "Пауза, когда окно на весь экран", "Развёрнутое окно или игра закрывает рабочий стол — видео незачем играть", S.WallpaperPauseMax, v => S.WallpaperPauseMax = v);
        RowToggle("wpbat", "Пауза от батареи", "На ноутбуке без зарядки обои замирают", S.WallpaperPauseBattery, v => S.WallpaperPauseBattery = v);
        Note("Подходят MP4 (H.264 и HEVC), MOV, WMV, AVI; WebM и MKV — если в Windows установлены нужные расширения из Microsoft Store.");
    }

    void DrawWallpaperCard(SKRect r)
    {
        Gfx.Fill(pc, r, 14, Card);
        Gfx.Stroke(pc, r, 14, Line, 1);
        var pv = new SKRect(r.Left + 14, r.Top + 14, r.Left + 14 + 200, r.Bottom - 14);
        using (var sh = SKShader.CreateLinearGradient(new SKPoint(pv.Left, pv.Top), new SKPoint(pv.Right, pv.Bottom),
            new[] { new SKColor(40, 60, 110), new SKColor(120, 70, 150), new SKColor(220, 120, 90) }, null, SKShaderTileMode.Clamp))
        using (var p = new SKPaint { Shader = sh, IsAntialias = true })
            pc.DrawRoundRect(pv, 10, 10, p);
        Gfx.Icon(pc, S.WallpaperOn ? "" : "", pv, 26, new SKColor(255, 255, 255, 220));
        bool has = !string.IsNullOrWhiteSpace(S.WallpaperPath);
        bool exists = has && File.Exists(S.WallpaperPath);
        string name = has ? Path.GetFileName(S.WallpaperPath) : "Видео не выбрано";
        Gfx.Text(pc, name, new SKRect(pv.Right + 18, r.Top + 18, r.Right - 16, r.Top + 40), 14, Txt, true);
        string sub = !has ? "Выберите файл — например, зацикленное видео со снегом или городом" : !exists ? "Файл не найден — выберите заново" : Path.GetDirectoryName(S.WallpaperPath);
        Gfx.Text(pc, sub, new SKRect(pv.Right + 18, r.Top + 42, r.Right - 16, r.Top + 62), 11.5f, !has || exists ? Dim : OrangeText);
        Button(pc, "wppick", new SKRect(pv.Right + 18, r.Bottom - 50, pv.Right + 18 + 170, r.Bottom - 16), "Выбрать видео…", PickVideo, true, "");
        if (has) Button(pc, "wpclear", new SKRect(pv.Right + 196, r.Bottom - 50, pv.Right + 196 + 110, r.Bottom - 16), "Убрать", () => { S.WallpaperOn = false; S.WallpaperPath = ""; Changed(); });
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OFN
    {
        public int lStructSize; public IntPtr hwndOwner, hInstance; public string lpstrFilter, lpstrCustomFilter;
        public int nMaxCustFilter, nFilterIndex; public IntPtr lpstrFile; public int nMaxFile; public string lpstrFileTitle;
        public int nMaxFileTitle; public string lpstrInitialDir, lpstrTitle; public int Flags; public short nFileOffset, nFileExtension;
        public string lpstrDefExt; public IntPtr lCustData, lpfnHook; public string lpTemplateName; public IntPtr pvReserved; public int dwReserved, FlagsEx;
    }
    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref OFN o);

    void PickVideo()
    {
        const int Max = 2048;
        IntPtr buf = Marshal.AllocHGlobal(Max * 2);
        try
        {
            Marshal.Copy(new byte[Max * 2], 0, buf, Max * 2);
            var o = new OFN
            {
                lStructSize = Marshal.SizeOf<OFN>(), hwndOwner = hwnd,
                lpstrFilter = L.T("Видео") + "\0*.mp4;*.mov;*.wmv;*.avi;*.m4v;*.webm;*.mkv\0" + L.T("Все файлы") + "\0*.*\0\0",
                lpstrFile = buf, nMaxFile = Max, lpstrTitle = L.T("Видео для обоев"),
                lpstrInitialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Flags = 0x1000 | 0x800 | 0x8 | 0x80000
            };
            if (GetOpenFileNameW(ref o))
            {
                string path = Marshal.PtrToStringUni(buf);
                if (!string.IsNullOrEmpty(path)) { S.WallpaperPath = path; S.WallpaperOn = true; Changed(); }
            }
        }
        catch (Exception ex) { Log.Write(ex); }
        finally { Marshal.FreeHGlobal(buf); }
        Invalidate();
    }

    // ======================= Стриминг =======================
    void PageStream()
    {
        Header("Стриминг");
        Note("Пока вы стримите или пишете экран, Floe прячется из кадра: зрители не увидят островок, панель, уведомления и буфер обмена. Вы сами видите всё как обычно.");
        RowSeg("stmode", "Режим стрима", "«Авто» — включается сам, когда запущены OBS, Streamlabs, XSplit, PRISM, Twitch Studio, vMix или Meld", new[] { "Выключен", "Авто", "Всегда" }, S.StreamMode, i => S.StreamMode = i, 330);
        Group("Что скрывать");
        RowToggle("sthide", "Островок и панель задач", "Не попадают в запись и трансляцию (нужна Windows 10 2004 или новее)", S.StreamHideIsland, v => S.StreamHideIsland = v);
        RowToggle("sttoast", "Текст уведомлений", "На островке видно только название программы", S.StreamHideToasts, v => S.StreamHideToasts = v);
        RowToggle("stclip", "Буфер обмена", "Вкладка буфера показывает заглушку; вставка Ctrl+V работает", S.StreamHideClipboard, v => S.StreamHideClipboard = v);
    }

    // ======================= Игры =======================
    void PageGames()
    {
        Header("Игры");
        Note("В игре Floe засыпает: островок и панель исчезают, проверки останавливаются, приоритет — самый низкий. После игры — короткая сводка.");
        RowToggle("gsleep", "Засыпать в играх и полноэкранном видео", "Развёрнутые окна, Alt+Tab и «Ножницы» сном не считаются", S.SleepInFullscreen, v => S.SleepInFullscreen = v);
        RowToggle("greport", "Сводка после игры", "Сколько вы играли и сколько уведомлений пришло за это время", S.GameReport, v => S.GameReport = v);
        RowToggle("gwp", "Пауза живых обоев в игре", "Видео на рабочем столе не тратит видеокарту, пока вы играете", S.WallpaperPauseMax, v => S.WallpaperPauseMax = v);

        Group("Всегда считать игрой");
        Note("Для игр в окне без рамки, которые Floe не узнаёт сам. Пока такая программа на переднем плане, Floe спит.");
        gameAdd.Submit = () => AddTo(S.GameApps, gameAdd);
        Row("Добавить игру", "Имя процесса из диспетчера задач, без .exe", 330, 36, r =>
        {
            Field(pc, "gadd", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), gameAdd);
            Button(pc, "gaddb", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "+ Добавить", () => AddTo(S.GameApps, gameAdd), true);
        });
        foreach (var g in S.GameApps.ToList())
        {
            string a = g;
            Row(a, null, 110, 30, r => Button(pc, "garm:" + a, r, "Убрать", () => { S.GameApps.Remove(a); Changed(); }));
        }

        Group("Никогда не засыпать");
        Note("Например, видеоплеер или программа для презентаций: Floe останется на месте даже на весь экран.");
        gameIgn.Submit = () => AddTo(S.GameIgnore, gameIgn);
        Row("Добавить программу", "Имя процесса, без .exe", 330, 36, r =>
        {
            Field(pc, "gign", new SKRect(r.Left, r.Top, r.Right - 112, r.Bottom), gameIgn);
            Button(pc, "gignb", new SKRect(r.Right - 104, r.Top, r.Right, r.Bottom), "+ Добавить", () => AddTo(S.GameIgnore, gameIgn), true);
        });
        foreach (var g in S.GameIgnore.ToList())
        {
            string a = g;
            Row(a, null, 110, 30, r => Button(pc, "girm:" + a, r, "Убрать", () => { S.GameIgnore.Remove(a); Changed(); }));
        }
    }

    void AddTo(List<string> list, TextField f)
    {
        string a = f.Text.Trim();
        if (a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) a = a[..^4];
        if (a.Length == 0) return;
        if (!list.Contains(a, StringComparer.OrdinalIgnoreCase)) list.Add(a);
        f.Text = ""; f.Caret = 0;
        Changed();
    }

    // ======================= ИИ-агенты =======================
    void PageAgents()
    {
        Header("ИИ-агенты");
        Note("Floe замечает Claude Code, Codex, Gemini CLI, Aider и другие агенты в терминале (Windows Terminal, PowerShell, VS Code, Cursor). Пока агент думает — на островке крутится значок и идёт время; закончил — коротко сообщит. Ещё видны открытые приложения Claude и ChatGPT.");
        RowToggle("agon", "Следить за агентами", "Раз в секунду смотрит заголовки окон — ничего не читает и никуда не отправляет", S.Agents, v => S.Agents = v);
        RowToggle("agisl", "Агент в свёрнутом островке", "Крутилка и время работы рядом с вырезом", S.AgentInIsland, v => S.AgentInIsland = v);
        RowToggle("agnot", "Сообщать, когда агент закончил", "Если окно агента не на переднем плане", S.AgentNotify, v => S.AgentNotify = v);
        Note("Вкладка «ИИ-агенты» на островке — список агентов; щелчок переключает на окно агента.");
    }

    // ======================= Телефон =======================
    string qrFor;
    List<bool[]> qr;

    static string LocalIp()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                string d = (ni.Description + " " + ni.Name).ToLowerInvariant();
                if (d.Contains("virtual") || d.Contains("hyper-v") || d.Contains("vmware") || d.Contains("virtualbox") || d.Contains("wsl") || d.Contains("vpn") || d.Contains("tap")) continue;
                var props = ni.GetIPProperties();
                if (props.GatewayAddresses.Count == 0) continue;
                foreach (var ua in props.UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork) return ua.Address.ToString();
            }
        }
        catch { }
        return "127.0.0.1";
    }

    string PhoneUrl() => $"http://{LocalIp()}:{S.PhonePort}/?k={S.PhoneToken}";

    void PagePhone()
    {
        Header("Телефон");
        Note("Пульт для телефона по Wi-Fi: музыка с лайками для Яндекс Музыки, громкость и колонки, тачпад и клавиатура, кнопки для презентаций, яркость, снимок экрана, ссылки, буфер обмена, сон и выключение. Ничего ставить не нужно — откройте ссылку или наведите камеру на QR. Телефон и компьютер должны быть в одной сети.");
        RowToggle("phon", "Пульт для телефона", "При первом включении Windows спросит разрешение для сети — разрешите для частных сетей", S.PhoneOn, v =>
        {
            S.PhoneOn = v;
            if (v && string.IsNullOrEmpty(S.PhoneToken)) S.PhoneToken = NewPhoneToken();
        });
        if (S.PhoneOn)
        {
            if (string.IsNullOrEmpty(S.PhoneToken)) { S.PhoneToken = NewPhoneToken(); Changed(); }
            Block(232, "телефон qr ссылка пульт", DrawPhoneCard);
            RowToggle("phpw", "Сон, выключение и блокировка с телефона", "Кнопки «Заблокировать», «Выключить экран», «Сон», «Перезагрузка» и «Выключить» в пульте", S.PhoneAllowPower, v => S.PhoneAllowPower = v);
            Row("Новая ссылка", "Старая перестанет работать — если ссылку увидел кто-то посторонний", 170, 34, r => Button(pc, "phnew", r, "Сменить код", () => { S.PhoneToken = NewPhoneToken(); Changed(); }));
        }
    }

    static string NewPhoneToken()
    {
        const string abc = "abcdefghjkmnpqrstuvwxyz23456789";
        var b = new byte[10];
        System.Security.Cryptography.RandomNumberGenerator.Fill(b);
        return new string(b.Select(x => abc[x % abc.Length]).ToArray());
    }

    void DrawPhoneCard(SKRect r)
    {
        Gfx.Fill(pc, r, 14, Card);
        Gfx.Stroke(pc, r, 14, Line, 1);
        string url = PhoneUrl();
        if (url != qrFor)
        {
            qrFor = url;
            try
            {
                using var gen = new QRCoder.QRCodeGenerator();
                using var data = gen.CreateQrCode(url, QRCoder.QRCodeGenerator.ECCLevel.M);
                qr = data.ModuleMatrix.Select(row => Enumerable.Range(0, row.Length).Select(i => row[i]).ToArray()).ToList();
            }
            catch (Exception ex) { qr = null; Log.Write(ex); }
        }
        // QR на белом квадрате
        float side = r.Height - 28;
        var q = new SKRect(r.Left + 14, r.Top + 14, r.Left + 14 + side, r.Top + 14 + side);
        Gfx.Fill(pc, q, 12, SKColors.White);
        if (qr != null && qr.Count > 0)
        {
            int n = qr.Count;
            float cell = (side - 12) / n, ox = q.Left + 6, oy = q.Top + 6;
            using var p = new SKPaint { Color = new SKColor(12, 12, 14), IsAntialias = false };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < qr[y].Length; x++)
                    if (qr[y][x]) pc.DrawRect(ox + x * cell, oy + y * cell, cell + 0.4f, cell + 0.4f, p);
        }
        float tx = q.Right + 22;
        Gfx.Text(pc, "Наведите камеру телефона", new SKRect(tx, r.Top + 20, r.Right - 16, r.Top + 42), 15, Txt, true);
        Gfx.Text(pc, "или откройте ссылку в браузере телефона:", new SKRect(tx, r.Top + 44, r.Right - 16, r.Top + 62), 12, Dim);
        var ur = new SKRect(tx, r.Top + 72, r.Right - 16, r.Top + 106);
        Gfx.Fill(pc, ur, 10, new SKColor(12, 12, 14));
        Gfx.Text(pc, url, new SKRect(ur.Left + 12, ur.Top, ur.Right - 12, ur.Bottom), 12.5f, new SKColor(150, 200, 255));
        Button(pc, "phcopy", new SKRect(tx, r.Top + 116, tx + 150, r.Top + 150), "Копировать", () => ClipboardIO.WriteText(hwnd, url), false, "");
        Gfx.Text(pc, running ? "Floe работает — пульт доступен" : "Floe не запущен — пульт не ответит", new SKRect(tx, r.Bottom - 58, r.Right - 16, r.Bottom - 38), 12, running ? Green : OrangeText);
        Gfx.Text(pc, "Ссылку не публикуйте: в ней код доступа к этому компьютеру.", new SKRect(tx, r.Bottom - 36, r.Right - 16, r.Bottom - 16), 11, Faint);
    }

    // ======================= Лёгкая привязка окон =======================
    void PageSnap()
    {
        Header("Лёгкая привязка окон");
        Note("Тащите окно за заголовок и зажмите клавишу — на экране появятся зоны. Отпустите мышь над зоной, и окно встанет ровно в неё. Без клавиши Windows ведёт себя как обычно.");
        RowToggle("snap", "Лёгкая привязка окон", "Зоны появляются только при перетаскивании окна", S.EasySnap, v => S.EasySnap = v);
        RowSeg("snapkey", "Клавиша", "«Без клавиши» — зоны появляются, как только окно потащили", SnapLayouts.KeyNames, S.SnapKey, i => S.SnapKey = i, 400);
        Group("Раскладка зон");
        Block(2 * 132 + 14, "раскладка зон половины трети четверти сетка", DrawSnapLayouts);
    }

    void DrawSnapLayouts(SKRect r)
    {
        int n = SnapLayouts.Names.Length, cols = 3;
        float gap = 14, cw = (r.Width - gap * (cols - 1)) / cols, ch = 132;
        for (int i = 0; i < n; i++)
        {
            var cr = new SKRect(r.Left + (i % cols) * (cw + gap), r.Top + (i / cols) * (ch + gap), r.Left + (i % cols) * (cw + gap) + cw, r.Top + (i / cols) * (ch + gap) + ch);
            bool sel = S.SnapLayout == i;
            string id = "snl" + i;
            float hv = ui.Hov(id);
            Gfx.Fill(pc, cr, 14, Gfx.Mix(Card, CardHi, hv));
            Gfx.Stroke(pc, cr, 14, sel ? new SKColor(255, 255, 255, 120) : Line, sel ? 1.6f : 1);
            var scr = new SKRect(cr.Left + 14, cr.Top + 14, cr.Right - 14, cr.Bottom - 40);
            Gfx.Fill(pc, scr, 8, new SKColor(10, 10, 12));
            var acc = Themes.Accent;
            foreach (var z in SnapLayouts.Build(i, scr.Width, scr.Height, 4))
            {
                var zr = new SKRect(scr.Left + z.Left, scr.Top + z.Top, scr.Left + z.Right, scr.Top + z.Bottom);
                Gfx.Fill(pc, zr, 4, acc.WithAlpha((byte)(sel ? 90 : 45)));
                Gfx.Stroke(pc, zr, 4, acc.WithAlpha((byte)(sel ? 200 : 110)), 1);
            }
            Gfx.Text(pc, SnapLayouts.Names[i], new SKRect(cr.Left + 14, cr.Bottom - 36, cr.Right - 30, cr.Bottom - 10), 12.5f, sel ? Txt : Dim, sel);
            if (sel) Gfx.Icon(pc, "", new SKRect(cr.Right - 34, cr.Bottom - 36, cr.Right - 12, cr.Bottom - 10), 12, Txt);
            int k = i;
            ui.Add(cr, id, () => { S.SnapLayout = k; Changed(); });
        }
    }
}
