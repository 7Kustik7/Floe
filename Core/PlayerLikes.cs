using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MyNotch.Core;

/// <summary>
/// «Нравится» для того плеера, который сейчас играет: Яндекс Музыка, Spotify (приложение и сайт),
/// YouTube Music, VK Музыка, Apple Music. Работает через кнопку в окне плеера, без входа в аккаунт.
/// </summary>
public static class PlayerLikes
{
    public enum Player { None, Yandex, Spotify, YouTubeMusic, VK, Apple }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

    static Player cached = Player.None; static string cachedFor = ""; static long cachedAt;

    /// <summary>Кто сейчас играет (по источнику музыки в Windows и заголовкам окон).</summary>
    public static Player Current
    {
        get
        {
            var m = AppHost.Media;
            if (!m.HasSession) return Player.None;
            string src = (m.SourceId ?? "").ToLowerInvariant();
            long now = Environment.TickCount64;
            if (src == cachedFor && now - cachedAt < 4000) return cached;
            cachedFor = src; cachedAt = now;
            Player p = Player.None;
            if (src.Contains("spotify")) p = Player.Spotify;
            else if (src.Contains("yandex.music") || src.Contains("yandexmusic") || src.Contains("яндекс")) p = Player.Yandex;
            else if (src.Contains("applemusic") || src.Contains("apple.music") || src.Contains("itunes")) p = Player.Apple;
            else
            {
                // браузер: смотрим, какая вкладка с музыкой открыта
                if (FindTitle("YouTube Music") != IntPtr.Zero) p = Player.YouTubeMusic;
                else if (FindTitle("Spotify") != IntPtr.Zero) p = Player.Spotify;
                else if (YandexMusic.FindWindow() != IntPtr.Zero) p = Player.Yandex;
                else if (FindTitle("VK Музыка") != IntPtr.Zero || FindTitle("VK Music") != IntPtr.Zero) p = Player.VK;
            }
            return cached = p;
        }
    }

    /// <summary>Есть ли у этого плеера «Не нравится».</summary>
    public static bool HasDislike(Player p) => p is Player.Yandex or Player.YouTubeMusic;

    public static string Name(Player p) => p switch
    {
        Player.Yandex => "Яндекс Музыка", Player.Spotify => "Spotify", Player.YouTubeMusic => "YouTube Music",
        Player.VK => "VK Музыка", Player.Apple => "Apple Music", _ => "Музыка",
    };

    static IntPtr FindTitle(string part)
    {
        IntPtr found = IntPtr.Zero;
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (Native.TitleOf(h).Contains(part, StringComparison.OrdinalIgnoreCase)) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static IntPtr ProcWindow(params string[] names)
    {
        foreach (var n in names)
            foreach (var p in Process.GetProcessesByName(n))
            {
                IntPtr h = p.MainWindowHandle; p.Dispose();
                if (h != IntPtr.Zero) return h;
            }
        return IntPtr.Zero;
    }

    // названия кнопок на русском и английском
    static bool SpotifyLike(string n) => !SpotifyUnlike(n) && (n.Contains("добавить в любимые") || n.Contains("сохранить в любимые") || n.Contains("add to liked") || n.Contains("save to your library") || n.Contains("сохранить в медиатек") || n.Contains("добавить в медиатек"));
    static bool SpotifyUnlike(string n) => n.Contains("удалить из любимых") || n.Contains("remove from liked") || n.Contains("remove from your library") || n.Contains("удалить из медиатеки");
    static bool YtLike(string n) => n == "нравится" || n == "like" || n.StartsWith("нравится ") || n.StartsWith("like ") || n.Contains("отметка «нравится»");
    static bool YtDislike(string n) => n == "не нравится" || n == "dislike" || n.StartsWith("не нравится") || n.StartsWith("dislike");
    static bool AnyLike(string n) => n.Contains("нравится") || n.Contains("like") || n.Contains("добавить в мою музыку") || n.Contains("add to my music") || n.Contains("любим") || n.Contains("favorite") || n.Contains("избранное");
    static bool Never(string n) => false;

    /// <summary>Поставить «нравится» (или «не нравится») текущему треку. Вызывать не из потока интерфейса.</summary>
    public static string Rate(bool like)
    {
        if (like) AppHost.Dq?.TryEnqueue(() => AppHost.Island?.Mood(MyNotch.Render.Characters.Happy, 3));   // персонаж радуется лайку
        var p = Current;
        switch (p)
        {
            case Player.Yandex: return YandexMusic.Rate(like);
            case Player.Spotify:
            {
                if (!like) { AppHost.Dq?.TryEnqueue(() => AppHost.Media.Next()); return "В Spotify нет «Не нравится» — переключаю дальше"; }
                IntPtr h = ProcWindow("Spotify");
                if (h == IntPtr.Zero) h = FindTitle("Spotify");
                if (h == IntPtr.Zero) return "Окно Spotify не найдено";
                string r = YandexMusic.ClickRate(h, true, SpotifyLike, Never, "spotify", "Добавлено в любимые ♥", null);
                if (r != null) return r;
                // запасной путь для приложения: сочетание Alt+Shift+B («нравится» в Spotify для Windows)
                if (ProcWindow("Spotify") == h) return ShortcutIn(h, "alt+shift+b") ? "Добавлено в любимые ♥" : "Не получилось нажать «Нравится» в Spotify";
                return "Кнопка «Добавить в любимые» не найдена — возможно, трек уже там";
            }
            case Player.YouTubeMusic:
            {
                IntPtr h = FindTitle("YouTube Music");
                return YandexMusic.ClickRate(h, like, YtLike, YtDislike, "youtube music", like ? "Нравится ♥" : "Не нравится", null)
                       ?? "Кнопка не найдена — откройте вкладку YouTube Music";
            }
            case Player.VK:
            {
                IntPtr h = FindTitle("VK Музыка"); if (h == IntPtr.Zero) h = FindTitle("VK Music");
                return YandexMusic.ClickRate(h, true, AnyLike, Never, "vk музыка", "Добавлено ♥", null) ?? "Кнопка не найдена";
            }
            case Player.Apple:
            {
                IntPtr h = ProcWindow("AppleMusic", "iTunes");
                return h == IntPtr.Zero ? "Окно Apple Music не найдено" : YandexMusic.ClickRate(h, true, AnyLike, Never, "apple music", "В избранном ♥", null) ?? "Кнопка не найдена";
            }
        }
        return "Этот плеер не умеет «нравится»";
    }

    /// <summary>Коротко переключиться в окно плеера, нажать сочетание и вернуть фокус.</summary>
    static bool ShortcutIn(IntPtr h, string combo)
    {
        IntPtr prev = Native.GetForegroundWindow();
        bool wasMin = IsIconic(h);
        try
        {
            if (wasMin) ShowWindow(h, 4);   // SHOWNOACTIVATE
            SetForegroundWindow(h);
            Thread.Sleep(120);
            bool ok = Native.GetForegroundWindow() == h && RemoteInput.Combo(combo);
            Thread.Sleep(80);
            return ok;
        }
        finally
        {
            if (wasMin) ShowWindow(h, 6);   // SW_MINIMIZE
            if (prev != IntPtr.Zero) SetForegroundWindow(prev);
        }
    }
}
