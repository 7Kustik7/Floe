using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
#if !NOTCHPIC
using Microsoft.UI.Dispatching;
#endif
using Microsoft.Win32;

namespace MyNotch.Core;

/// <summary>
/// Ключи ИИ и токены в settings4.json хранятся зашифрованными средствами Windows (DPAPI):
/// расшифровать их может только этот пользователь на этом компьютере. Старые открытые значения читаются и при следующем сохранении шифруются.
/// </summary>
public static class Secret
{
    const string Prefix = "dpapi:";
    static readonly byte[] Entropy = System.Text.Encoding.UTF8.GetBytes("Floe by tomscorp");

    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public int Size; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptProtectData(ref Blob dataIn, string description, ref Blob entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob dataOut);
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptUnprotectData(ref Blob dataIn, IntPtr description, ref Blob entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob dataOut);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr mem);

    static byte[] Run(byte[] input, bool protect)
    {
        var hIn = GCHandle.Alloc(input, GCHandleType.Pinned);
        var hEnt = GCHandle.Alloc(Entropy, GCHandleType.Pinned);
        try
        {
            var a = new Blob { Size = input.Length, Data = hIn.AddrOfPinnedObject() };
            var e = new Blob { Size = Entropy.Length, Data = hEnt.AddrOfPinnedObject() };
            Blob o;
            bool ok = protect ? CryptProtectData(ref a, "Floe", ref e, IntPtr.Zero, IntPtr.Zero, 1, out o)
                              : CryptUnprotectData(ref a, IntPtr.Zero, ref e, IntPtr.Zero, IntPtr.Zero, 1, out o);
            if (!ok) return null;
            var r = new byte[o.Size];
            Marshal.Copy(o.Data, r, 0, o.Size);
            LocalFree(o.Data);
            return r;
        }
        catch { return null; }
        finally { hIn.Free(); hEnt.Free(); }
    }

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        var r = Run(System.Text.Encoding.UTF8.GetBytes(plain), true);
        return r == null ? plain : Prefix + Convert.ToBase64String(r);   // если шифрование недоступно — не теряем ключ
    }

    public static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        if (!stored.StartsWith(Prefix)) return stored;                    // старый открытый ключ
        try
        {
            var r = Run(Convert.FromBase64String(stored[Prefix.Length..]), false);
            return r == null ? "" : System.Text.Encoding.UTF8.GetString(r); // файл с другого компьютера — ключ придётся ввести заново
        }
        catch { return ""; }
    }
}

public class HotKey
{
    public uint Mods { get; set; }
    public uint Vk { get; set; }
    public HotKey() { }
    public HotKey(uint mods, uint vk) { Mods = mods; Vk = vk; }

    public override string ToString()
    {
        if (Vk == 0) return "Не задано";
        var parts = new List<string>();
        if ((Mods & Native.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((Mods & Native.MOD_ALT) != 0) parts.Add("Alt");
        if ((Mods & Native.MOD_SHIFT) != 0) parts.Add("Shift");
        if ((Mods & Native.MOD_WIN) != 0) parts.Add("Win");
        parts.Add(KeyName(Vk));
        return string.Join(" + ", parts);
    }

    static string KeyName(uint vk)
    {
        if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        return vk switch
        {
            0x20 => "Пробел", 0x1B => "Esc", 0x09 => "Tab", 0x0D => "Enter", 0xC0 => "`",
            0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓",
            _ => "0x" + vk.ToString("X2")
        };
    }
}

public class ClipItem
{
    public string Text { get; set; } = "";
    public bool Pinned { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
}

public class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime? Due { get; set; }
    public bool Fired { get; set; }
}

public class WorldClock
{
    public string Name { get; set; } = "";
    public string Zone { get; set; } = "";
}

/// <summary>Сценарий Джарвиса: одна фраза — несколько команд подряд.</summary>
public class Scenario
{
    public string Name { get; set; } = "";
    public string Commands { get; set; } = "";     // команды через «;» — те же фразы, что говорят Джарвису
    public static List<Scenario> Defaults() => new()
    {
        new() { Name = "игра", Commands = "открой Steam; открой Discord; громкость 40; не беспокоить" },
        new() { Name = "учёба", Commands = "пауза; открой документы; таймер на 25 минут; не беспокоить" },
        new() { Name = "отдых", Commands = "беспокоить можно; играй; громкость 30" },
        new() { Name = "ночь", Commands = "пауза; яркость 20; громкость 10" },
    };
    public string[] Steps() => (Commands ?? "").Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Горнолыжный курорт: координаты и высоты низа и верха трасс.</summary>
public class Resort
{
    public string Name { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    public int Base { get; set; }      // низ трасс, м
    public int Top { get; set; }       // верх трасс, м
    public static Resort Amirsoy() => new() { Name = "Амирсой", Lat = 41.4867, Lon = 69.9423, Base = 1630, Top = 2290 };
}

public class AppSettings
{
    // ----- Внешний вид -----
    public string Theme { get; set; } = "obsidian";
    public bool Pill { get; set; } = true;
    public double TopOffset { get; set; } = 8;
    public double RestW { get; set; } = 190;
    public double RestH { get; set; } = 32;
    public int IdleWidthPercent { get; set; } = 100;      // 0 — скрыт до наведения к центру сверху
    public double GlassOpacity { get; set; } = 0.62;
    public bool RealBlur { get; set; } = false;           // (старое, не используется)
    public bool GlassBlur { get; set; } = true;           // размытие фона средствами Windows для «Жидкого стекла»
    public int BlurStrength { get; set; } = 22;
    public string Accent { get; set; } = "#0A84FF";
    public string Font { get; set; } = "Segoe UI Variable Text";
    public int Monitor { get; set; } = -1;                // -1 основной, -2 где курсор, 0..N

    // ----- Островок -----
    public List<string> TabOrder { get; set; } = new() { "music", "widgets", "weather", "launcher", "chat", "clipboard", "shelf", "controls", "agents", "system", "alerts" };
    public bool KeepRamLow { get; set; } = false;
    // уведомления
    public bool ToastsOnIsland { get; set; } = true;      // показывать уведомления Windows на островке
    public List<string> ExcludedApps { get; set; } = new(); // от этих программ уведомления не показываются
    public bool RelativeTime { get; set; } = false;       // «5 мин назад» вместо «14:32»
    public bool VolumePeek { get; set; } = true;          // показывать громкость, когда её меняют клавишами
    public bool ClipboardHistory { get; set; } = true;    // запоминать скопированное
    // островок
    public string Character { get; set; } = "";            // персонаж на островке ("" — нет)
    public bool CharacterHolidays { get; set; } = true;    // в праздники — праздничный персонаж
    public string Birthday { get; set; } = "";             // «14.12» — в этот день торт и шарики
    public bool CharacterMusic { get; set; } = true;
    public bool AutoUpdateGitHub { get; set; } = true;     // при запуске и раз в 6 часов ставить новую версию из релизов GitHub       // танцует вместо эквалайзера, пока играет музыка
    public bool IdleClock { get; set; } = false;
    public int IdleInfo { get; set; } = -1;                // пилюля в покое: 0 — ничего, 1 — часы, 2 — часы и погода, 3 — нагрузка ПК (-1 — ещё не выбрано)
    public bool PrivacyDots { get; set; } = true;          // точки «микрофон/камера заняты»
    public bool DownloadsPill { get; set; } = true;        // показывать идущую загрузку
    public int HolidayDecor { get; set; } = 0;             // гирлянда и снег: 0 — в праздники, 1 — всегда, 2 — нет
    public bool WaveEdge { get; set; } = true;             // жидкая волна под пилюлей под музыку
    public HotKey KeyDictate { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x44);   // Ctrl+Alt+D — голос в текст          // часы в покое, когда ничего не играет
    public bool TabWheel { get; set; } = true;            // колёсико над вкладками листает их
    // звонки
    public bool MicBanner { get; set; } = true;           // плашка при включении/выключении микрофона
    public bool VoiceWave { get; set; } = true;           // волна голоса во время звонка
    // панель
    public bool DockHideMaximized { get; set; } = false;  // уступать место развёрнутым окнам
    // виджеты
    public int WidgetSlot { get; set; } = 0;              // 0 календарь, 1 скорость сети, 2 обратный отсчёт, 3 цитата дня
    public string CountdownTitle { get; set; } = "Выходные";
    public DateTime CountdownDate { get; set; } = DateTime.Today.AddDays(7);
    // доступность
    public bool ReduceMotion { get; set; } = false;
    // виджеты: какие карточки и в каком порядке
    public List<string> WidgetList { get; set; } = new() { "weather", "clock", "timer", "calendar" };
    public bool WidgetTodo { get; set; } = true;
    // внешний вид
    public int IslandScalePct { get; set; } = 100;        // общий размер островка
    public int ProgressStyle { get; set; } = 0;           // полоса музыки: 0 волна, 1 линия, 2 точки, 3 столбики
    public int ProgressColor { get; set; } = 0;           // 0 как текст, 1 акцент, 2 цвет обложки
    public float ProgressThickness { get; set; } = 3;
    // быстрый запуск
    public List<string> LauncherPins { get; set; } = new();   // закреплённые программы (путь или «shell:AppsFolder\…»)
    public bool LauncherQuickKeys { get; set; } = true;   // Ctrl+Alt+1…6 — закреплённые программы
    public bool LauncherWeb { get; set; } = true;         // строка «Найти в интернете»
    public Dictionary<string, int> LauncherUsage { get; set; } = new();  // что чаще запускают — выше в результатах
    public HotKey KeyLauncher { get; set; } = new(Native.MOD_ALT, 0x20);                      // Alt+Пробел
    public HotKey KeyChat { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x41);     // Ctrl+Alt+A — ИИ-чат
    // привязка окон к зонам
    public bool EasySnap { get; set; } = true;
    public int SnapKey { get; set; } = 0;                 // 0 Shift, 1 Ctrl, 2 Alt
    public int SnapLayout { get; set; } = 0;              // 0 половины, 1 трети, 2 четверти, 3 главное+сбоку, 4 сетка 3×2
    // язык: system, ru, en, uz
    public string Language { get; set; } = "system";
    public int BrowserCalls { get; set; } = 1;            // звонки в браузере: 0 не считать, 1 когда говорю, 2 всегда

    // ---- Джарвис ----
    public bool Jarvis { get; set; } = false;
    public int JarvisWake { get; set; } = 0;              // 0 — слово «Джарвис», 1 — только клавиша
    public HotKey KeyJarvis { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x4A);   // Ctrl+Alt+J
    public int AiProvider { get; set; } = 0;              // 0 — Gemini, 1 — Groq
    [JsonIgnore] public string GeminiKey { get; set; } = "";      // ключи хранятся зашифрованными (Windows DPAPI)
    [JsonPropertyName("GeminiKey")] public string GeminiKeyStored { get => Secret.Protect(GeminiKey); set => GeminiKey = Secret.Unprotect(value); }
    [JsonIgnore] public string GroqKey { get; set; } = "";
    [JsonPropertyName("GroqKey")] public string GroqKeyStored { get => Secret.Protect(GroqKey); set => GroqKey = Secret.Unprotect(value); }
    public bool JarvisSpeak { get; set; } = true;
    public bool JarvisMale { get; set; } = true;
    public bool JarvisChime { get; set; } = true;
    public string JarvisVoice { get; set; } = "dmitri";   // нейроголос Piper: dmitri, denis, ruslan, irina; "windows" — голос Windows
    public int JarvisFollow { get; set; } = 5;             // сколько секунд слушать продолжение после ответа (0 — не слушать)
    public bool JarvisAskProfile { get; set; } = true;
    public bool JarvisNoName { get; set; } = true;
    public bool DoNotDisturb { get; set; } = false;
    public bool JarvisEnglish { get; set; } = true;        // понимать и английскую речь (иначе распознавание только по-русски)        // «Не беспокоить»: уведомления не всплывают на островке
    public List<Scenario> Scenarios { get; set; } = Scenario.Defaults();
    public string ScenarioTest { get; set; } = "";         // какой сценарий запустить кнопкой из Floe Studio         // «играй», «стоп», «громче» — без «Джарвис», как у Алисы
    public bool BeatSync { get; set; } = true;             // полоса трека двигается под музыку     // спрашивать профиль Chrome и аккаунт Steam, если их несколько

    // ---- Яндекс Музыка: токен для лайков без окна плеера ----
    [JsonIgnore] public string YmToken { get; set; } = "";
    [JsonPropertyName("YmToken")] public string YmTokenStored { get => Secret.Protect(YmToken); set => YmToken = Secret.Unprotect(value); }

    // ---- живые обои ----
    public bool WallpaperOn { get; set; } = false;
    public string WallpaperPath { get; set; } = "";
    public int WallpaperFit { get; set; } = 0;            // 0 заполнить, 1 вписать, 2 растянуть
    public bool WallpaperSound { get; set; } = false;
    public int WallpaperVolume { get; set; } = 30;
    public bool WallpaperPauseMax { get; set; } = true;   // пауза, когда окно развёрнуто или игра
    public bool WallpaperPauseBattery { get; set; } = true;
    public bool WallpaperAllMonitors { get; set; } = true;

    // ---- стриминг ----
    public int StreamMode { get; set; } = 1;              // 0 выкл, 1 когда открыт OBS и т. п., 2 всегда
    public bool StreamHideIsland { get; set; } = true;    // островок и панель не попадают в запись и трансляцию
    public bool StreamHideToasts { get; set; } = true;    // текст уведомлений скрыт
    public bool StreamHideClipboard { get; set; } = true;

    // ---- игры ----
    public bool GameReport { get; set; } = true;          // после игры — сколько играли и что пропущено
    public List<string> GameApps { get; set; } = new();   // всегда считать игрой
    public List<string> GameIgnore { get; set; } = new(); // никогда не засыпать

    // ---- ИИ-агенты ----
    public bool Agents { get; set; } = true;
    public bool AgentNotify { get; set; } = true;
    public bool AgentInIsland { get; set; } = true;       // крутилка и время в свёрнутом островке

    // ---- телефон ----
    public bool PhoneOn { get; set; } = false;
    public int PhonePort { get; set; } = 8765;
    [JsonIgnore] public string PhoneToken { get; set; } = "";
    [JsonPropertyName("PhoneToken")] public string PhoneTokenStored { get => Secret.Protect(PhoneToken); set => PhoneToken = Secret.Unprotect(value); }
    public bool PhoneAllowPower { get; set; } = true;     // блокировка и выключение экрана с телефона
    // первый запуск
    public bool WelcomeDone { get; set; } = false;
    // доп. горячие клавиши
    public HotKey KeyPlay { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x50);   // P
    public HotKey KeyNext { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x27);   // →
    public HotKey KeyPrev { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x25);   // ←
    public HotKey KeyShot { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x53);   // S
    public HotKey KeyColor { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x43);  // C
    public HotKey KeyLock { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x4C);   // L
    public bool SkiWeather { get; set; } = true;          // карточка «Амирсой» в виджетах
    public bool SkiView { get; set; } = false;            // сейчас показана погода курорта
    public List<Resort> Resorts { get; set; } = new() { Resort.Amirsoy() };
    public int ResortIndex { get; set; } = 0;              // какой курорт сейчас на карточке
    public int DockTrayInline { get; set; } = 3;          // сколько значков трея показывать прямо на панели
    public int FontScalePct { get; set; } = 100;          // размер шрифта, %
    public int ExpandedWidthPct { get; set; } = 100;      // ширина открытого островка, %
    public List<string> TabsOff { get; set; } = new() { "clipboard", "controls", "agents", "system", "alerts" };   // новичку — только главные вкладки, остальные включаются в Floe Studio
    public int HoverDelay { get; set; } = 140;
    public int AutoHideUp { get; set; } = 1;              // 0 выкл, 1 только в Chrome, 2 любое окно у верхнего края, 3 всегда
    public int ExpandedHeight { get; set; } = 300;        // высота открытого островка, px (ширина не меняется)
    public int CollapsedText { get; set; } = 1;           // музыка в свёрнутом виде: 0 ничего, 1 название, 2 строка текста песни
    public int RevealDelay { get; set; } = 250;           // сколько держать курсор у края, чтобы выехал
    public int Speed { get; set; } = 1;                   // 0 плавная, 1 стандартная, 2 быстрая
    public bool HoverGrow { get; set; } = true;
    public bool DragOpens { get; set; } = true;
    public bool Lyrics { get; set; } = true;
    public bool OnlineCovers { get; set; } = true;        // искать обложку в iTunes/Deezer, если плеер её не дал
    public bool EqAnimation { get; set; } = true;
    public bool TrackPeek { get; set; } = true;

    // ----- Поведение -----
    public bool SleepInFullscreen { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;          // обновления, положенные в папку проекта
    public bool Watchdog { get; set; } = true;

    // ----- Виджеты -----
    public string City { get; set; } = "Ташкент";
    public bool HasCoords { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string CityName { get; set; } = "";
    public List<WorldClock> Clocks { get; set; } = new()
    {
        new WorldClock { Name = "Москва", Zone = "Europe/Moscow" },
        new WorldClock { Name = "Рим", Zone = "Europe/Rome" }
    };
    public int FocusMinutes { get; set; } = 25;
    public List<TodoItem> Todos { get; set; } = new();

    // ----- Буфер -----
    public List<ClipItem> Pinned { get; set; } = new();
    public int ClipMax { get; set; } = 60;

    // ----- Нижняя панель -----
    public bool Dock { get; set; } = false;
    public bool DockMagnify { get; set; } = true;
    public bool DockAutoHide { get; set; } = false;
    public List<string> DockPinned { get; set; } = new();
    public bool DockSearch { get; set; } = true;
    public bool DockTaskView { get; set; } = true;
    public bool DockTray { get; set; } = true;
    public bool DockLang { get; set; } = true;
    public bool DockPreviews { get; set; } = true;
    public bool DockTrayIcons { get; set; } = true;
    // вид панели — под себя
    public int DockSizePct { get; set; } = 100;       // размер 80–130 %
    public int DockAlign { get; set; } = 0;           // 0 — по центру, 1 — слева
    public int DockGap { get; set; } = 8;             // отступ от низа экрана, 0–24
    public int DockShape { get; set; } = 0;           // 0 — скруглённая, 1 — капсула, 2 — почти прямая
    public int DockOpacity { get; set; } = 100;       // непрозрачность фона, 50–100 %
    public bool DockSmartHide { get; set; } = false;  // уезжать, когда окно заходит на панель
    public bool DockStart { get; set; } = true;       // кнопка «Пуск»
    public bool DockClockDate { get; set; } = true;   // дата под часами
    public bool DockClockSeconds { get; set; } = false;

    // ----- Горячие клавиши -----
    public HotKey KeyToggle { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x4E);
    public HotKey KeyClipboard { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x56);
    public HotKey KeyMic { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x4D);
    public HotKey KeyHide { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x48);
    public HotKey KeyShelf { get; set; } = new(Native.MOD_CONTROL | Native.MOD_ALT, 0x46);

    public string LastVersion { get; set; } = "";

    public static readonly string[] AllTabs = { "music", "widgets", "weather", "launcher", "chat", "clipboard", "shelf", "controls", "agents", "system", "alerts" };

    public void Fix()
    {
        TabOrder ??= new(); TabsOff ??= new(); GameApps ??= new(); GameIgnore ??= new(); WallpaperPath ??= ""; PhoneToken ??= ""; YmToken ??= ""; GeminiKey ??= ""; GroqKey ??= ""; KeyJarvis ??= new HotKey(Native.MOD_CONTROL | Native.MOD_ALT, 0x4A); Character ??= ""; KeyDictate ??= new HotKey(Native.MOD_CONTROL | Native.MOD_ALT, 0x44); if (IdleInfo < 0) IdleInfo = IdleClock ? 1 : 2; IdleInfo = Math.Clamp(IdleInfo, 0, 3); HolidayDecor = Math.Clamp(HolidayDecor, 0, 2); Resorts ??= new(); ResortIndex = Resorts.Count == 0 ? 0 : Math.Clamp(ResortIndex, 0, Resorts.Count - 1); Birthday ??= ""; KeyChat ??= new HotKey(Native.MOD_CONTROL | Native.MOD_ALT, 0x41); JarvisWake = Math.Clamp(JarvisWake, 0, 1); JarvisVoice ??= "dmitri"; ScenarioTest ??= ""; Scenarios ??= new(); JarvisFollow = Math.Clamp(JarvisFollow, 0, 20); AiProvider = Math.Clamp(AiProvider, 0, 1); WallpaperFit = Math.Clamp(WallpaperFit, 0, 2); WallpaperVolume = Math.Clamp(WallpaperVolume, 0, 100); StreamMode = Math.Clamp(StreamMode, 0, 2); PhonePort = Math.Clamp(PhonePort, 1024, 65000); SnapKey = Math.Clamp(SnapKey, 0, 3); SnapLayout = Math.Clamp(SnapLayout, 0, 5); ExcludedApps ??= new(); WidgetList ??= new(); LauncherPins ??= new(); LauncherUsage ??= new(); IslandScalePct = Math.Clamp(IslandScalePct, 80, 130); ProgressStyle = Math.Clamp(ProgressStyle, 0, 9); ProgressColor = Math.Clamp(ProgressColor, 0, 2); ProgressThickness = Math.Clamp(ProgressThickness, 2, 6);
        if (WidgetSlot > 0) { int i = WidgetList.IndexOf("calendar"); string w = WidgetSlot == 1 ? "net" : WidgetSlot == 2 ? "countdown" : "quote"; if (i >= 0) WidgetList[i] = w; else WidgetList.Add(w); WidgetSlot = 0; } WidgetSlot = Math.Clamp(WidgetSlot, 0, 3); CountdownTitle ??= ""; Pinned ??= new(); Todos ??= new(); Clocks ??= new(); DockPinned ??= new();
        TabOrder = TabOrder.Where(t => AllTabs.Contains(t)).Distinct().ToList();
        foreach (var t in AllTabs) if (!TabOrder.Contains(t)) TabOrder.Add(t);
        if (TabOrder.All(t => TabsOff.Contains(t))) TabsOff.Clear();
        KeyToggle ??= new(); KeyClipboard ??= new(); KeyMic ??= new(); KeyHide ??= new(); KeyShelf ??= new();
        RestW = Math.Clamp(RestW, 110, 320); RestH = Math.Clamp(RestH, 24, 44);
        TopOffset = Math.Clamp(TopOffset, 2, 20); GlassOpacity = Math.Clamp(GlassOpacity, 0.2, 1);
        HoverDelay = Math.Clamp(HoverDelay, 0, 500); AutoHideUp = Math.Clamp(AutoHideUp, 0, 3); ExpandedHeight = Math.Clamp(ExpandedHeight, 250, 400); FontScalePct = Math.Clamp(FontScalePct, 80, 120); DockTrayInline = Math.Clamp(DockTrayInline, 0, 10); DockSizePct = Math.Clamp(DockSizePct, 80, 130); DockAlign = Math.Clamp(DockAlign, 0, 1); DockGap = Math.Clamp(DockGap, 0, 24); DockShape = Math.Clamp(DockShape, 0, 2); DockOpacity = Math.Clamp(DockOpacity, 50, 100); ExpandedWidthPct = Math.Clamp(ExpandedWidthPct, 80, 110); CollapsedText = Math.Clamp(CollapsedText, 0, 2); RevealDelay = Math.Clamp(RevealDelay, 0, 1000); Speed = Math.Clamp(Speed, 0, 2);
        IdleWidthPercent = Math.Clamp(IdleWidthPercent, 0, 100); BrowserCalls = Math.Clamp(BrowserCalls, 0, 2); BlurStrength = Math.Clamp(BlurStrength, 4, 60);
        ClipMax = Math.Clamp(ClipMax, 10, 200); FocusMinutes = Math.Clamp(FocusMinutes, 1, 180);
    }
}

public static class Store
{
    public static readonly string Dir = PrepareDir();

    /// <summary>Папка данных Floe. При первом запуске после переименования переносит настройки, буфер и журнал из старой папки MyNotch.</summary>
    static string PrepareDir()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = System.IO.Path.Combine(root, "Floe"), old = System.IO.Path.Combine(root, "MyNotch");
        try
        {
            if (!Directory.Exists(dir) && Directory.Exists(old))
            {
                foreach (var f in Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories))
                {
                    string to = System.IO.Path.Combine(dir, System.IO.Path.GetRelativePath(old, f));
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
                    try { File.Copy(f, to, false); } catch { }
                }
            }
        }
        catch { }
        return dir;
    }
    static string FilePath => System.IO.Path.Combine(Dir, "settings4.json");
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
#if !NOTCHPIC
    static DispatcherQueueTimer saveTimer;
#endif
    /// <summary>Время последней записи файла этим процессом — чтобы отличать свои записи от чужих (Notchpic).</summary>
    public static DateTime LastSaveUtc;

    public static AppSettings S { get; private set; } = new();
    public static event Action Changed;

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath)) { S = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opt) ?? new AppSettings(); LastSaveUtc = File.GetLastWriteTimeUtc(FilePath); }
        }
        catch (Exception ex) { Log.Write(ex); S = new AppSettings(); }
        S.Fix();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(S, Opt));
            File.Move(tmp, FilePath, true); // атомарно: файл настроек не побьётся при сбое
            LastSaveUtc = File.GetLastWriteTimeUtc(FilePath);
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    public static string SettingsFile => FilePath;

    /// <summary>Файл настроек изменили снаружи (в Notchpic) — перечитать и применить.</summary>
    public static bool ReloadIfExternal()
    {
        try
        {
            if (!File.Exists(FilePath)) return false;
            var t = File.GetLastWriteTimeUtc(FilePath);
            if (Math.Abs((t - LastSaveUtc).TotalMilliseconds) < 1) return false; // это наша же запись
            var fresh = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opt);
            if (fresh == null) return false;
            fresh.Fix();
            S = fresh; LastSaveUtc = t;
            try { Changed?.Invoke(); } catch (Exception ex) { Log.Write(ex); }
            return true;
        }
        catch (Exception ex) { Log.Write("reload: " + ex.Message); return false; }
    }

    /// <summary>Для Notchpic: перед записью подтянуть с диска то, что меняет сам MyNotch (закреплённое, дела, координаты).</summary>
    public static void SaveMerged()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var disk = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opt);
                if (disk != null)
                {
                    S.Pinned = disk.Pinned ?? S.Pinned;
                    S.Todos = disk.Todos ?? S.Todos;
                    S.LastVersion = disk.LastVersion;
                    S.SkiView = disk.SkiView;
                    if (string.IsNullOrEmpty(S.PhoneToken)) S.PhoneToken = disk.PhoneToken;
                    if (string.Equals(disk.City, S.City, StringComparison.OrdinalIgnoreCase))
                    { S.HasCoords = disk.HasCoords; S.Lat = disk.Lat; S.Lon = disk.Lon; S.CityName = disk.CityName; }
                }
            }
        }
        catch { }
        S.Fix();
        Save();
    }

    public static void SaveSoon()
    {
#if NOTCHPIC
        Save(); return;
#else
        var dq = DispatcherQueue.GetForCurrentThread();
        if (dq == null) { Save(); return; }
        if (saveTimer == null)
        {
            saveTimer = dq.CreateTimer();
            saveTimer.Interval = TimeSpan.FromMilliseconds(700);
            saveTimer.IsRepeating = false;
            saveTimer.Tick += (s, e) => Save();
        }
        saveTimer.Stop();
        saveTimer.Start();
#endif
    }

    public static void Notify()
    {
        S.Fix();
        SaveSoon();
        try { Changed?.Invoke(); } catch (Exception ex) { Log.Write(ex); }
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Autostart
    {
        get
        {
            try { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Floe") != null || k?.GetValue("MyNotch") != null; }
            catch { return false; }
        }
        set
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (k == null) return;
                // путь всегда к самому Floe.exe (настройки могут менять и из Floe Studio)
                k.DeleteValue("MyNotch", false);      // запись от старого имени
                if (value) k.SetValue("Floe", "\"" + System.IO.Path.Combine(AppContext.BaseDirectory, "Floe.exe") + "\"");
                else k.DeleteValue("Floe", false);
            }
            catch { }
        }
    }

    public static bool IsWin11
    {
        get
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                return int.TryParse(Convert.ToString(k?.GetValue("CurrentBuildNumber")), out int b) && b >= 22000;
            }
            catch { return false; }
        }
    }
}

public static class Log
{
    static readonly string FilePath = System.IO.Path.Combine(Store.Dir, "log.txt");
    public static void Write(Exception ex) => Write(ex?.ToString());
    public static void Write(string s)
    {
        try
        {
            Directory.CreateDirectory(Store.Dir);
            var fi = new FileInfo(FilePath);
            if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
            File.AppendAllText(FilePath, DateTime.Now.ToString("s") + "  v4  " + s + Environment.NewLine);
        }
        catch { }
    }
}
