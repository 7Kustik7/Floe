using Microsoft.UI.Dispatching;
using SkiaSharp;
using Windows.Media;
using Windows.Media.Control;

namespace MyNotch.Core;

/// <summary>Музыка из любого плеера. Работает на событиях Windows — без постоянного опроса.</summary>
public sealed class MediaService
{
    readonly DispatcherQueue dq;
    GlobalSystemMediaTransportControlsSessionManager mgr;
    GlobalSystemMediaTransportControlsSession cur;
    string coverKey = "";

    public bool HasSession { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    public string App { get; private set; } = "";
    public string SourceId { get; private set; } = "";
    public bool Playing { get; private set; }
    public bool Shuffle { get; private set; }
    public bool ShuffleSupported { get; private set; }
    public MediaPlaybackAutoRepeatMode Repeat { get; private set; }
    public TimeSpan Position { get; private set; }
    public TimeSpan Duration { get; private set; }
    public DateTimeOffset PositionStamp { get; private set; }
    public SKBitmap Cover { get; private set; }
    public int CoverVersion { get; private set; }
    public Windows.UI.Color CoverColor { get; private set; } = new Windows.UI.Color { A = 255, R = 48, G = 209, B = 88 };

    public event Action Changed;
    public event Action TrackChanged;
    public event Action CoverChanged;

    public MediaService(DispatcherQueue dq) { this.dq = dq; }

    public async Task StartAsync()
    {
        try
        {
            mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            mgr.CurrentSessionChanged += (s, e) => dq.TryEnqueue(Attach);
            Attach();
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    void Attach()
    {
        GlobalSystemMediaTransportControlsSession s = null;
        try { s = mgr?.GetCurrentSession(); } catch { }
        if (s == cur && s != null) return;
        if (cur != null)
        {
            cur.MediaPropertiesChanged -= OnProps;
            cur.PlaybackInfoChanged -= OnPlayback;
            cur.TimelinePropertiesChanged -= OnTimeline;
        }
        cur = s;
        HasSession = s != null;
        if (s != null)
        {
            s.MediaPropertiesChanged += OnProps;
            s.PlaybackInfoChanged += OnPlayback;
            s.TimelinePropertiesChanged += OnTimeline;
            App = PrettyApp(s.SourceAppUserModelId);
            SourceId = s.SourceAppUserModelId ?? "";
        }
        else
        {
            Title = Artist = App = ""; Playing = false; Cover = null; CoverVersion++; coverKey = "";
            TrackChanged?.Invoke();
        }
        _ = RefreshPropsAsync();
        RefreshPlayback();
        RefreshTimeline();
        Changed?.Invoke();
    }

    void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => dq.TryEnqueue(() => _ = RefreshPropsAsync());
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => dq.TryEnqueue(() => { RefreshPlayback(); Changed?.Invoke(); });
    void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) => dq.TryEnqueue(() => { RefreshTimeline(); Changed?.Invoke(); });

    async Task RefreshPropsAsync()
    {
        var s = cur;
        if (s == null) return;
        try
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (p == null || s != cur) return;
            string t = p.Title ?? "", a = p.Artist ?? "";
            bool newTrack = t != Title || a != Artist;
            Title = t; Artist = a;
            if (newTrack) TrackChanged?.Invoke();
            Changed?.Invoke();
            string key = t + "|" + a;
            // если вместо обложки пришёл значок программы — пробуем снова при каждом обновлении (сайт может прислать обложку позже)
            if (key != coverKey || coverIsIcon)
            {
                coverKey = key;
                await LoadCoverAsync(p.Thumbnail, t, a);
            }
        }
        catch (Exception ex) { Log.Write(ex); }
    }

    bool coverIsIcon;
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(8) };
    static readonly Dictionary<string, SKBitmap> onlineCovers = new();

    /// <summary>Значок программы вместо обложки: прозрачные углы (у настоящих обложек их нет).</summary>
    static bool LooksLikeIcon(SKBitmap b)
    {
        if (b == null) return true;
        int w = b.Width - 1, h = b.Height - 1, clear = 0;
        foreach (var (x, y) in new[] { (0, 0), (w, 0), (0, h), (w, h), (w / 2, 0), (0, h / 2) })
            if (b.GetPixel(x, y).Alpha < 200) clear++;
        return clear >= 3;
    }

    static SKBitmap Shrink(SKBitmap full, int size = 160)
    {
        float k = Math.Min(1f, size / (float)Math.Max(full.Width, full.Height));
        return full.Resize(new SKImageInfo(Math.Max(1, (int)(full.Width * k)), Math.Max(1, (int)(full.Height * k)), SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.High);
    }

    /// <summary>Обложка из интернета по исполнителю и названию: iTunes, затем Deezer.</summary>
    static async Task<SKBitmap> FindOnlineCoverAsync(string title, string artist)
    {
        string key = artist + "|" + title;
        if (onlineCovers.TryGetValue(key, out var cached)) return cached;
        SKBitmap result = null;
        string clean = System.Text.RegularExpressions.Regex.Replace(title, @"\s*[\(\[].*?[\)\]]", "").Trim();
        string q = Uri.EscapeDataString((artist + " " + clean).Trim());
        string url = null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(await web.GetStringAsync("https://itunes.apple.com/search?entity=song&limit=1&term=" + q));
            var res = doc.RootElement.GetProperty("results");
            if (res.GetArrayLength() > 0 && res[0].TryGetProperty("artworkUrl100", out var art)) url = art.GetString()?.Replace("100x100bb", "300x300bb");
        }
        catch { }
        if (url == null)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(await web.GetStringAsync("https://api.deezer.com/search?limit=1&q=" + q));
                var data = doc.RootElement.GetProperty("data");
                if (data.GetArrayLength() > 0) url = data[0].GetProperty("album").GetProperty("cover_medium").GetString();
            }
            catch { }
        }
        if (url != null)
        {
            try
            {
                using var full = SKBitmap.Decode(await web.GetByteArrayAsync(url));
                if (full != null) result = Shrink(full);
            }
            catch { }
        }
        onlineCovers[key] = result;
        return result;
    }

    async Task LoadCoverAsync(Windows.Storage.Streams.IRandomAccessStreamReference thumb, string title, string artist)
    {
        SKBitmap bmp = null;
        bool smallThumb = false;
        if (thumb != null)
        {
            try
            {
                using var stream = await thumb.OpenReadAsync();
                using var net = stream.AsStreamForRead();
                using var ms = new MemoryStream();
                await net.CopyToAsync(ms);
                using var full = SKBitmap.Decode(ms.ToArray());
                if (full != null && Math.Max(full.Width, full.Height) <= 72) { smallThumb = true; }   // крошечная картинка — это значок сайта
                if (full != null)
                {
                    // уменьшаем до 160 px — экономия памяти и быстрое рисование
                    int size = 160;
                    float k = Math.Min(1f, size / (float)Math.Max(full.Width, full.Height));
                    bmp = full.Resize(new SKImageInfo(Math.Max(1, (int)(full.Width * k)), Math.Max(1, (int)(full.Height * k)), SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.High);
                }
            }
            catch (Exception ex) { Log.Write(ex); }
        }
        // нет обложки или вместо неё значок браузера — ищем обложку в интернете
        coverIsIcon = smallThumb || LooksLikeIcon(bmp);
        if (coverIsIcon && title.Length > 0)
        {
            var online = Store.S.OnlineCovers ? await FindOnlineCoverAsync(title, artist) : null;
            if (title != Title || artist != Artist) return;   // пока искали, трек сменился
            if (online != null) bmp = online;
        }
        var old = Cover;
        Cover = bmp;
        CoverVersion++;
        if (bmp != null) CoverColor = Dominant(bmp);
        // старую обложку не удаляем вручную: её может ещё рисовать показ смены трека.
        // Память освободит сборщик мусора, когда на картинку никто не будет ссылаться.
        CoverChanged?.Invoke();
        Changed?.Invoke();
    }

    static Windows.UI.Color Dominant(SKBitmap b)
    {
        using var small = b.Resize(new SKImageInfo(16, 16, SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.Low);
        if (small == null) return new Windows.UI.Color { A = 255, R = 120, G = 120, B = 255 };
        var d = new byte[16 * 16 * 4];
        System.Runtime.InteropServices.Marshal.Copy(small.GetPixels(), d, 0, d.Length);
        return Dominant(d);
    }

    /// <summary>Самый «сочный» цвет обложки — для подсветки острова и эквалайзера.</summary>
    static Windows.UI.Color Dominant(byte[] d)
    {
        double r = 0, g = 0, b = 0, wsum = 0;
        for (int i = 0; i + 3 < d.Length; i += 4)
        {
            double B = d[i], G = d[i + 1], R = d[i + 2];
            double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
            double sat = max <= 0 ? 0 : (max - min) / max;
            double w = sat * sat * (max / 255.0) + 0.02;
            r += R * w; g += G * w; b += B * w; wsum += w;
        }
        if (wsum <= 0) return new Windows.UI.Color { A = 255, R = 120, G = 120, B = 255 };
        r /= wsum; g /= wsum; b /= wsum;
        double m = Math.Max(r, Math.Max(g, b));
        if (m < 160 && m > 0) { double k = 160 / m; r *= k; g *= k; b *= k; }
        return new Windows.UI.Color { A = 255, R = (byte)Math.Min(255, r), G = (byte)Math.Min(255, g), B = (byte)Math.Min(255, b) };
    }

    void RefreshPlayback()
    {
        try
        {
            var info = cur?.GetPlaybackInfo();
            Playing = info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            Shuffle = info?.IsShuffleActive ?? false;
            ShuffleSupported = info?.Controls?.IsShuffleEnabled ?? false;
            Repeat = info?.AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None;
        }
        catch { Playing = false; }
    }

    void RefreshTimeline()
    {
        try
        {
            var t = cur?.GetTimelineProperties();
            if (t == null) { Position = Duration = TimeSpan.Zero; return; }
            Duration = t.EndTime - t.StartTime;
            Position = t.Position;
            PositionStamp = t.LastUpdatedTime;
        }
        catch { }
    }

    /// <summary>Текущая позиция с учётом времени, прошедшего с последнего обновления от плеера.</summary>
    public TimeSpan CurrentPosition
    {
        get
        {
            var p = Position;
            if (Playing && PositionStamp.Year > 2000)
            {
                var add = DateTimeOffset.Now - PositionStamp;
                if (add > TimeSpan.Zero && add < TimeSpan.FromHours(3)) p += add;
            }
            if (Duration > TimeSpan.Zero && p > Duration) p = Duration;
            return p < TimeSpan.Zero ? TimeSpan.Zero : p;
        }
    }

    public async void PlayPause() { try { if (cur != null) await cur.TryTogglePlayPauseAsync(); } catch { } }
    public async void Next() { try { if (cur != null) await cur.TrySkipNextAsync(); } catch { } }
    public async void Prev() { try { if (cur != null) await cur.TrySkipPreviousAsync(); } catch { } }
    public async void ToggleShuffle() { try { if (cur != null) await cur.TryChangeShuffleActiveAsync(!Shuffle); } catch { } }

    public async void CycleRepeat()
    {
        var next = Repeat switch
        {
            MediaPlaybackAutoRepeatMode.None => MediaPlaybackAutoRepeatMode.List,
            MediaPlaybackAutoRepeatMode.List => MediaPlaybackAutoRepeatMode.Track,
            _ => MediaPlaybackAutoRepeatMode.None
        };
        try { if (cur != null) await cur.TryChangeAutoRepeatModeAsync(next); } catch { }
    }

    /// <summary>Перемотать. Полоса сразу встаёт на новое место, не дожидаясь плеера. false — плеер перемотку не дал.</summary>
    public async Task<bool> SeekAsync(TimeSpan pos)
    {
        try
        {
            if (cur == null) return false;
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            if (Duration > TimeSpan.Zero && pos > Duration - TimeSpan.FromSeconds(1)) pos = Duration - TimeSpan.FromSeconds(1);
            var t = cur.GetTimelineProperties();
            var before = (Position, PositionStamp);
            Position = pos; PositionStamp = DateTimeOffset.Now;
            Changed?.Invoke();
            bool ok = await cur.TryChangePlaybackPositionAsync((t.StartTime + pos).Ticks);
            if (!ok) { (Position, PositionStamp) = before; Changed?.Invoke(); }
            return ok;
        }
        catch { return false; }
    }

    public async void Seek(TimeSpan pos) => await SeekAsync(pos);

    /// <summary>Перемотать на столько-то секунд вперёд (+) или назад (−).</summary>
    public Task<bool> SeekBy(double seconds) => SeekAsync(CurrentPosition + TimeSpan.FromSeconds(seconds));

    /// <summary>Даёт ли текущий плеер перематывать.</summary>
    public bool CanSeek
    {
        get { try { return cur?.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled ?? false; } catch { return false; } }
    }

    public static string PrettyApp(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        string s = id;
        int bang = s.LastIndexOf('!');
        if (bang >= 0 && bang < s.Length - 1) s = s[(bang + 1)..];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
        int dot = s.LastIndexOf('.');
        if (dot >= 0 && dot < s.Length - 1) s = s[(dot + 1)..];
        if (s.Equals("app", StringComparison.OrdinalIgnoreCase)) s = id.Split('.', '_', '!')[0];
        return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
    }
}
