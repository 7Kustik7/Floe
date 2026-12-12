using SkiaSharp;

namespace MyNotch.Render;

/// <summary>Раскладки зон для «Лёгкой привязки окон» — общие для Floe и Floe Studio (превью).</summary>
public static class SnapLayouts
{
    public static readonly string[] Names = { "Половины", "Трети", "Четверти", "Главное + сбоку", "Сетка 3×2", "Широкий центр" };
    public static readonly string[] KeyNames = { "Shift", "Ctrl", "Alt", "Без клавиши" };

    public static List<SKRect> Build(int layout, float w, float h, float g = 10)
    {
        var z = new List<SKRect>();
        void Cols(params float[] f)
        {
            float x = g, avail = w - g * (f.Length + 1);
            foreach (var k in f) { float cw = avail * k; z.Add(new SKRect(x, g, x + cw, h - g)); x += cw + g; }
        }
        void Grid(int cols, int rows)
        {
            float cw = (w - g * (cols + 1)) / cols, ch = (h - g * (rows + 1)) / rows;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    z.Add(new SKRect(g + c * (cw + g), g + r * (ch + g), g + c * (cw + g) + cw, g + r * (ch + g) + ch));
        }
        switch (layout)
        {
            case 1: Cols(1 / 3f, 1 / 3f, 1 / 3f); break;
            case 2: Grid(2, 2); break;
            case 3:
            {
                float cw = (w - g * 3) * 0.64f, sw = w - g * 3 - cw, ch = (h - g * 3) / 2;
                z.Add(new SKRect(g, g, g + cw, h - g));
                z.Add(new SKRect(g * 2 + cw, g, g * 2 + cw + sw, g + ch));
                z.Add(new SKRect(g * 2 + cw, g * 2 + ch, g * 2 + cw + sw, h - g));
                break;
            }
            case 4: Grid(3, 2); break;
            case 5: Cols(0.25f, 0.5f, 0.25f); break;
            default: Cols(0.5f, 0.5f); break;
        }
        return z;
    }
}
