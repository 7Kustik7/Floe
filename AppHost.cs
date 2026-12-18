using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using MyNotch.Core;
using MyNotch.Island;
using MyNotch.Render;
using MyNotch.UI;
using SkiaSharp;

namespace MyNotch;

/// <summary>Связывает всё вместе: сервисы, окна, горячие клавиши, трей, сон в играх, сторож.</summary>
public static class AppHost
{
    public const string Version = "4.48";
    public static readonly string[] WhatsNew =
    {
        "4.48: обновление надёжнее — не упирается в лимит запросов GitHub, повторяет скачивание и понятно пишет, что пошло не так.",
        "4.47: панель задач настраивается под себя — размер, положение по центру или слева, форма, отступ, прозрачность, кнопка «Пуск», дата и секунды на часах; панель может уступать место окнам, а не закрывать их.",
        "4.46: понятнее для новичка — знакомство из 5 подсказок, его можно повторить в Floe Studio; при английском интерфейсе Джарвис понимает английский без интернета.",
        "4.45: безопасность — Джарвис не выполняет команды из названий песен и окон, не открывает опасные ссылки и не запускает скрипты голосом; пульт с телефона работает только в домашней сети и защищён от подбора кода; отчёт без личных данных.",
        "4.44: интерфейс переведён на английский и узбекский; знакомство с островком при первом запуске; меньше вкладок для новичков; установка одним файлом Floe-Setup.exe; автотесты.",
        "4.43: диктовка больше не печатает «gggg» — тишина по краям обрезается, язык определяется сам.",
        "4.42: название вкладки больше не наезжает на CPU и RAM; оптимизатор диска и дата переведены на английский и узбекский.",
        "4.41: вкладка «Погода» с почасовым прогнозом и карточками; пилюля показывает часы с погодой, загрузки, камеру и микрофон, таймер с подписью, гирлянду; кнопки «+10 мин» и «Ещё раз»; настроения персонажей; диктовка Ctrl+Alt+D.",
        "4.40: Floe обновляется сам; погода для любого курорта; лайки в Spotify, YouTube Music, VK и Apple Music; новые мягкие персонажи вместо пиксельных.",
        "4.39: ИИ-чат с файлами (Ctrl+Alt+A), напоминания понимают время из текста и голоса, 25 пиксельных персонажей на островке.",
        "4.38: календарь показывает название месяца (было «LLLL»), в Floe Studio версия больше не налезает на заголовок.",
        "4.37: открытая лицензия MIT, политика конфиденциальности, выключатель обложек из интернета; подготовка к подписи SignPath (Porcupine убран — он закрытый).",
        "4.36: режимы Джарвиса («режим игры»), английский, «Не беспокоить», лёгкое слово через Porcupine, страница «Диагностика» и отчёт одной кнопкой, готовые сборки через GitHub.",
        "4.35: Floe ест меньше памяти — распознавание отдыхает в тишине, лишний распознаватель убран; «Только клавиша» — лёгкий режим без модели речи в памяти.",
        "4.34: команды без «Джарвис» заработали и их стало больше: прошлый трек, заново, перемотай, на полную, перемешай, что играет; Джарвис не принимает слова песен и титры за просьбы.",
        "4.33: перемотка трека — потяните полоску (видно время) или крутите колёсико; голосом: «перемотай вперёд на 30 секунд», «с начала».",
        "4.32: команды без «Джарвис», как у Алисы: играй, стоп, дальше, громче, тише; полоса трека двигается под бит, новый стиль «Бит».",
        "4.31: Джарвис ведёт разговор как Алиса — после ответа ещё слушает; открывает файлы, папки, профили Chrome, аккаунты Steam, жмёт кнопки; новый живой голос.",
        "4.30: Джарвис слышит своё имя и быстрые команды прямо на компьютере — мгновенно и без интернета; разделы Steam и настройки Windows.",
        "4.29: Джарвис бережёт бесплатный лимит: при лимите переключается на другую модель или на Groq.",
        "4.28: Джарвис быстрее: мгновенные команды без ИИ, ИИ без «размышлений».",
        "4.27: принимаются новые ключи Gemini (AQ.…).",
        "4.26: «Удалить Floe полностью» в Floe Studio → «О программе» — без остатков.",
        "4.25: Джарвис — голосовой ИИ-помощник: «Джарвис, …», управление компьютером, ответы голосом (бесплатные ключи Gemini или Groq).",
        "4.24: вход в Яндекс — ♥ и 👎 работают, даже когда окно с музыкой свёрнуто.",
        "4.23: лайк и дизлайк работают и в браузерной Яндекс Музыке.",
        "4.22: лайк и дизлайк Яндекс Музыки прямо на островке, во вкладке музыки.",
        "4.21: трансляция экрана на телефон — с управлением касанием.",
        "4.20: пульт для телефона: лайки и дизлайки Яндекс Музыки, перемотка, колонки, тачпад, клавиатура, презентации, яркость, снимок экрана, ссылки, сон и выключение.",
        "4.19: установка больше не спрашивает про сертификат tomscorp.",
        "4.19: установка по иконке «Floe Setup» вместо build.bat.",
        "4.18: звонки и голосовые в WeChat, Discord, Telegram снова видны, даже когда Chrome держит микрофон.",
        "4.17: островок раскрывается, только когда курсор на нём самом; рядом и при перетаскивании — не мешает.",
        "4.16: живые обои из видео, режим стрима, игры со сводкой, ИИ-агенты на островке, пульт для телефона по Wi-Fi.",
        "4.16: лёгкая привязка окон — отдельная страница, 6 раскладок и режим «без клавиши».",
        "4.16: звонок в браузере — только когда вы говорите; можно выключить совсем.",
        "4.15: панель задач аккуратнее — тоньше, мягкое увеличение иконок, без дублей системных значков.",
        "4.15: звонок в браузере считается, только когда открыта вкладка звонка или вы говорите.",
        "4.14: новое имя — Floe, настройки теперь Floe Studio. Ваши настройки перенесены.",
        "4.14: карточка звонка подстраивается под высоту островка.",
        "4.13: новые полоски музыки — комета, сердечки, неон, пульс, звёзды.",
        "4.13: Easy Snap — зажмите Shift и тащите окно, появятся зоны экрана.",
        "4.13: язык интерфейса — системный, русский, English, O'zbekcha.",
        "4.13: кнопка «Проверить сейчас» для диагностики таймера звонка.",
        "4.12: полоса музыки настраивается — волна, линия, точки или столбики; цвет и толщина. Звонки в Discord определяются надёжнее.",
        "4.11: быстрый запуск (Alt+Пробел) — программы, команды, калькулятор, поиск в интернете; Ctrl+Alt+1…6 — закреплённые.",
        "4.11: виджеты можно выбирать и добавлять; новые темы и шрифты Inter, Manrope, Nunito, Roboto, Noto Sans, Geist; размер островка.",
        "4.11: окно приветствия при первом запуске.",
        "4.10: уведомления Windows на островке, громкость на островке, часы в покое, волна голоса в звонке.",
        "4.10: новые клавиши — пауза, треки, скриншот, пипетка цвета, режим скриншота (островок не закрывается).",
        "4.10: виджеты «Скорость сети», «Обратный отсчёт», «Цитата дня»; панель уступает место развёрнутым окнам.",
        "4.9: Floe Studio — отдельное приложение настроек: открыли, настроили, закрыли — в фоне не работает.",
        "4.9: погода на курорте Амирсой (верх и низ трасс, снег, ветер), тексты песен из нескольких источников.",
        "4.9: стрелка «^» для значков программ в фоне снова на месте; подпись tomscorp на программе.",
        "4.8: новый плеер — значок источника на обложке, волнистая полоска, «Повтор», текст песни прямо во вкладке.",
        "4.8: вкладка «Система» — очистка памяти, самые тяжёлые программы, очистка временных файлов и кэша.",
        "4.8: размытие стекла через композицию Windows — строго по форме островка и панели.",
        "4.8: ширина открытого островка и размер шрифта в настройках.",
        "4.7: настоящее жидкое стекло у островка и нижней панели — размытие от Windows строго по форме, блики по краю.",
        "4.7: таймер звонка и голосовых в Telegram, Discord, WhatsApp — Floe видит, какая программа сейчас пишет с микрофона.",
        "4.7: своя иконка, издатель tomscorp, Floe виден в «Установленных приложениях» Windows.",
        "4.7: Alt+Tab и «Ножницы» больше не усыпляют островок.",
        "Новый движок окон: островок и панель рисуются сами (Skia) — прозрачность и клики насквозь работают надёжно.",
        "Состояния островка: покой, наведение, раскрытие, «сейчас играет», уведомление, сон в полноэкранном режиме.",
        "8 тем, вырез или капсула, видимость в покое от 0% до 100%, выбор монитора, настоящее размытие фона для стекла.",
        "Музыка: обложка, синхронные тексты, перемотка, перемешивание, повтор, выбор колонок.",
        "Виджеты: погода, часы мира, фокус-таймер и помодоро, календарь, дела с напоминаниями.",
        "Буфер обмена: категории, поиск, закрепление, картинки.",
        "Полка файлов: перетаскивание в обе стороны.",
        "Управление: Wi-Fi, Bluetooth, звук, яркость, микрофон, устройства вывода, звонки.",
        "Уведомления: журнал событий и (если Windows разрешит) уведомления системы.",
        "Нижняя панель: увеличение иконок, закрепление программ, автоскрытие.",
        "Сторож восстановления: при сбое возвращает панель задач Windows и перезапускает Floe."
    };

    public static DispatcherQueue Dq { get; private set; }
    public static IslandWindow Island { get; private set; }
    public static DockWindow Dock { get; private set; }
    public static AudioService Audio { get; private set; }
    public static MediaService Media { get; private set; }
    public static CallMonitor Calls { get; private set; }
    public static WeatherService Weather { get; private set; }
    public static WeatherDetails WeatherFull { get; } = new();
    public static SnapWindow Snap { get; private set; }
    public static SkiWeather Ski { get; private set; }
    public static LyricsService Lyrics { get; private set; }
    public static SystemStats Stats { get; private set; }
    public static QuickSettings Quick { get; private set; }
    public static AlertCenter Alerts { get; private set; }
    public static AgentMonitor Agents { get; private set; }
    public static PhoneServer Phone { get; private set; }
    public static Jarvis Jarvis { get; private set; }
    public static bool MicMuted { get; private set; }
    public static event Action MicChanged;

    static SettingsWindow settings;
    static Tray tray;
    static int tickCount;
    static string keysSig = "";
    static int lastMonitor;
    static bool watchdogStarted;

    public static void Start()
    {
        Dq = DispatcherQueue.GetForCurrentThread();
        W32.OleInitialize(IntPtr.Zero);
        Store.Load();
        Themes.Apply();
        Watchdog.MarkRunning();
        Updater.Init();
        StartSettingsWatch();
        StartVolumeWatch();
        Snap = new SnapWindow();
        Snap.Enable(Store.S.EasySnap);
        _ = Task.Delay(8000).ContinueWith(_ => Dq.TryEnqueue(() => Launcher.EnsureIndex()));
        // первый запуск — окно приветствия в Notchpic (один раз)
        if (!Store.S.WelcomeDone)
        {
            Store.S.WelcomeDone = true; Store.Save();
            _ = Task.Delay(15000).ContinueWith(_ => Dq.TryEnqueue(() => Tour(0)));   // короткое знакомство на самом островке
            _ = Task.Delay(2500).ContinueWith(_ => Dq.TryEnqueue(() =>
            {
                try
                {
                    string np = Path.Combine(AppContext.BaseDirectory, "FloeStudio.exe");
                    if (File.Exists(np)) Process.Start(new ProcessStartInfo(np, "--welcome") { UseShellExecute = true });
                }
                catch (Exception ex) { Log.Write(ex); }
            }));
        }
        Gfx.FontScale = Store.S.FontScalePct / 100f;
        InstallInfo.Register();
        // если прошлый запуск упал без сторожа — вернуть панель задач
        if (!Store.S.Dock) Taskbar.Restore();

        Audio = new AudioService();
        Audio.Refresh(true);
        MicMuted = Audio.MicMuted;
        Stats = new SystemStats();
        Stats.Update();
        Calls = new CallMonitor();
        Weather = new WeatherService();
        Ski = new SkiWeather();
        Lyrics = new LyricsService();
        Quick = new QuickSettings();
        Alerts = new AlertCenter();
        Agents = new AgentMonitor();
        Phone = new PhoneServer();
        Jarvis = new Jarvis();
        Media = new MediaService(Dq);

        Frames.Start(Dq);
        Island = new IslandWindow();
        Island.SetModules(new IModule[] { new MusicModule(), new WidgetsModule(), new WeatherModule(), new LauncherModule(), new ChatModule(), new ClipboardModule(), new ShelfModule(), new ControlsModule(), new AgentsModule(), new SystemModule(), new AlertsModule() });
        Island.Handlers.Add(OnMessage);
        Native.AddClipboardFormatListener(Island.Hwnd);
        lastMonitor = Store.S.Monitor;

        tray = new Tray(Island.Hwnd)
        {
            MenuItems = () => new List<(int, string, bool)>
            {
                (1, "Открыть островок", false),
                (2, "Настройки", false),
                (3, "Нижняя панель-остров", Store.S.Dock),
                (4, Island.IsHiddenByUser ? "Показать островок" : "Спрятать островок", false),
                (0, null, false),
                (9, "Выход", false)
            },
            Command = id =>
            {
                switch (id)
                {
                    case 1: Island.Expand(true); break;
                    case 2: OpenSettings(); break;
                    case 3: Store.S.Dock = !Store.S.Dock; Store.Notify(); break;
                    case 4: Island.ToggleHidden(); break;
                    case 9: Exit(); break;
                }
            },
            LeftClick = () => Island.Expand(true)
        };
        Island.Handlers.Add(tray.OnMessage);
        RegisterHotkeys();

        // события
        Media.Changed += () => Island.Kick();
        Media.CoverChanged += () =>
        {
            Themes.Album = Themes.FromWin(Media.CoverColor);
            if (Store.S.Theme == "album") Themes.Apply();
            Island.Kick();
        };
        Media.TrackChanged += () =>
        {
            if (!Store.S.TrackPeek || Media.Title.Length == 0) return;
            var t = Dq.CreateTimer();
            t.Interval = TimeSpan.FromMilliseconds(500);
            t.IsRepeating = false;
            t.Tick += (s, e) => { if (Media.Title.Length > 0) Island.ShowPeek("", Media.Title, Media.Artist, Themes.Album, -1, Media.Cover); };
            t.Start();
        };
        Calls.Changed += () =>
        {
            if (Calls.Active) Notify("", "Звонок · " + Calls.App, "Ctrl+Alt+M — выключить микрофон", new SKColor(48, 209, 88));
            Island.Kick();
        };
        Lyrics.Changed += () => Island.Kick();
        Weather.Changed += () => Island.Kick();
        DownloadWatch.Finished += name => { if (Store.S.DownloadsPill) { Notify("\uE896", L.T("Загрузка завершена"), name, new SKColor(48, 209, 88), true); Island.ShowPeek("\uE896", L.T("Загрузка завершена"), name, new SKColor(48, 209, 88)); Island.Mood(Characters.Happy, 3); } };
        Ski.Changed += () => Island.Kick();
        Quick.Changed += () => Dq.TryEnqueue(() => Island.Kick());
        Alerts.Added += a => Island.Kick();
        Agents.Finished += (a, dur) =>
        {
            Island.Kick();
            if (!Store.S.AgentNotify) return;
            if (Native.GetForegroundWindow() == a.Hwnd) return;      // вы и так смотрите на это окно
            string what = AgentMonitor.Clean(a.Title);
            Notify("\uE99A", a.Name + " " + L.T("закончил"), (what.Length > 0 ? what + " · " : "") + L.Dur(dur), new SKColor(217, 119, 87));
        };

        _ = Media.StartAsync();
        _ = Quick.InitAsync();
        _ = Alerts.InitToastsAsync();
        if (!Store.S.TabsOff.Contains("widgets") || Store.S.IdleInfo == 2) _ = Weather.RefreshAsync();

        Power.SleepChanged += OnSleep;
        Power.Start(Dq);
        LiveWallpaper.Apply();
        Phone.Apply();
        StreamMode.Poll();
        Jarvis.Apply();

        // один таймер раз в секунду на всё фоновое: дёшево и предсказуемо
        var timer = Dq.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.IsRepeating = true;
        timer.Tick += (s, e) => { try { Tick(); } catch (Exception ex) { Log.Write(ex); } };
        timer.Start();

        if (Store.S.Dock) SetDock(true);
        if (Store.S.Watchdog) { Watchdog.StartFor(Environment.ProcessId); watchdogStarted = true; }
        Store.Changed += OnSettingsChanged;

        if (Environment.GetCommandLineArgs().Contains("--updated"))
        {
            Store.S.LastVersion = Version; Store.SaveSoon();
            Island.ShowPeek("", "Floe обновлён до " + Version, WhatsNew.Length > 0 ? L.T(WhatsNew[0]) : "", new SKColor(48, 209, 88), -1, null, 6000);
        }
        else if (Store.S.LastVersion != Version)
        {
            Store.S.LastVersion = Version;
            Store.SaveSoon();
            Island.ShowPeek("", "Floe " + Version, "Что нового — в настройках → «О программе»", Themes.Accent, -1, null, 4000);
        }
    }

    static void Tick()
    {
        tickCount++;
        if (tickCount % 3 == 0) Updater.Poll();
        if (tickCount % 10 == 0) GitHubUpdater.Poll(tickCount);   // тик — секунда: первая проверка через 20 с, потом раз в 6 часов   // сам решает, можно ли начинать сборку во сне
        if (Power.Sleeping) return;
        Island.Widgets?.Tick();
        Calls.Poll();
        if (Store.S.Agents) { bool was = Agents.AnyWorking; Agents.Poll(); if (was != Agents.AnyWorking) Island.Kick(); }
        if (tickCount % 3 == 0) StreamMode.Poll();
        if (tickCount % 2 == 1)
        {
            Audio.Refresh(false);
            bool m = Audio.MicMuted;
            if (m != MicMuted) { MicMuted = m; Island.Kick(); MicChanged?.Invoke(); }
        }
        if (tickCount % 4 == 0) _ = Alerts.PollAsync();
        // состояния пилюли: камера/микрофон заняты, идущая загрузка, нагрузка ПК
        if (Store.S.PrivacyDots && tickCount % 2 == 0)
        {
            bool pm = PrivacyDots.Mic, pc = PrivacyDots.Cam;
            PrivacyDots.Poll();
            if (pm != PrivacyDots.Mic || pc != PrivacyDots.Cam) Island.Kick();
        }
        if (Store.S.DownloadsPill)
        {
            bool da = DownloadWatch.Active;
            DownloadWatch.Poll();
            if (da || DownloadWatch.Active) Island.Kick();
        }
        if (Store.S.IdleInfo == 3 && Island.State != IState.Expanded) { if (tickCount % 2 == 0) Stats.Update(); WidgetsModule.SampleNet(); Island.Kick(); }
        if (Store.S.IdleInfo == 2 && tickCount % 1800 == 900 && Store.S.TabsOff.Contains("widgets")) _ = Weather.RefreshAsync();
        if (tickCount % 15 == 0) WidgetsModule.CheckTodos();
        if (tickCount % 60 == 30) Cleaner.AutoCheck();
        if (tickCount % 1800 == 0 && !Store.S.TabsOff.Contains("widgets")) { _ = Weather.RefreshAsync(); if (Store.S.SkiWeather) _ = Ski.RefreshAsync(); }
        if (tickCount % 60 == 0 && Island.State == IState.Idle) Power.Trim();
    }

    /// <summary>Событие: в журнал уведомлений и (если не тихо) короткий показ на островке.</summary>
    /// <summary>Знакомство при первом запуске: 4 карточки на островке, «Далее» — следующая.</summary>
    public static void Tour(int step)
    {
        var blue = new SKColor(10, 132, 255);
        (string g, string t, string sub)[] steps =
        {
            ("\uE734", "Это Floe — островок как на iPhone", "Он тихо показывает, что происходит: музыку, звонки, таймеры, загрузки"),
            ("\uE8B0", "Наведите курсор — он раскроется", "Вкладки сверху: музыка, погода, виджеты, запуск программ. Колесо мыши над пилюлей — громкость"),
            ("\uE8D6", "Включите музыку", "Пилюля покажет трек, а раскрытый островок — обложку и текст песни"),
            ("\uE720", "Голос и диктовка", "Ctrl+Alt+J — Джарвис, Ctrl+Alt+D — диктовка в любое поле"),
            ("\uE713", "Всё настраивается", "Floe Studio — в меню «Пуск»: вкладки, тема, персонажи, клавиши"),
        };
        if (step < 0 || step >= steps.Length || Island == null) return;
        var st = steps[step];
        bool last = step == steps.Length - 1;
        Island.ShowCard(st.g, L.T(st.t), L.T(st.sub), blue, 60000,
            (L.T(last ? "Готово" : "Далее"), "", () => { if (!last) Dq?.TryEnqueue(() => Tour(step + 1)); }));
    }

    public static void Notify(string glyph, string title, string sub, SKColor color, bool quiet = false)
    {
        Alerts.Add(new AlertItem { Glyph = glyph, Title = title, Text = sub ?? "" });
        if (!quiet && !Store.S.DoNotDisturb) Island.ShowPeek(glyph, title, sub, color);   // «Не беспокоить» — только в журнал
    }

    // ----- показ громкости, когда её меняют клавишами клавиатуры или в другой программе -----
    static Microsoft.UI.Dispatching.DispatcherQueueTimer volTimer;
    static float lastVol = -1; static bool lastMute;
    public static long VolumeTouchedByUs;

    static void StartVolumeWatch()
    {
        volTimer = Dq.CreateTimer();
        volTimer.Interval = TimeSpan.FromMilliseconds(250);
        volTimer.Tick += (s, e) =>
        {
            if (!Store.S.VolumePeek || Power.Sleeping) { lastVol = -1; return; }
            try
            {
                float v = Audio.Volume; bool m = Audio.Muted;
                if (lastVol >= 0 && (Math.Abs(v - lastVol) > 0.004f || m != lastMute) && Environment.TickCount64 - VolumeTouchedByUs > 1500)
                    Island.ShowPeek(m || v < 0.005f ? "\uE74F" : "\uE767", m ? "Звук выключен" : "Громкость", m ? null : (int)Math.Round(v * 100) + "%", Themes.Accent, m ? 0 : v, null, 1400);
                lastVol = v; lastMute = m;
            }
            catch { }
        };
        volTimer.Start();
    }

    // ----- связь с Notchpic -----
    static uint cmdMsg;
    static FileSystemWatcher settingsWatch;
    static Microsoft.UI.Dispatching.DispatcherQueueTimer reloadTimer;

    static void StartSettingsWatch()
    {
        cmdMsg = Native.RegisterWindowMessage("Floe.Command");
        try
        {
            reloadTimer = Dq.CreateTimer();
            reloadTimer.Interval = TimeSpan.FromMilliseconds(200);
            reloadTimer.IsRepeating = false;
            reloadTimer.Tick += (s, e) => { if (Store.ReloadIfExternal()) Log.Write("настройки применены из Floe Studio"); };
            Directory.CreateDirectory(Store.Dir);
            settingsWatch = new FileSystemWatcher(Store.Dir, "settings4.json*") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            FileSystemEventHandler h = (s, e) => Dq.TryEnqueue(() => { reloadTimer.Stop(); reloadTimer.Start(); });
            settingsWatch.Changed += h; settingsWatch.Created += h;
            settingsWatch.Renamed += (s, e) => h(s, e);
            settingsWatch.EnableRaisingEvents = true;
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    static bool OnMessage(uint m, IntPtr w, IntPtr l)
    {
        if (m == cmdMsg && cmdMsg != 0)
        {
            switch (w.ToInt32())
            {
                case 1: UnregisterHotkeys(); break;                 // Notchpic записывает сочетание
                case 2: RegisterHotkeys(); break;
                case 3: Exit(); break;
                case 4: _ = Weather.RefreshAsync(true); if (Store.S.SkiWeather) _ = Ski.RefreshAsync(true); break;
                case 5: Store.ReloadIfExternal(); break;
                case 6: Island.Expand(true); break;                 // «показать» из превью
                case 7: Launcher.EnsureIndex(true); break;          // обновить список программ
                case 9: Store.ReloadIfExternal(); Jarvis?.Apply(); Jarvis?.Listen(); break;   // «Проверить Джарвиса» из Floe Studio
                case 10: Diagnostics.WriteStatus(); break;                                   // страница «Диагностика» в Floe Studio
                case 11: Store.ReloadIfExternal(); Jarvis?.Say(L.T("Голос работает. Я на связи."), false); break;   // «Проверить голос»
                case 12: Store.ReloadIfExternal(); Scenarios.RunByName(Store.S.ScenarioTest); break;
                case 14: Tour(0); break;                                                            // «Знакомство с островком» из Floe Studio
                case 13: _ = GitHubUpdater.CheckAsync(true); break;                                // «Проверить обновления» из Floe Studio               // «Запустить» сценарий из Floe Studio
                case 8:                                             // проверка микрофона из Notchpic
                {
                    string d = CallMonitor.Diagnose();
                    Log.Write("проверка звонков: " + d);
                    Island.ShowPeek("\uE720", Calls.Active ? "Звонок: " + Calls.App : "Звонок не найден", d, Themes.Accent, -1, null, 6000);
                    break;
                }
            }
            return true;
        }
        if (m == Native.WM_HOTKEY)
        {
            switch (w.ToInt32())
            {
                case 1: Island.Toggle(); break;
                case 2: Island.Expand(true); Island.Select("clipboard"); Island.Clip?.FocusSearch(); break;
                case 3: ToggleMic(); break;
                case 4: Island.ToggleHidden(); break;
                case 5: Island.Expand(true); Island.Select("shelf"); break;
                case 6: Media.PlayPause(); break;
                case 7: Media.Next(); break;
                case 8: Media.Prev(); break;
                case 9: Native.Press(0x5B, 0x10, 0x53); break;            // «Ножницы»: Win+Shift+S
                case 10: PickColor(); break;
                case 11: Island.ToggleLock(); break;
                case 12: Island.Expand(true); Island.Select("launcher"); Island.Get<LauncherModule>("launcher")?.Focus(); break;
                case 19: Jarvis?.Listen(); break;
                case 21: Jarvis?.ToggleDictation(); break;
                case 20: Island.Expand(true); Island.Select("chat"); Island.Get<ChatModule>("chat")?.Focus(); break;
                case >= 13 and <= 18:
                {
                    int k = w.ToInt32() - 13;
                    if (k < Store.S.LauncherPins.Count) Launcher.Run(Launcher.Find(Store.S.LauncherPins[k]));
                    break;
                }
            }
            return true;
        }
        if (m == Native.WM_CLIPBOARDUPDATE)
        {
            if (!Store.S.ClipboardHistory) return true;
            Dq.TryEnqueue(() =>
            {
                string t = ClipboardIO.ReadText();
                if (t != null) { ClipboardModule.AddText(t); return; }
                var (dib, thumb) = ClipboardImages.Read();
                if (dib != null) ClipboardModule.AddImage(dib, thumb);
            });
        }
        return false;
    }

    public static void RegisterHotkeys()
    {
        UnregisterHotkeys();
        var s = Store.S;
        keysSig = $"{s.KeyToggle}|{s.KeyClipboard}|{s.KeyMic}|{s.KeyHide}|{s.KeyShelf}|{s.KeyPlay}|{s.KeyNext}|{s.KeyPrev}|{s.KeyShot}|{s.KeyColor}|{s.KeyLock}|{s.KeyLauncher}|{s.LauncherQuickKeys}|{s.KeyJarvis}|{s.Jarvis}|{s.KeyChat}|{s.KeyDictate}";
        var failed = new List<string>();
        var list = new (int id, HotKey key)[] { (1, s.KeyToggle), (2, s.KeyClipboard), (3, s.KeyMic), (4, s.KeyHide), (5, s.KeyShelf),
            (6, s.KeyPlay), (7, s.KeyNext), (8, s.KeyPrev), (9, s.KeyShot), (10, s.KeyColor), (11, s.KeyLock), (12, s.KeyLauncher), (19, s.Jarvis ? s.KeyJarvis : null), (20, s.KeyChat), (21, s.KeyDictate) };
        foreach (var (id, k) in list)
        {
            if (k == null || k.Vk == 0) continue;
            if (!Native.RegisterHotKey(Island.Hwnd, id, k.Mods | Native.MOD_NOREPEAT, k.Vk)) failed.Add(k.ToString());
        }
        // Ctrl+Alt+1…6 — закреплённые в быстром запуске программы
        if (s.LauncherQuickKeys)
            for (int i = 0; i < 6; i++) Native.RegisterHotKey(Island.Hwnd, 13 + i, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)(0x31 + i));
        if (failed.Count > 0) Notify("", "Сочетание занято другой программой", string.Join(", ", failed) + " — поменяйте в настройках", new SKColor(255, 159, 10));
    }

    public static void UnregisterHotkeys()
    {
        for (int i = 1; i <= 21; i++) Native.UnregisterHotKey(Island.Hwnd, i);
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);

    /// <summary>Пипетка: цвет точки под курсором — в буфер обмена как #RRGGBB.</summary>
    public static void PickColor()
    {
        if (!Native.GetCursorPos(out POINT p)) return;
        IntPtr dc = W32.GetDC(IntPtr.Zero);
        uint c = GetPixel(dc, p.X, p.Y);
        W32.ReleaseDC(IntPtr.Zero, dc);
        if (c == 0xFFFFFFFF) return;
        var col = new SKColor((byte)(c & 0xFF), (byte)((c >> 8) & 0xFF), (byte)((c >> 16) & 0xFF));
        string hex = $"#{col.Red:X2}{col.Green:X2}{col.Blue:X2}";
        ClipboardIO.WriteText(Island.Hwnd, hex);
        Island.ShowPeek("\uE790", hex + " скопирован", $"RGB {col.Red}, {col.Green}, {col.Blue}", col);
    }

    public static void ToggleMic()
    {
        Audio.Refresh(false);
        if (!Audio.HasMic) { Island.ShowPeek("", "Микрофон не найден", null, Themes.Current.Dim); return; }
        MicMuted = Audio.ToggleMic();
        if (Store.S.MicBanner) Island.ShowPeek(MicMuted ? "" : "", MicMuted ? "Микрофон выключен" : "Микрофон включён", "во всех приложениях", MicMuted ? new SKColor(255, 69, 58) : new SKColor(48, 209, 88));
        Island.Kick();
        MicChanged?.Invoke();
    }

    public static void OpenSettings()
    {
        // отдельное приложение настроек: открылось, поменяли, закрыли — и оно не висит в фоне
        try
        {
            string np = Path.Combine(AppContext.BaseDirectory, "FloeStudio.exe");
            if (File.Exists(np))
            {
                if (Island.State == IState.Expanded) Island.Collapse();
                Process.Start(new ProcessStartInfo(np) { UseShellExecute = true });
                return;
            }
        }
        catch (Exception ex) { Log.Write(ex); }
        try
        {
            if (settings == null)
            {
                settings = new SettingsWindow();
                settings.Closed += (s, e) => settings = null;
            }
            settings.Activate();
        }
        catch (Exception ex) { Log.Write(ex); settings = null; }
    }

    static void SetDock(bool on)
    {
        try
        {
            if (on) { Dock ??= new DockWindow(); Dock.Enable(); }
            else Dock?.Disable();
        }
        catch (Exception ex) { Log.Write(ex); Taskbar.Restore(); }
    }

    static void OnSettingsChanged()
    {
        Snap?.Enable(Store.S.EasySnap);
        Gfx.FontScale = Store.S.FontScalePct / 100f;
        Themes.Apply();
        var k = Store.S;
        string sig = $"{k.KeyToggle}|{k.KeyClipboard}|{k.KeyMic}|{k.KeyHide}|{k.KeyShelf}";
        if (sig != keysSig) RegisterHotkeys();
        if (k.Monitor != lastMonitor) { lastMonitor = k.Monitor; Island.Kick(); Island_Replace(); }
        bool dockOn = Dock?.IsOn ?? false;
        if (k.Dock != dockOn) SetDock(k.Dock);
        else Dock?.SettingsChanged();
        LiveWallpaper.Apply();
        Phone?.Apply();
        StreamMode.Poll();
        Jarvis?.Apply();
        if (k.Watchdog && !watchdogStarted) { Watchdog.StartFor(Environment.ProcessId); watchdogStarted = true; }
        Island.Kick();
    }

    static void Island_Replace()
    {
        // пересчитать монитор и масштаб острова
        Island.SetSleeping(false);
    }

    static void OnSleep(bool s)
    {
        Island.SetSleeping(s);
        Dock?.SetSleeping(s);
        if (!s) Frames.Kick();
    }

    public static void Exit()
    {
        try
        {
            Watchdog.MarkCleanExit();
            Power.Stop();
            UnregisterHotkeys();
            Native.RemoveClipboardFormatListener(Island.Hwnd);
            tray?.Dispose();
            Dock?.Disable();
            LiveWallpaper.Stop();
            Phone?.Stop();
            Jarvis?.Shutdown();
            Taskbar.Restore();
            Store.Save();
        }
        catch (Exception ex) { Log.Write(ex); }
        Application.Current.Exit();
    }
}
