using SkiaSharp;

namespace MyNotch.Render;

/// <summary>
/// Пиксельные персонажи Floe (16×16): райдеры, мото, праздники и разное.
/// Двигаются сами: покачиваются в покое, танцуют под музыку (в такт, если включено «Под бит»),
/// мерцают снежинками и крутят колёсами, поворачиваются к курсору.
/// </summary>
public static class Characters
{
    public sealed record Info(string Id, string Name, string Cat, string[] Rows);

    public static readonly (string id, string name)[] Cats = { ("riders", "Райдеры"), ("moto", "Мото"), ("holiday", "Праздники"), ("misc", "Разное") };

    static readonly Dictionary<char, SKColor> Pal = new()
    {
        ['k'] = new(24, 24, 30), ['w'] = new(245, 245, 250), ['g'] = new(175, 178, 190), ['d'] = new(95, 98, 110), ['r'] = new(235, 64, 64), ['R'] = new(150, 30, 40), ['o'] = new(255, 150, 40), ['y'] = new(255, 214, 60), ['G'] = new(60, 200, 100), ['F'] = new(30, 120, 60), ['b'] = new(60, 130, 255), ['B'] = new(30, 60, 150), ['c'] = new(90, 210, 255), ['p'] = new(150, 90, 255), ['P'] = new(255, 120, 180), ['n'] = new(140, 90, 50), ['N'] = new(90, 55, 30), ['s'] = new(250, 205, 165), ['S'] = new(225, 240, 255), ['t'] = new(40, 190, 170), ['m'] = new(220, 60, 200), ['l'] = new(255, 240, 170), ['q'] = new(60, 60, 70), ['x'] = new(255, 255, 255), ['z'] = new(95, 98, 110),
    };

    public static readonly Info[] All =
    {
        new("boarder", "Сноубордист", "riders", new[] {
            "................", "......kkkk......", ".....krrrrk.....", ".....kcccck.....",
            ".....kssssk.....", "......kkkk......", ".....krrrrk.....", "....krrrrrrk....",
            "...ks.rrrr.sk...", ".....kBBBBk.....", ".....kB..Bk.....", "....kkk..kkk....",
            "..kkkkkkkkkkkk..", ".kyyyyyyyyyyyyk.", "..kkkkkkkkkkkk..", "...x......x.....",
        }),
        new("boarder_girl", "Сноубордистка", "riders", new[] {
            "................", "......kkkk......", ".....kppppk.....", "....Pkcccck.....",
            "...PPkssssk.....", "....P.kkkk......", ".....kppppk.....", "....kppppppk....",
            "...ks.pppp.sk...", ".....kqqqqk.....", ".....kq..qk.....", "....kkk..kkk....",
            "..kkkkkkkkkkkk..", ".kccccccccccccck", "..kkkkkkkkkkkk..", ".....x.....x....",
        }),
        new("freerider", "Фрирайдер", "riders", new[] {
            "................", ".......kkkk.....", "......kooook....", "......kcccck....",
            "......kssssk....", ".......kkkk.....", "....skooooook...", ".....kooooook.s.",
            "......kddddk....", ".....kdk..kdk...", "....kkk....kkk..", ".kkkkkkkkkkkkkk.",
            "kGGGGGGGGGGGGGGk", ".kkkkkkkkkkkkkk.", "..x..x....x..x..", "x......x.......x",
        }),
        new("skier", "Лыжник", "riders", new[] {
            "................", "......kkkk......", ".....kbbbbk.....", ".....kcccck.....",
            ".....kssssk.....", "......kkkk......", "...g.kbbbbk.g...", "...gkbbbbbbkg...",
            "...g..bbbb..g...", "...g.kqqqqk.g...", "...g.kq..qk.g...", "...g.kq..qk.g...",
            "rrrrrrrrrrrrrrrr", "..kg......kk....", "................", "....x.......x...",
        }),
        new("skier_girl", "Лыжница", "riders", new[] {
            "................", "......kyk.......", ".....kmmmmk.....", ".....kcccck.....",
            "....mkssssk.....", "....m.kkkk......", "...g.kmmmmk.g...", "...gkmmmmmmkg...",
            "...g..mmmm..g...", "...g.kwwwwk.g...", "...g.kw..wk.g...", "...g.kw..wk.g...",
            "yyyyyyyyyyyyyyyy", "..kg......kk....", "................", "..x.......x.....",
        }),
        new("jumper", "Прыжок", "riders", new[] {
            "...x........x...", "......kkkk......", ".....kttttk.....", ".....kcccck.....",
            "..s..kssssk..s..", "..kk..kkkk..kk..", "...kkttttttkk...", ".....kttttk.....",
            ".....kBBBBk.....", "....kB.kk.Bk....", "...kkk....kkk...", "..kkkkkkkkkkkk..",
            ".kooooooooooook.", "..kkkkkkkkkkkk..", "................", "....x......x....",
        }),
        new("yeti", "Йети на борде", "riders", new[] {
            "................", ".....kkkkkk.....", "....kSSSSSSk....", "...kSSkSSkSSk...",
            "...kSSSSSSSSk...", "...kSSkkkkSSk...", "..kSSSSrrSSSSk..", ".kSSkSSSSSSkSSk.",
            ".kSk.kSSSSk.kSk.", ".....kSSSSk.....", ".....kS..Sk.....", "....kkk..kkk....",
            "..kkkkkkkkkkkk..", ".kppppppppppppk.", "..kkkkkkkkkkkk..", "..x....x.....x..",
        }),
        new("moto_sport", "Спортбайк", "moto", new[] {
            "................", "................", "........kkkk....", ".......krrrrk...",
            ".......kcccck...", "....kkkkrrrrk...", "...krrrrrrrrrk..", "..krrrwwrrrrrrk.",
            ".kkrrrrrrrrrRRk.", "kRRkkkkkkkkkkRRk", "kzzk........kzzk", "kzdzk......kzdzk",
            "kzzk........kzzk", ".kk..........kk.", "................", "................",
        }),
        new("chopper", "Чоппер", "moto", new[] {
            "................", "..........kk....", ".........kgk....", "....kkkk.kgk....",
            "...knnnnkkk.....", "...kssssk.......", "..kkNNNNkkk.....", ".kdNNNNNNNdk....",
            "kdddkkkkkkddkk..", "kzzk.......kzzk.", "zdzzk.....kzzdzk", "kzzk.......kzzk.",
            ".kk.........kk..", "................", "................", "................",
        }),
        new("enduro", "Мотокросс", "moto", new[] {
            "................", ".......kkkkk....", "......kGGGGGk...", "......kGcccGk...",
            "......kkkkkk....", "....kkkGGGGk....", "...kGGGGGGGGk...", "..kwwkGGGGkGGk..",
            ".kdddkkkkkkkddk.", "kzzzk......kzzzk", "zdddz......zdddz", "kzzzk......kzzzk",
            ".kkk........kkk.", "n.n..........n.n", "................", "................",
        }),
        new("helmet", "Шлем", "moto", new[] {
            "................", "....kkkkkkk.....", "...krrrrrrrkk...", "..krrrrrrrrrrk..",
            ".krrwwrrrrrrrrk.", ".krrrrrrrrrrrrk.", ".kkkkkkkkkkkrrk.", ".kcccccccccckrk.",
            ".kcwcccccccckrk.", ".kccccccccccRrk.", ".kkkkkkkkkkkRRk.", "..kRRRRRRRRRRk..",
            "...kkkkkkkkkk...", "................", "................", "................",
        }),
        new("scooter", "Скутер", "moto", new[] {
            "................", "................", "..........kk....", ".........ktk....",
            ".....kkk.ktk....", "....kyyyk.k.....", "....kssk..k.....", "...kkttkk.k.....",
            "..ktttttttkk....", ".kttttkkkkttk...", "kzzk......kzzk..", "zdzz......zzdz..",
            "kzzk......kzzk..", ".kk........kk...", "................", "................",
        }),
        new("snowman", "Снеговик", "holiday", new[] {
            "......kkkk......", ".....kddddk.....", "....kkkkkkkk....", ".....kwwwwk.....",
            "....kwkwwkwk....", "....kwwowwwk....", ".....kwwwwk.....", "...rrrrrrrrr....",
            "...kwwwwwwwwk...", "n.kwwwkwwwwwwk.n", ".nkwwwwwwwwwwkn.", "..kwwwwkwwwwwk..",
            "..kwwwwwwwwwwk..", "...kkkkkkkkkk...", ".x....x....x....", "...x......x....x",
        }),
        new("santa", "Дед Мороз", "holiday", new[] {
            "...........w....", "......kkkkkr....", ".....krrrrrrk...", "....kwwwwwwwwk..",
            "....kssssssk....", "....kskssksk....", "....kwssPsswk...", "....kwwwwwwwk...",
            "...krkwwwwwkrk..", "..krrrkwwwkrrrk.", "..krrrrkkkrrrrk.", "..kkkkkyykkkkkk.",
            "...krrrrrrrrrk..", "...kNNk...kNNk..", "....x......x....", "..x.....x.....x.",
        }),
        new("tree", "Ёлка", "holiday", new[] {
            ".......y........", "......yyy.......", ".......k........", "......kGk.......",
            ".....kGrGk......", "....kGGGGGk.....", "...kGGyGGbGk....", "....kGGGGGk.....",
            "...kGrGGGGyGk...", "..kGGGGGGGGGGk..", ".kGbGGGrGGGGyGk.", "..kkkkkkkkkkkk..",
            "......knnk......", "......knnk......", ".....kkkkkk.....", "..x.......x.....",
        }),
        new("gift", "Подарок", "holiday", new[] {
            "................", "....kk....kk....", "...kyyk..kyyk...", "....kyykkyyk....",
            ".....kyyyyk.....", "..kkkkkyykkkkk..", "..kmmmmyymmmmk..", "..kmmmmyymmmmk..",
            "..kyyyyyyyyyyk..", "..kmmmmyymmmmk..", "..kmkmmyymmkmk..", "..kmmmmyymmmmk..",
            "..kmmmkyykmmmk..", "..kkkkkkkkkkkk..", "................", "..x.........x...",
        }),
        new("cake", "Торт", "holiday", new[] {
            "......o.o.o.....", "......y.y.y.....", "......k.k.k.....", "......P.b.G.....",
            "....kkkkkkkkk...", "...kwwwwwwwwwk..", "...kwPwwPwwPwk..", "...kPPPPPPPPPk..",
            "...knnknnnnknk..", "...knnnnnnnnnk..", "..kwwwwwwwwwwwk.", "..kPPwPPPwPPPPk.",
            "..knnnnnnnnnnnk.", "..knnnnnnnnnnnk.", "..kkkkkkkkkkkkk.", "................",
        }),
        new("balloon", "Шарик", "holiday", new[] {
            "................", ".....kkkkk......", "....kbbbbbk.....", "...kbwbbbbbk....",
            "...kbwbbbbbk....", "...kbbbbbbbk....", "...kbkbbbkbk....", "...kbbbbbbbk....",
            "...kbbkkkbbk....", "....kbbbbbk.....", ".....kbbbk......", "......kbk.......",
            ".......k........", "......k.........", ".......k........", "......k.........",
        }),
        new("pumpkin", "Тыква", "holiday", new[] {
            "................", ".......kk.......", "......kFFk......", "....kkkkkkkk....",
            "...koookoookk...", "..kooookoooook..", "..kokykoookykok.", ".koookyokoykook.",
            ".koooooooooooook", ".kookyyyyyyykook", ".koookykykyooook", "..kooookkkoooook",
            "...koookoooookk.", "....kkkkkkkkk...", "................", "................",
        }),
        new("ghost", "Призрак", "holiday", new[] {
            "................", ".....kkkkk......", "....kwwwwwk.....", "...kwwwwwwwk....",
            "...kwkwwwkwk....", "...kwkwwwkwk....", "...kwwwwwwwk....", "...kwwwkwwwk....",
            "..kwwwwwwwwwk...", "..kwwwwwwwwwk...", "..kwwwwwwwwwk...", "..kwwwwwwwwwk...",
            "..kwkwwkwwkwk...", "..kk.kk.kk.kk...", "................", "................",
        }),
        new("bat", "Летучая мышь", "holiday", new[] {
            "................", "................", "................", "......k..k......",
            "......kkkk......", "k....kqqqqk....k", "kk..kqrqqrqk..kk", "kqk.kqqqqqqk.kqk",
            "kqqkkqqwwqqkkqqk", "kqqqqqqqqqqqqqqk", ".kqqkqqqqqqkqqk.", "..kk.kqqqqk.kk..",
            "......k..k......", "................", "................", "................",
        }),
        new("cat", "Котик", "misc", new[] {
            "................", "...k.......k....", "..kok.....kok...", "..koookkkoook...",
            "..kooooooooook..", "..kokkoooookkok.", "..kogkoooooogok.", "..koooookoooook.",
            "...koooPPoooook.", "....kkoooooko...", "....koooooook...", "...kooooooooook.",
            "...koooooooookok", "...kokkookkok.ko", "...kk.kk.kk.k...", "................",
        }),
        new("penguin", "Пингвин", "misc", new[] {
            "......kk........", ".....krrk.......", "....kwkrrk......", "....kkkkkkk.....",
            "....kqqqqqk.....", "...kqwkqwkqk....", "...kqwwyywwqk...", "...kqwwwwwwqk...",
            "..kqqwwwwwwqqk..", "..kqkwwwwwwkqk..", "...kqwwwwwwqk...", "...kqwwwwwwqk...",
            "....kqqqqqqk....", "....kookkook....", "................", "..x........x....",
        }),
        new("robot", "Робот-помощник", "misc", new[] {
            ".......k........", ".......c........", ".....kkkkkk.....", "....kggggggk....",
            "...kgkkkkkkgk...", "...kgkccckckgk..", "...kgkkkkkkgk...", "....kggggggk....",
            ".....kkkkkk.....", "...kkpppppkk....", "..kgkpwwwpkgk...", "..kgkpppppkgk...",
            "...k.kpppk.k....", ".....kd.dk......", "....kkk.kkk.....", "................",
        }),
        new("floe", "Льдинка Floe", "misc", new[] {
            "................", ".......x........", "......kkk.......", ".....kcSck......",
            "....kcSSSck.....", "...kcSSSSSck....", "..kcSkSSSkSck...", "..kcSkSSSkSck...",
            ".kcSSSSSSSSSck..", ".kcSSSPkkPSSck..", ".kcSSSSSSSSSck..", "..kcSSSSSSSck...",
            "...kccccccck....", "....kkkkkkk.....", "................", "...x.......x....",
        }),
    };

    public static Info Get(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>Кого показать сегодня: праздник (если включено) или выбранного.</summary>
    public static Info Today(string chosen, bool holidays, string birthday)
    {
        var me = Get(chosen);
        if (me == null) return null;
        if (!holidays) return me;
        var d = DateTime.Now;
        int day = d.DayOfYear;
        if (!string.IsNullOrWhiteSpace(birthday) && DateTime.TryParseExact(birthday.Trim() + "." + d.Year, "d.M.yyyy", null, System.Globalization.DateTimeStyles.None, out var bd) && bd.Date == d.Date)
            return Get(new[] { "cake", "balloon", "gift" }[day % 3]);
        if ((d.Month == 12 && d.Day >= 20) || (d.Month == 1 && d.Day <= 7))
            return Get(new[] { "snowman", "santa", "tree", "gift" }[day % 4]);
        if ((d.Month == 10 && d.Day >= 25) || (d.Month == 11 && d.Day == 1))
            return Get(new[] { "pumpkin", "ghost", "bat" }[day % 3]);
        return me;
    }

    static readonly SKPaint px = new() { IsAntialias = false };

    /// <summary>
    /// mood: 0 — покой, 1 — играет музыка, 2 — наведение мыши (прыжок).
    /// kick — сила удара бита 0…1 (ProgressBar.Kick), flip — смотреть влево.
    /// </summary>
    public static void Draw(SKCanvas c, Info ch, SKRect box, double t, int mood, bool flip, float kick = 0, float alpha = 1)
    {
        if (ch == null) return;
        float s = Math.Min(box.Width, box.Height) / 16f;
        float ox = box.MidX - 8 * s, oy = box.MidY - 8 * s;
        // движение
        float dy, sx = 1, sy = 1, rot = 0;
        bool floaty = ch.Id is "ghost" or "balloon" or "bat" or "floe";
        if (mood == 1)
        {
            float b = (float)Math.Abs(Math.Sin(t * 5.2));
            b = Math.Max(b, kick);
            dy = -b * 1.6f * s;
            sy = 1 - 0.07f * (1 - b); sx = 1 + 0.05f * (1 - b);
            rot = (float)Math.Sin(t * 2.6) * (ch.Cat is "riders" or "moto" ? 7 : 4);
        }
        else if (mood == 2) { dy = -(float)Math.Abs(Math.Sin(t * 9)) * 2.2f * s; }
        else
        {
            dy = (float)Math.Sin(t * (floaty ? 1.8 : 2.2)) * (floaty ? 1.1f : 0.45f) * s;
            if (ch.Cat is "riders") rot = (float)Math.Sin(t * 1.3) * 4;
        }
        c.Save();
        c.Translate(box.MidX, box.MidY + 8 * s);
        c.RotateDegrees(rot);
        c.Scale(flip ? -sx : sx, sy);
        c.Translate(-box.MidX, -(box.MidY + 8 * s) + dy);
        int frame = (int)(t * (mood == 1 ? 12 : 6));
        for (int y = 0; y < 16; y++)
        {
            string row = ch.Rows[y];
            for (int x = 0; x < 16; x++)
            {
                char k = row[x];
                if (k == '.') continue;
                SKColor col;
                if (k == 'x')
                {
                    // снежинки и искры мерцают
                    if (((x * 7 + y * 3 + frame / 2) % 4) != 0) continue;
                    col = Pal['x'];
                }
                else if (k == 'z') col = ((x + y + frame) & 1) == 0 ? Pal['d'] : Pal['g'];   // «крутятся» колёса
                else col = Pal[k];
                px.Color = col.WithAlpha((byte)(255 * alpha));
                c.DrawRect(ox + x * s, oy + y * s, s + 0.35f, s + 0.35f, px);
            }
        }
        c.Restore();
    }
}
