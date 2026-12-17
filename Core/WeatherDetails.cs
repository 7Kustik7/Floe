using System.Globalization;
using System.Text.Json;

namespace MyNotch.Core;

/// <summary>
/// Подробная погода для вкладки «Погода»: по часам и на неделю, ветер, влажность, давление,
/// солнце, осадки, УФ-индекс и «когда закончится снег/дождь». Open-Meteo, без ключа.
/// </summary>
public sealed class WeatherDetails
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public sealed record Hour(DateTime T, double Temp, int Code, double Precip, bool Day);
    public sealed record DayF(DateTime D, double Max, double Min, int Code, double Precip, double Uv, DateTime Sunrise, DateTime Sunset);

    public bool Ok { get; private set; }
    public string City = "", Error = "";
    public double Temp, Feels, Humidity, DewPoint, Pressure, WindSpeed, WindDir, Uv, PrecipToday;
    public int Code; public bool IsDay = true;
    public bool PressureFalling, PressureRising;
    public string Nowcast = "";
    public List<Hour> Hours = new();
    public List<DayF> Days = new();
    public List<double> Precip24 = new();
    public DateTime Updated;
    public event Action Changed;

    public string Emoji => WeatherService.Describe(Code, IsDay).Item1;
    public string Text => WeatherService.Describe(Code, IsDay).Item2;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public async Task RefreshAsync(bool force = false)
    {
        if (!force && Ok && (DateTime.Now - Updated).TotalMinutes < 20) return;
        var s = Store.S;
        if (!s.HasCoords) { await AppHost.Weather.RefreshAsync(true); }
        if (!s.HasCoords) { Error = "Город не найден — укажите его в Floe Studio → Виджеты"; Changed?.Invoke(); return; }
        try
        {
            string url = string.Format(Inv,
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}" +
                "&current=temperature_2m,apparent_temperature,relative_humidity_2m,dew_point_2m,pressure_msl,wind_speed_10m,wind_direction_10m,weather_code,is_day,uv_index" +
                "&hourly=temperature_2m,weather_code,precipitation,pressure_msl,is_day" +
                "&minutely_15=precipitation,snowfall" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,uv_index_max,sunrise,sunset" +
                "&wind_speed_unit=ms&timezone=auto&forecast_days=7&forecast_minutely_15=24",
                s.Lat, s.Lon);
            string json;
            try { json = await http.GetStringAsync(url); }
            catch (HttpRequestException)
            {
                // если сервис не принял какое-то поле — запрос попроще, без 15-минутных осадков и УФ «сейчас»
                url = url.Replace(",uv_index&", "&").Replace("&minutely_15=precipitation,snowfall", "").Replace("&forecast_minutely_15=24", "");
                json = await http.GetStringAsync(url);
            }
            using var d = JsonDocument.Parse(json);
            var root = d.RootElement;
            var c = root.GetProperty("current");
            if (!c.TryGetProperty("uv_index", out _) && root.TryGetProperty("daily", out var d0) && d0.TryGetProperty("uv_index_max", out var u0) && u0.GetArrayLength() > 0) { }
            double N(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
            Temp = N(c, "temperature_2m"); Feels = N(c, "apparent_temperature"); Humidity = N(c, "relative_humidity_2m");
            DewPoint = N(c, "dew_point_2m"); Pressure = N(c, "pressure_msl") * 0.750062;   // гПа → мм рт. ст.
            WindSpeed = N(c, "wind_speed_10m"); WindDir = N(c, "wind_direction_10m"); Uv = N(c, "uv_index");
            Code = (int)N(c, "weather_code"); IsDay = N(c, "is_day") > 0;
            City = s.CityName ?? s.City ?? "";

            // по часам: с текущего часа на сутки вперёд
            var h = root.GetProperty("hourly");
            var ht = h.GetProperty("time"); var htemp = h.GetProperty("temperature_2m"); var hcode = h.GetProperty("weather_code");
            var hpr = h.GetProperty("precipitation"); var hp = h.GetProperty("pressure_msl"); var hday = h.GetProperty("is_day");
            Hours.Clear(); Precip24.Clear();
            var nowHour = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
            int start = -1;
            for (int i = 0; i < ht.GetArrayLength(); i++)
            {
                var t = DateTime.Parse(ht[i].GetString()!, Inv);
                if (t < nowHour) continue;
                if (start < 0) start = i;
                if (Hours.Count >= 24) break;
                Hours.Add(new Hour(t, htemp[i].GetDouble(), hcode[i].GetInt32(), hpr[i].ValueKind == JsonValueKind.Number ? hpr[i].GetDouble() : 0, hday[i].GetInt32() == 1));
                Precip24.Add(hpr[i].ValueKind == JsonValueKind.Number ? hpr[i].GetDouble() : 0);
            }
            // тенденция давления за 3 часа
            PressureFalling = PressureRising = false;
            if (start >= 3 && hp[start].ValueKind == JsonValueKind.Number && hp[start - 3].ValueKind == JsonValueKind.Number)
            {
                double dp = hp[start].GetDouble() - hp[start - 3].GetDouble();
                PressureFalling = dp < -0.8; PressureRising = dp > 0.8;
            }

            var dd = root.GetProperty("daily");
            Days.Clear();
            for (int i = 0; i < dd.GetProperty("time").GetArrayLength(); i++)
            {
                Days.Add(new DayF(DateTime.Parse(dd.GetProperty("time")[i].GetString()!, Inv),
                    dd.GetProperty("temperature_2m_max")[i].GetDouble(), dd.GetProperty("temperature_2m_min")[i].GetDouble(),
                    dd.GetProperty("weather_code")[i].GetInt32(), N2(dd.GetProperty("precipitation_sum")[i]), N2(dd.GetProperty("uv_index_max")[i]),
                    DateTime.Parse(dd.GetProperty("sunrise")[i].GetString()!, Inv), DateTime.Parse(dd.GetProperty("sunset")[i].GetString()!, Inv)));
            }
            PrecipToday = Days.Count > 0 ? Days[0].Precip : 0;

            // «снег закончится к 13:00» — по 15-минутным осадкам
            Nowcast = "";
            if (root.TryGetProperty("minutely_15", out var m15))
            {
                var mt = m15.GetProperty("time"); var mp = m15.GetProperty("precipitation"); var ms = m15.GetProperty("snowfall");
                var now = DateTime.Now;
                bool wetNow = false; DateTime? stop = null, startAt = null; bool snow = false;
                for (int i = 0; i < mt.GetArrayLength(); i++)
                {
                    var t = DateTime.Parse(mt[i].GetString()!, Inv);
                    if (t < now.AddMinutes(-15)) continue;
                    double p = N2(mp[i]); bool sn = N2(ms[i]) > 0;
                    if (i == 0 || t <= now.AddMinutes(15)) { if (p > 0.05) { wetNow = true; snow |= sn; } continue; }
                    if (wetNow && p <= 0.05 && stop == null) stop = t;
                    if (!wetNow && p > 0.05 && startAt == null) { startAt = t; snow = sn; }
                }
                string what = L.T(snow ? "Снег" : "Дождь");
                if (wetNow && stop != null) Nowcast = string.Format(L.T("{0} закончится к {1}"), what, stop.Value.ToString("HH:mm"));
                else if (wetNow) Nowcast = string.Format(L.T("{0} — ещё несколько часов"), what);
                else if (startAt != null) Nowcast = string.Format(L.T("{0} начнётся около {1}"), what, startAt.Value.ToString("HH:mm"));
                else Nowcast = L.T("Ближайшие часы без осадков");
            }
            if (Hours.Count > 0)
            {
                double nightMin = Hours.Where(x => x.T.Hour is >= 22 or <= 5).Select(x => x.Temp).DefaultIfEmpty(Temp).Min();
                Nowcast += string.Format(L.T(", ночью {0}°"), Math.Round(nightMin).ToString("0"));
            }
            Ok = true; Error = ""; Updated = DateTime.Now;
        }
        catch (Exception ex) { Ok = false; Error = "Нет связи с сервисом погоды"; Log.Write("погода: " + ex.Message); }
        Changed?.Invoke();
    }

    static double N2(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetDouble() : 0;

    public static string WindName(double deg)
    {
        string[] n = { "Северный", "Северо-восточный", "Восточный", "Юго-восточный", "Южный", "Юго-западный", "Западный", "Северо-западный" };
        return n[(int)Math.Round(((deg % 360) + 360) % 360 / 45) % 8];
    }

    public static string UvName(double uv) => uv < 3 ? "низкий" : uv < 6 ? "умеренный" : uv < 8 ? "высокий" : uv < 11 ? "очень высокий" : "экстремальный";
}
