using System;
using System.Text.RegularExpressions;

namespace MyNotch.Core;

/// <summary>Чистка распознанной речи для диктовки. Отдельно от Джарвиса, чтобы проверять автотестами.</summary>
public static class TextClean
{
    /// <summary>Убирает тишину в начале и конце записи: на длинной тишине Whisper «зацикливается» и пишет «gggggg».</summary>
    public static byte[] TrimSilence(byte[] pcm)
    {
        const int win = 3200;      // 100 мс при 16 кГц, 16 бит
        int n = pcm.Length / win;
        if (n < 3) return pcm;
        double Rms(int k)
        {
            double sum = 0; int c = 0;
            for (int i = k * win; i + 1 < (k + 1) * win; i += 2) { short v = (short)(pcm[i] | pcm[i + 1] << 8); sum += v * (double)v; c++; }
            return Math.Sqrt(sum / Math.Max(1, c));
        }
        var lv = new double[n]; double max = 0;
        for (int k = 0; k < n; k++) { lv[k] = Rms(k); max = Math.Max(max, lv[k]); }
        double thr = Math.Max(300, max * 0.12);
        int a = 0, b = n - 1;
        while (a < n && lv[a] < thr) a++;
        while (b > a && lv[b] < thr) b--;
        if (a >= b) return pcm;
        a = Math.Max(0, a - 3); b = Math.Min(n - 1, b + 4);   // немного запаса по краям
        var res = new byte[(b - a + 1) * win];
        Array.Copy(pcm, a * win, res, 0, res.Length);
        return res;
    }

    /// <summary>Чистит текст диктовки от «зацикливания»: «gggggg», одно слово много раз подряд.</summary>
    public static string Dictation(string t)
    {
        t = (t ?? "").Trim();
        t = Regex.Replace(t, @"(\p{L})\1{4,}", "");                              // ggggg
        t = Regex.Replace(t, @"\b(\w+)(?:[\s,.]+\1\b){3,}", "$1", RegexOptions.IgnoreCase);   // слово слово слово слово
        return Regex.Replace(t, @"\s{2,}", " ").Trim();
    }

}
