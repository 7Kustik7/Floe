using SkiaSharp;

namespace MyNotch.Render;

/// <summary>
/// Персонажи Floe — мягкие векторные стикеры (поле 100×100): райдеры, мото, праздники и разное.
/// Покачиваются в покое, танцуют под музыку (в такт, если включено «Под бит»), моргают,
/// крутят колёсами, мерцают искрами, подпрыгивают при наведении и смотрят в сторону курсора.
/// </summary>
public static class Characters
{
    /// <summary>Фигура: e — эллипс [cx, cy, rx, ry], r — скруглённый прямоугольник [x, y, w, h, r], p — путь SVG, l — линия [x1, y1, x2, y2, w].</summary>
    public sealed record Shape(char K, float[] N, uint C1, uint C2, string Part, string D);
    public sealed record Info(string Id, string Name, string Cat, Shape[] Shapes);

    public static readonly (string id, string name)[] Cats = { ("riders", "Райдеры"), ("moto", "Мото"), ("holiday", "Праздники"), ("misc", "Разное") };

    public static readonly Info[] All =
    {
        new("boarder", "Сноубордист", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 10f, 84f, 80f, 8f, 4f }, 0xFFFFC93C, 0xFFD1A431, "", ""),
            new('r', new[] { 16f, 85.5f, 68f, 2.2f, 1.1f }, 0xFFFFE49D, 0xFFD1BA80, "nooutline", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFF3B4A7A, 0xFF303C64, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFF3B4A7A, 0xFF303C64, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFFFF5A5F, 0xFFD1494D, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFFB23E42, 0xFFB23E42, "", ""),
            new('e', new[] { 29f, 62f, 5.5f, 8f }, 0xFFFF5A5F, 0xFFD1494D, "", ""),
            new('e', new[] { 71f, 62f, 5.5f, 8f }, 0xFFFF5A5F, 0xFFD1494D, "", ""),
            new('e', new[] { 28f, 69f, 4f, 4f }, 0xFF993639, 0xFF7D2C2E, "", ""),
            new('e', new[] { 72f, 69f, 4f, 4f }, 0xFF993639, 0xFF7D2C2E, "", ""),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFFFF5A5F, 0xFFBF4347, "", "M28,32 Q28,5.850000000000001 50,5.850000000000001 Q72,5.850000000000001 72,32 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M38.45,12.150000000000002 Q45.8,7.949999999999999 53.15,9.0"),
            new('r', new[] { 34f, 19.5f, 32f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 37f, 16f, 26f, 12f, 6f }, 0xFF7FE3FF, 0xFF3B6CFF, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M40.0,20 Q43.5,17 50,17.5"),
        }),
        new("boarder_girl", "Сноубордистка", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 10f, 84f, 80f, 8f, 4f }, 0xFF5CE1E6, 0xFF4BB8BC, "", ""),
            new('r', new[] { 16f, 85.5f, 68f, 2.2f, 1.1f }, 0xFFADF0F2, 0xFF8DC4C6, "nooutline", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFF4B3F72, 0xFF3D335D, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFF4B3F72, 0xFF3D335D, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFFA77BFF, 0xFF8864D1, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFF7456B2, 0xFF7456B2, "", ""),
            new('e', new[] { 29f, 62f, 5.5f, 8f }, 0xFFA77BFF, 0xFF8864D1, "", ""),
            new('e', new[] { 71f, 62f, 5.5f, 8f }, 0xFFA77BFF, 0xFF8864D1, "", ""),
            new('e', new[] { 28f, 69f, 4f, 4f }, 0xFF644999, 0xFF523B7D, "", ""),
            new('e', new[] { 72f, 69f, 4f, 4f }, 0xFF644999, 0xFF523B7D, "", ""),
            new('p', Array.Empty<float>(), 0xFF7A4A2E, 0xFF643C25, "", "M30,40 Q26,62 34,64 L38,46 Z"),
            new('p', Array.Empty<float>(), 0xFF7A4A2E, 0xFF643C25, "", "M70,40 Q74,62 66,64 L62,46 Z"),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFFFF8FC8, 0xFFBF6B96, "", "M28,32 Q28,5.850000000000001 50,5.850000000000001 Q72,5.850000000000001 72,32 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M38.45,12.150000000000002 Q45.8,7.949999999999999 53.15,9.0"),
            new('r', new[] { 34f, 19.5f, 32f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 37f, 16f, 26f, 12f, 6f }, 0xFFFFD36E, 0xFFFF7AB8, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M40.0,20 Q43.5,17 50,17.5"),
        }),
        new("freerider", "Фрирайдер", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 10f, 84f, 80f, 8f, 4f }, 0xFF2EC4B6, 0xFF25A095, "", ""),
            new('r', new[] { 16f, 85.5f, 68f, 2.2f, 1.1f }, 0xFF96E1DA, 0xFF7AB8B2, "nooutline", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFF2F6F6A, 0xFF265B56, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFF2F6F6A, 0xFF265B56, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFFFF9F1C, 0xFFD18216, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFFB26F13, 0xFFB26F13, "", ""),
            new('e', new[] { 29f, 56f, 5.5f, 8f }, 0xFFFF9F1C, 0xFFD18216, "", ""),
            new('e', new[] { 71f, 56f, 5.5f, 8f }, 0xFFFF9F1C, 0xFFD18216, "", ""),
            new('e', new[] { 28f, 61f, 4f, 4f }, 0xFF995F10, 0xFF7D4D0D, "", ""),
            new('e', new[] { 72f, 61f, 4f, 4f }, 0xFF995F10, 0xFF7D4D0D, "", ""),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFF2EC4B6, 0xFF25A095, "", "M30,27 Q30,2.0 50,2.0 Q70,2.0 70,27 Z"),
            new('r', new[] { 28.5f, 23f, 43f, 7f, 3.5f }, 0xFF27A69A, 0xFF1F887E, "", ""),
            new('e', new[] { 50f, 0f, 4.5f, 4.5f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('r', new[] { 35f, 18.5f, 30f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 38f, 15f, 24f, 12f, 6f }, 0xFF7FE3FF, 0xFF3B6CFF, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M41.0,19 Q44.0,16 50,16.5"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M10,66 Q10,70 14,70 Q10,70 10,74 Q10,70 6,70 Q10,70 10,66 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M88,55 Q88,58 91,58 Q88,58 88,61 Q88,58 85,58 Q88,58 88,55 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M16,45 Q16,48 19,48 Q16,48 16,51 Q16,48 13,48 Q16,48 16,45 Z"),
        }),
        new("skier", "Лыжник", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 12f, 86f, 76f, 5f, 2.5f }, 0xFFFF5A5F, 0xFFD1494D, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#8c3134:5", "M12,88.5 Q8,88.5 8,84"),
            new('l', new[] { 20f, 60f, 16f, 88f, 2.2f }, 0xFF8A8FA0, 0xFF8A8FA0, "", ""),
            new('l', new[] { 80f, 60f, 84f, 88f, 2.2f }, 0xFF8A8FA0, 0xFF8A8FA0, "", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFF2B2F45, 0xFF232638, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFF2B2F45, 0xFF232638, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFF3A86FF, 0xFF2F6DD1, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFF285DB2, 0xFF285DB2, "", ""),
            new('e', new[] { 27f, 62f, 5.5f, 7f }, 0xFF3A86FF, 0xFF2F6DD1, "", ""),
            new('e', new[] { 73f, 62f, 5.5f, 7f }, 0xFF3A86FF, 0xFF2F6DD1, "", ""),
            new('e', new[] { 21f, 61f, 3.8f, 3.8f }, 0xFF225099, 0xFF1B417D, "", ""),
            new('e', new[] { 79f, 61f, 3.8f, 3.8f }, 0xFF225099, 0xFF1B417D, "", ""),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFFFF5A5F, 0xFFD1494D, "", "M30,27 Q30,2.0 50,2.0 Q70,2.0 70,27 Z"),
            new('r', new[] { 28.5f, 23f, 43f, 7f, 3.5f }, 0xFFD84C50, 0xFFB13E41, "", ""),
            new('e', new[] { 50f, 0f, 4.5f, 4.5f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('r', new[] { 35f, 18.5f, 30f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 38f, 15f, 24f, 12f, 6f }, 0xFF7FE3FF, 0xFF3B6CFF, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M41.0,19 Q44.0,16 50,16.5"),
        }),
        new("skier_girl", "Лыжница", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 12f, 86f, 76f, 5f, 2.5f }, 0xFFFFD23F, 0xFFD1AC33, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#8c7322:5", "M12,88.5 Q8,88.5 8,84"),
            new('l', new[] { 20f, 60f, 16f, 88f, 2.2f }, 0xFF8A8FA0, 0xFF8A8FA0, "", ""),
            new('l', new[] { 80f, 60f, 84f, 88f, 2.2f }, 0xFF8A8FA0, 0xFF8A8FA0, "", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFFF4F4F8, 0xFFC8C8CB, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFFF4F4F8, 0xFFC8C8CB, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFFFF5FA2, 0xFFD14D84, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFFB24271, 0xFFB24271, "", ""),
            new('e', new[] { 27f, 62f, 5.5f, 7f }, 0xFFFF5FA2, 0xFFD14D84, "", ""),
            new('e', new[] { 73f, 62f, 5.5f, 7f }, 0xFFFF5FA2, 0xFFD14D84, "", ""),
            new('e', new[] { 21f, 61f, 3.8f, 3.8f }, 0xFF993961, 0xFF7D2E4F, "", ""),
            new('e', new[] { 79f, 61f, 3.8f, 3.8f }, 0xFF993961, 0xFF7D2E4F, "", ""),
            new('p', Array.Empty<float>(), 0xFF7A4A2E, 0xFF643C25, "", "M30,40 Q26,62 34,64 L38,46 Z"),
            new('p', Array.Empty<float>(), 0xFF7A4A2E, 0xFF643C25, "", "M70,40 Q74,62 66,64 L62,46 Z"),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFD1D1D1, "", "M30,27 Q30,2.0 50,2.0 Q70,2.0 70,27 Z"),
            new('r', new[] { 28.5f, 23f, 43f, 7f, 3.5f }, 0xFFD8D8D8, 0xFFB1B1B1, "", ""),
            new('e', new[] { 50f, 0f, 4.5f, 4.5f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('r', new[] { 35f, 18.5f, 30f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 38f, 15f, 24f, 12f, 6f }, 0xFFFFD36E, 0xFFFF7AB8, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M41.0,19 Q44.0,16 50,16.5"),
        }),
        new("jumper", "Прыжок", "riders", new Shape[]
        {
            new('r', new[] { 10f, 84f, 80f, 8f, 4f }, 0xFFFF7B2C, 0xFFD16424, "", ""),
            new('r', new[] { 16f, 85.5f, 68f, 2.2f, 1.1f }, 0xFFFFBD95, 0xFFD19A7A, "nooutline", ""),
            new('r', new[] { 38f, 70f, 10f, 15f, 4f }, 0xFF244B74, 0xFF1D3D5F, "", ""),
            new('r', new[] { 52f, 70f, 10f, 15f, 4f }, 0xFF244B74, 0xFF1D3D5F, "", ""),
            new('r', new[] { 36f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 51f, 81f, 13f, 6f, 3f }, 0xFF3A3F55, 0xFF2F3345, "", ""),
            new('r', new[] { 33f, 52f, 34f, 24f, 11f }, 0xFF00C2A8, 0xFF009F89, "", ""),
            new('l', new[] { 50f, 55f, 50f, 73f, 1.6f }, 0xFF008775, 0xFF008775, "", ""),
            new('e', new[] { 29f, 56f, 5.5f, 8f }, 0xFF00C2A8, 0xFF009F89, "", ""),
            new('e', new[] { 71f, 56f, 5.5f, 8f }, 0xFF00C2A8, 0xFF009F89, "", ""),
            new('e', new[] { 28f, 61f, 4f, 4f }, 0xFF007464, 0xFF005F52, "", ""),
            new('e', new[] { 72f, 61f, 4f, 4f }, 0xFF007464, 0xFF005F52, "", ""),
            new('e', new[] { 50f, 36f, 21f, 19f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 42f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 39f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 37.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 44.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,44.0 Q50,47.0 52.6,44.0"),
            new('p', Array.Empty<float>(), 0xFF00C2A8, 0xFF00917E, "", "M28,32 Q28,5.850000000000001 50,5.850000000000001 Q72,5.850000000000001 72,32 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M38.45,12.150000000000002 Q45.8,7.949999999999999 53.15,9.0"),
            new('r', new[] { 34f, 19.5f, 32f, 5f, 2.5f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('r', new[] { 37f, 16f, 26f, 12f, 6f }, 0xFF7FE3FF, 0xFF3B6CFF, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:1.6", "M40.0,20 Q43.5,17 50,17.5"),
            new('e', new[] { 50f, 97f, 18f, 2.4f }, 0x30000000, 0x30000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M12,26 Q12,30 16,30 Q12,30 12,34 Q12,30 8,30 Q12,30 12,26 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M88,22 Q88,26 92,26 Q88,26 88,30 Q88,26 84,26 Q88,26 88,22 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M84,67 Q84,70 87,70 Q84,70 84,73 Q84,70 81,70 Q84,70 84,67 Z"),
        }),
        new("yeti", "Йети на борде", "riders", new Shape[]
        {
            new('e', new[] { 50f, 94f, 36f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 10f, 84f, 80f, 8f, 4f }, 0xFF9B5DE5, 0xFF7F4CBB, "", ""),
            new('r', new[] { 16f, 85.5f, 68f, 2.2f, 1.1f }, 0xFFCDB4F5, 0xFFA893C8, "nooutline", ""),
            new('e', new[] { 50f, 58f, 30f, 30f }, 0xFFF2F8FF, 0xFFCFE3F7, "", ""),
            new('e', new[] { 26f, 46f, 6f, 5f }, 0xFFFFFFFF, 0xFFE1EEFA, "nooutline", ""),
            new('e', new[] { 74f, 46f, 6f, 5f }, 0xFFFFFFFF, 0xFFE1EEFA, "nooutline", ""),
            new('e', new[] { 30f, 74f, 6f, 5f }, 0xFFFFFFFF, 0xFFE1EEFA, "nooutline", ""),
            new('e', new[] { 70f, 74f, 6f, 5f }, 0xFFFFFFFF, 0xFFE1EEFA, "nooutline", ""),
            new('e', new[] { 50f, 30f, 6f, 5f }, 0xFFFFFFFF, 0xFFE1EEFA, "nooutline", ""),
            new('e', new[] { 23f, 62f, 7f, 11f }, 0xFFEAF3FD, 0xFFBFC7CF, "", ""),
            new('e', new[] { 77f, 62f, 7f, 11f }, 0xFFEAF3FD, 0xFFBFC7CF, "", ""),
            new('e', new[] { 50f, 52f, 16f, 13f }, 0xFF8EC5FF, 0xFF5D9EE8, "", ""),
            new('e', new[] { 42f, 50f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 48.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 55.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 50f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 48.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 55.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0xFFC2344D, 0xFF8E1F35, "", "M47.0,55.0 Q50,61.0 53.0,55.0 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFD1D1D1, "", "M44,62 L46,66 L48,62 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFD1D1D1, "", "M52,62 L54,66 L56,62 Z"),
        }),
        new("moto_sport", "Спортбайк", "moto", new Shape[]
        {
            new('e', new[] { 50f, 94f, 40f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 22f, 76f, 15f, 15f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 22f, 76f, 9.3f, 9.3f }, 0xFFC9CED9, 0xFF9AA1B2, "", ""),
            new('l', new[] { 13.75f, 76f, 30.25f, 76f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:22,76", ""),
            new('l', new[] { 16.17f, 70.17f, 27.83f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:22,76", ""),
            new('l', new[] { 22f, 67.75f, 22f, 84.25f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:22,76", ""),
            new('l', new[] { 27.83f, 70.17f, 16.17f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:22,76", ""),
            new('e', new[] { 22f, 76f, 2.7f, 2.7f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('e', new[] { 80f, 76f, 15f, 15f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 80f, 76f, 9.3f, 9.3f }, 0xFFC9CED9, 0xFF9AA1B2, "", ""),
            new('l', new[] { 71.75f, 76f, 88.25f, 76f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 74.17f, 70.17f, 85.83f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 80f, 67.75f, 80f, 84.25f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 85.83f, 70.17f, 74.17f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('e', new[] { 80f, 76f, 2.7f, 2.7f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('p', Array.Empty<float>(), 0xFFFF4D5E, 0xFFC22A3B, "", "M14,62 Q30,44 58,46 L84,50 Q92,58 86,66 L66,70 L36,72 Z"),
            new('p', Array.Empty<float>(), 0xFF6FD3FF, 0xFF2F7FE0, "", "M58,46 L70,38 L80,40 L84,50 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:2.2", "M24,60 Q34,54 46,56"),
            new('r', new[] { 37f, 42f, 22f, 18f, 8f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('e', new[] { 48f, 34f, 15f, 14f }, 0xFFFFFFFF, 0xFFB2B2B2, "", ""),
            new('r', new[] { 44f, 29f, 19f, 10f, 5f }, 0xFFFFB347, 0xFFFF5F6D, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M40,25 Q45,21 52,22"),
        }),
        new("chopper", "Чоппер", "moto", new Shape[]
        {
            new('e', new[] { 50f, 94f, 42f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 18f, 76f, 15f, 15f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 18f, 76f, 9.3f, 9.3f }, 0xFFC9CED9, 0xFF9AA1B2, "", ""),
            new('l', new[] { 9.75f, 76f, 26.25f, 76f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:18,76", ""),
            new('l', new[] { 12.17f, 70.17f, 23.83f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:18,76", ""),
            new('l', new[] { 18f, 67.75f, 18f, 84.25f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:18,76", ""),
            new('l', new[] { 23.83f, 70.17f, 12.17f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:18,76", ""),
            new('e', new[] { 18f, 76f, 2.7f, 2.7f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('e', new[] { 82f, 78f, 13f, 13f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 82f, 78f, 8.06f, 8.06f }, 0xFFC9CED9, 0xFF9AA1B2, "", ""),
            new('l', new[] { 74.85f, 78f, 89.15f, 78f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:82,78", ""),
            new('l', new[] { 76.94f, 72.94f, 87.06f, 83.06f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:82,78", ""),
            new('l', new[] { 82f, 70.85f, 82f, 85.15f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:82,78", ""),
            new('l', new[] { 87.06f, 72.94f, 76.94f, 83.06f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:82,78", ""),
            new('e', new[] { 82f, 78f, 2.34f, 2.34f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('l', new[] { 72f, 74f, 80f, 36f, 3f }, 0xFFC9CED9, 0xFFC9CED9, "", ""),
            new('p', Array.Empty<float>(), 0xFF3A2E2A, 0xFF1F1916, "", "M14,66 Q28,58 52,60 L74,58 Q80,66 72,72 L30,74 Z"),
            new('e', new[] { 50f, 58f, 14f, 7f }, 0xFFFF8C42, 0xFFD9622A, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#c9ced9:2", "M44,56 Q40,64 42,70"),
            new('r', new[] { 30f, 34f, 24f, 24f, 10f }, 0xFF7A4A2E, 0xFF5A3420, "", ""),
            new('l', new[] { 50f, 40f, 76f, 36f, 4.5f }, 0xFF7A4A2E, 0xFF7A4A2E, "", ""),
            new('e', new[] { 77f, 36f, 3.5f, 3.5f }, 0xFF3A2E2A, 0xFF2F2522, "", ""),
            new('e', new[] { 42f, 24f, 13f, 12f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 36.76f, 26f, 2.57f, 3.12f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 37.62f, 24.91f, 0.86f, 0.94f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 33.25f, 30.29f, 2.65f, 1.56f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 49.24f, 26f, 2.57f, 3.12f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 50.1f, 24.91f, 0.86f, 0.94f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 52.75f, 30.29f, 2.65f, 1.56f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M40.972,29.9 Q43,32.24 45.028,29.9"),
            new('p', Array.Empty<float>(), 0xFF2B2B33, 0xFF15151B, "", "M29,22 Q29,9 42,9 Q55,9 55,22 Z"),
            new('r', new[] { 32f, 21f, 22f, 5f, 2.5f }, 0xFF1F1F26, 0xFF19191F, "", ""),
            new('r', new[] { 34f, 22.5f, 8f, 4.5f, 2f }, 0xFF30323F, 0xFF0D0E12, "nooutline", ""),
            new('r', new[] { 44f, 22.5f, 8f, 4.5f, 2f }, 0xFF30323F, 0xFF0D0E12, "nooutline", ""),
            new('l', new[] { 80f, 36f, 90f, 32f, 3f }, 0xFFC9CED9, 0xFFC9CED9, "", ""),
        }),
        new("enduro", "Мотокросс", "moto", new Shape[]
        {
            new('e', new[] { 50f, 94f, 40f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 20f, 76f, 15f, 15f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 20f, 76f, 9.3f, 9.3f }, 0xFFFFD23F, 0xFF9AA1B2, "", ""),
            new('l', new[] { 11.75f, 76f, 28.25f, 76f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:20,76", ""),
            new('l', new[] { 14.17f, 70.17f, 25.83f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:20,76", ""),
            new('l', new[] { 20f, 67.75f, 20f, 84.25f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:20,76", ""),
            new('l', new[] { 25.83f, 70.17f, 14.17f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:20,76", ""),
            new('e', new[] { 20f, 76f, 2.7f, 2.7f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('e', new[] { 80f, 76f, 15f, 15f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 80f, 76f, 9.3f, 9.3f }, 0xFFFFD23F, 0xFF9AA1B2, "", ""),
            new('l', new[] { 71.75f, 76f, 88.25f, 76f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 74.17f, 70.17f, 85.83f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 80f, 67.75f, 80f, 84.25f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('l', new[] { 85.83f, 70.17f, 74.17f, 81.83f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:80,76", ""),
            new('e', new[] { 80f, 76f, 2.7f, 2.7f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('e', new[] { 8f, 90f, 2.4f, 1.6f }, 0xFF8C6A4A, 0xFF72563C, "spark", ""),
            new('e', new[] { 14f, 90f, 2.4f, 1.6f }, 0xFF8C6A4A, 0xFF72563C, "spark", ""),
            new('e', new[] { 20f, 90f, 2.4f, 1.6f }, 0xFF8C6A4A, 0xFF72563C, "spark", ""),
            new('e', new[] { 26f, 90f, 2.4f, 1.6f }, 0xFF8C6A4A, 0xFF72563C, "spark", ""),
            new('e', new[] { 32f, 90f, 2.4f, 1.6f }, 0xFF8C6A4A, 0xFF72563C, "spark", ""),
            new('p', Array.Empty<float>(), 0xFF3BD16F, 0xFF21994B, "", "M20,62 L42,52 L70,52 L86,60 L80,66 L46,66 Z"),
            new('p', Array.Empty<float>(), 0xFF3BD16F, 0xFF21994B, "", "M74,50 L90,44 L88,52 Z"),
            new('r', new[] { 30f, 54f, 18f, 6f, 3f }, 0xFF20242F, 0xFF1A1D26, "", ""),
            new('r', new[] { 39f, 42f, 22f, 18f, 8f }, 0xFF20242F, 0xFF1A1D26, "", ""),
            new('e', new[] { 50f, 34f, 15f, 14f }, 0xFF3BD16F, 0xFF29924D, "", ""),
            new('r', new[] { 46f, 29f, 19f, 10f, 5f }, 0xFF9BF6FF, 0xFF3A86FF, "", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M42,25 Q47,21 54,22"),
            new('p', Array.Empty<float>(), 0xFF3BD16F, 0xFF21994B, "", "M58,26 L74,24 L66,32 Z"),
        }),
        new("helmet", "Шлем", "moto", new Shape[]
        {
            new('e', new[] { 50f, 94f, 30f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0xFFFF4D5E, 0xFFC22A3B, "", "M14,62 Q12,18 50,16 Q88,18 86,62 L86,74 Q86,84 74,84 L26,84 Q14,84 14,74 Z"),
            new('p', Array.Empty<float>(), 0xFF6FD3FF, 0xFF2F6FE0, "", "M20,46 Q22,36 34,36 L74,36 Q82,36 82,46 L82,58 Q82,66 74,66 L28,66 Q20,66 20,58 Z"),
            new('e', new[] { 41.6f, 50f, 3.46f, 4.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 42.76f, 48.53f, 1.16f, 1.26f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 36.88f, 55.77f, 3.57f, 2.1f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58.4f, 50f, 3.46f, 4.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.55f, 48.53f, 1.16f, 1.26f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 63.12f, 55.77f, 3.57f, 2.1f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.269999999999996,55.25 Q50,58.4 52.730000000000004,55.25"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffaa:3", "M28,30 Q40,22 58,22"),
            new('r', new[] { 30f, 74f, 40f, 5f, 2.5f }, 0xFFC22A3B, 0xFF9F2230, "nooutline", ""),
        }),
        new("scooter", "Скутер", "moto", new Shape[]
        {
            new('e', new[] { 50f, 94f, 36f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 24f, 80f, 11f, 11f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 24f, 80f, 6.82f, 6.82f }, 0xFFE6E9F0, 0xFF9AA1B2, "", ""),
            new('l', new[] { 17.95f, 80f, 30.05f, 80f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:24,80", ""),
            new('l', new[] { 19.72f, 75.72f, 28.28f, 84.28f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:24,80", ""),
            new('l', new[] { 24f, 73.95f, 24f, 86.05f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:24,80", ""),
            new('l', new[] { 28.28f, 75.72f, 19.72f, 84.28f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:24,80", ""),
            new('e', new[] { 24f, 80f, 1.98f, 1.98f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('e', new[] { 78f, 80f, 11f, 11f }, 0xFF2B2F3A, 0xFF141821, "", ""),
            new('e', new[] { 78f, 80f, 6.82f, 6.82f }, 0xFFE6E9F0, 0xFF9AA1B2, "", ""),
            new('l', new[] { 71.95f, 80f, 84.05f, 80f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:78,80", ""),
            new('l', new[] { 73.72f, 75.72f, 82.28f, 84.28f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:78,80", ""),
            new('l', new[] { 78f, 73.95f, 78f, 86.05f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:78,80", ""),
            new('l', new[] { 82.28f, 75.72f, 73.72f, 84.28f, 1.6f }, 0xFF6B7282, 0xFF6B7282, "spin:78,80", ""),
            new('e', new[] { 78f, 80f, 1.98f, 1.98f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('p', Array.Empty<float>(), 0xFF2EC4B6, 0xFF1A9488, "", "M16,72 Q18,62 34,62 L64,62 Q70,52 72,40 L78,40 Q80,58 86,70 Q86,76 80,76 L20,78 Q14,78 16,72 Z"),
            new('l', new[] { 74f, 40f, 70f, 24f, 3f }, 0xFF9AA1B2, 0xFF9AA1B2, "", ""),
            new('l', new[] { 64f, 24f, 78f, 24f, 3.4f }, 0xFF2B2F3A, 0xFF2B2F3A, "", ""),
            new('r', new[] { 32f, 56f, 22f, 6f, 3f }, 0xFF2B2F3A, 0xFF23262F, "", ""),
            new('r', new[] { 36f, 38f, 18f, 20f, 8f }, 0xFFFFD23F, 0xFFD1AC33, "", ""),
            new('e', new[] { 45f, 28f, 12f, 11f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('e', new[] { 40f, 30f, 2.47f, 3f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 40.83f, 28.95f, 0.83f, 0.9f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 36.62f, 34.12f, 2.55f, 1.5f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 52f, 30f, 2.47f, 3f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 52.83f, 28.95f, 0.83f, 0.9f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 55.38f, 34.12f, 2.55f, 1.5f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M44.05,33.75 Q46,36.0 47.95,33.75"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFBFBFBF, "", "M32,26 Q32,10.200000000000001 45,10.200000000000001 Q58,10.200000000000001 58,26 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffff99:2", "M38.4,13.8 Q42.6,11.399999999999999 46.8,12.0"),
            new('l', new[] { 50f, 44f, 66f, 30f, 3.4f }, 0xFFFFD23F, 0xFFFFD23F, "", ""),
        }),
        new("snowman", "Снеговик", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 30f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 50f, 72f, 25f, 20f }, 0xFFFFFFFF, 0xFFD9E8F7, "", ""),
            new('e', new[] { 50f, 40f, 18f, 16f }, 0xFFFFFFFF, 0xFFDFEAF7, "", ""),
            new('e', new[] { 42.8f, 40f, 2.97f, 3.6f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.79f, 38.74f, 0.99f, 1.08f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 38.75f, 44.95f, 3.06f, 1.8f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 57.2f, 40f, 2.97f, 3.6f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 58.19f, 38.74f, 0.99f, 1.08f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 61.25f, 44.95f, 3.06f, 1.8f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.66,44.5 Q50,47.2 52.34,44.5"),
            new('p', Array.Empty<float>(), 0xFFFF8C42, 0xFFE0601C, "", "M49,44 L62,46 L49,48 Z"),
            new('r', new[] { 31f, 52f, 38f, 7f, 3.5f }, 0xFFFF4D5E, 0xFFD13F4D, "", ""),
            new('r', new[] { 54f, 54f, 7f, 16f, 3f }, 0xFFFF4D5E, 0xFFD13F4D, "", ""),
            new('e', new[] { 50f, 66f, 2.4f, 2.4f }, 0xFF2B2340, 0xFF231C34, "", ""),
            new('e', new[] { 50f, 76f, 2.4f, 2.4f }, 0xFF2B2340, 0xFF231C34, "", ""),
            new('l', new[] { 26f, 64f, 12f, 52f, 2.4f }, 0xFF8B5A3C, 0xFF8B5A3C, "", ""),
            new('l', new[] { 74f, 64f, 88f, 52f, 2.4f }, 0xFF8B5A3C, 0xFF8B5A3C, "", ""),
            new('r', new[] { 34f, 22f, 32f, 5f, 2f }, 0xFF2B2F3A, 0xFF23262F, "", ""),
            new('r', new[] { 38f, 8f, 24f, 15f, 3f }, 0xFF2B2F3A, 0xFF14161D, "", ""),
            new('r', new[] { 38f, 18f, 24f, 3f, 1f }, 0xFFFF4D5E, 0xFFD13F4D, "nooutline", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M12,20.5 Q12,24 15.5,24 Q12,24 12,27.5 Q12,24 8.5,24 Q12,24 12,20.5 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M88,27 Q88,30 91,30 Q88,30 88,33 Q88,30 85,30 Q88,30 88,27 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M90,77 Q90,80 93,80 Q90,80 90,83 Q90,80 87,80 Q90,80 90,77 Z"),
        }),
        new("santa", "Дед Мороз", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 32f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 28f, 56f, 44f, 34f, 16f }, 0xFFFF4D5E, 0xFFC22A3B, "", ""),
            new('r', new[] { 28f, 72f, 44f, 6f, 3f }, 0xFF2B2F3A, 0xFF23262F, "", ""),
            new('r', new[] { 46f, 71f, 8f, 8f, 2f }, 0xFFFFD23F, 0xFFD1AC33, "", ""),
            new('e', new[] { 50f, 40f, 19f, 17f }, 0xFFFFD9B8, 0xFFFFC79E, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFE6EDF5, "", "M33,44 Q34,66 50,68 Q66,66 67,44 Q58,52 50,50 Q42,52 33,44 Z"),
            new('e', new[] { 43.2f, 39f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 44.14f, 37.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 39.38f, 43.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 56.8f, 39f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 57.73f, 37.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 60.62f, 43.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 50f, 45f, 3.5f, 2.8f }, 0xFFFF9E9E, 0xFFD18181, "", ""),
            new('p', Array.Empty<float>(), 0xFFFF4D5E, 0xFFC22A3B, "", "M31,32 Q34,10 56,12 Q72,14 78,30 Z"),
            new('r', new[] { 29f, 28f, 44f, 8f, 4f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('e', new[] { 80f, 30f, 5f, 5f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('e', new[] { 26f, 66f, 6f, 9f }, 0xFFFF4D5E, 0xFFD13F4D, "", ""),
            new('e', new[] { 74f, 66f, 6f, 9f }, 0xFFFF4D5E, 0xFFD13F4D, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M12,16.5 Q12,20 15.5,20 Q12,20 12,23.5 Q12,20 8.5,20 Q12,20 12,16.5 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M88,11 Q88,14 91,14 Q88,14 88,17 Q88,14 85,14 Q88,14 88,11 Z"),
        }),
        new("tree", "Ёлка", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 26f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 44f, 78f, 12f, 12f, 3f }, 0xFF8B5A3C, 0xFF714931, "", ""),
            new('p', Array.Empty<float>(), 0xFF2FBF71, 0xFF1C8A4F, "", "M50,34 L80,80 L20,80 Z"),
            new('p', Array.Empty<float>(), 0xFF3BD27F, 0xFF22995A, "", "M50,22 L74,62 L26,62 Z"),
            new('p', Array.Empty<float>(), 0xFF4BE08D, 0xFF2AAD66, "", "M50,10 L68,44 L32,44 Z"),
            new('e', new[] { 43.6f, 56f, 2.64f, 3.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 44.48f, 54.88f, 0.88f, 0.96f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 40f, 60.4f, 2.72f, 1.6f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 56.4f, 56f, 2.64f, 3.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 57.28f, 54.88f, 0.88f, 0.96f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 60f, 60.4f, 2.72f, 1.6f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.92,60.0 Q50,62.4 52.08,60.0"),
            new('e', new[] { 36f, 70f, 3f, 3f }, 0xFFFF4D5E, 0xFFB23541, "spark", ""),
            new('e', new[] { 64f, 72f, 3f, 3f }, 0xFFFFD23F, 0xFFB2932C, "spark", ""),
            new('e', new[] { 40f, 50f, 3f, 3f }, 0xFF3A86FF, 0xFF285DB2, "spark", ""),
            new('e', new[] { 60f, 38f, 3f, 3f }, 0xFFFF5FA2, 0xFFB24271, "spark", ""),
            new('e', new[] { 66f, 56f, 3f, 3f }, 0xFF9B5DE5, 0xFF6C41A0, "spark", ""),
            new('p', Array.Empty<float>(), 0xFFFFD23F, 0xFFFFB000, "", "M50,0 L53,7 L60,7 L54,11 L56,18 L50,14 L44,18 L46,11 L40,7 L47,7 Z"),
        }),
        new("gift", "Подарок", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 18f, 42f, 64f, 48f, 8f }, 0xFFFF5FA2, 0xFFD93A80, "", ""),
            new('r', new[] { 14f, 34f, 72f, 14f, 6f }, 0xFFFF7AB8, 0xFFE2508F, "", ""),
            new('r', new[] { 44f, 34f, 12f, 56f, 3f }, 0xFFFFD23F, 0xFFF0B400, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFD23F, 0xFFF0B400, "", "M50,34 Q34,14 28,24 Q24,34 50,34 Z"),
            new('p', Array.Empty<float>(), 0xFFFFD23F, 0xFFF0B400, "", "M50,34 Q66,14 72,24 Q76,34 50,34 Z"),
            new('e', new[] { 25.6f, 66f, 2.64f, 3.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 26.48f, 64.88f, 0.88f, 0.96f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 22f, 70.4f, 2.72f, 1.6f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 38.4f, 66f, 2.64f, 3.2f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 39.28f, 64.88f, 0.88f, 0.96f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 42f, 70.4f, 2.72f, 1.6f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M29.92,70.0 Q32,72.4 34.08,70.0"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M10,16.5 Q10,20 13.5,20 Q10,20 10,23.5 Q10,20 6.5,20 Q10,20 10,16.5 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M90,23 Q90,26 93,26 Q90,26 90,29 Q90,26 87,26 Q90,26 90,23 Z"),
        }),
        new("cake", "Торт", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 36f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('r', new[] { 16f, 58f, 68f, 32f, 10f }, 0xFFC98A5B, 0xFFA46A40, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFF4F8, 0xFFFFDBE8, "", "M16,66 Q22,72 28,66 Q34,72 40,66 Q46,72 52,66 Q58,72 64,66 Q70,72 76,66 Q82,72 84,66 L84,62 L16,62 Z"),
            new('r', new[] { 24f, 36f, 52f, 26f, 9f }, 0xFFFFB3CF, 0xFFFF8DB8, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFF2F2F7, "", "M24,44 Q30,50 36,44 Q42,50 48,44 Q54,50 60,44 Q66,50 72,44 Q76,48 76,44 L76,40 L24,40 Z"),
            new('e', new[] { 43.2f, 74f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 44.14f, 72.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 39.38f, 78.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 56.8f, 74f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 57.73f, 72.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 60.62f, 78.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.79,78.25 Q50,80.8 52.21,78.25"),
            new('r', new[] { 33.5f, 20f, 5f, 17f, 2f }, 0xFF3A86FF, 0xFF2F6DD1, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFFF7B2C, "spark", "M36,8 Q40,14 36,18 Q32,14 36,8 Z"),
            new('r', new[] { 47.5f, 20f, 5f, 17f, 2f }, 0xFF3BD27F, 0xFF30AC68, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFFF7B2C, "spark", "M50,8 Q54,14 50,18 Q46,14 50,8 Z"),
            new('r', new[] { 61.5f, 20f, 5f, 17f, 2f }, 0xFFFFD23F, 0xFFD1AC33, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFFF7B2C, "spark", "M64,8 Q68,14 64,18 Q60,14 64,8 Z"),
        }),
        new("balloon", "Шарик", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 96f, 14f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#9aa1b2:1.6", "M50,62 Q46,72 52,80 Q58,88 50,96"),
            new('p', Array.Empty<float>(), 0xFF4CC9F0, 0xFF3A6CF0, "", "M50,4 Q78,4 78,32 Q78,56 50,64 Q22,56 22,32 Q22,4 50,4 Z"),
            new('p', Array.Empty<float>(), 0xFF3A6CF0, 0xFF2F58C4, "", "M47,63 L53,63 L50,68 Z"),
            new('e', new[] { 42f, 32f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 30.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 37.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 32f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 30.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 37.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,37.0 Q50,40.0 52.6,37.0"),
            new('e', new[] { 36f, 18f, 4f, 7f }, 0xAAFFFFFF, 0x55FFFFFF, "nooutline", ""),
        }),
        new("pumpkin", "Тыква", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 94f, 34f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#3a7d44:4", "M48,24 Q46,12 54,8"),
            new('e', new[] { 30f, 58f, 20f, 28f }, 0xFFFF9F1C, 0xFFE0700A, "", ""),
            new('e', new[] { 70f, 58f, 20f, 28f }, 0xFFFF9F1C, 0xFFE0700A, "", ""),
            new('e', new[] { 50f, 58f, 22f, 30f }, 0xFFFFB347, 0xFFF08214, "", ""),
            new('p', Array.Empty<float>(), 0xFF3D1F05, 0xFF321904, "", "M36,48 L44,48 L40,40 Z"),
            new('p', Array.Empty<float>(), 0xFF3D1F05, 0xFF321904, "", "M56,48 L64,48 L60,40 Z"),
            new('p', Array.Empty<float>(), 0xFF3D1F05, 0xFF321904, "", "M34,62 Q50,76 66,62 L60,66 L56,62 L50,68 L44,62 L40,66 Z"),
            new('p', Array.Empty<float>(), 0xFF4CAF50, 0xFF2E7D32, "", "M58,20 Q70,14 74,22 Q64,22 58,20 Z"),
        }),
        new("ghost", "Призрак", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 96f, 22f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFDFE6F2, "", "M22,48 Q22,10 50,10 Q78,10 78,48 L78,84 Q72,78 66,84 Q60,90 54,84 Q50,78 46,84 Q40,90 34,84 Q28,78 22,84 Z"),
            new('e', new[] { 42f, 42f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 40.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 47.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 42f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 40.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 47.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 50f, 48.5f, 2f, 2.4f }, 0xFFC2344D, 0xFF9F2A3F, "", ""),
            new('e', new[] { 18f, 52f, 6f, 4f }, 0xFFFFFFFF, 0xFFE6ECF5, "", ""),
            new('e', new[] { 82f, 52f, 6f, 4f }, 0xFFFFFFFF, 0xFFE6ECF5, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M10,17 Q10,20 13,20 Q10,20 10,23 Q10,20 7,20 Q10,20 10,17 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M88,12.5 Q88,16 91.5,16 Q88,16 88,19.5 Q88,16 84.5,16 Q88,16 88,12.5 Z"),
        }),
        new("bat", "Летучая мышь", "holiday", new Shape[]
        {
            new('e', new[] { 50f, 96f, 18f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0xFF5A4B7A, 0xFF3A2D55, "", "M50,50 Q30,30 6,36 Q14,42 12,50 Q20,46 24,54 Q30,48 36,58 Z"),
            new('p', Array.Empty<float>(), 0xFF5A4B7A, 0xFF3A2D55, "", "M50,50 Q70,30 94,36 Q86,42 88,50 Q80,46 76,54 Q70,48 64,58 Z"),
            new('e', new[] { 50f, 52f, 16f, 15f }, 0xFF6C5B93, 0xFF4A3B6B, "", ""),
            new('p', Array.Empty<float>(), 0xFF6C5B93, 0xFF584A78, "", "M38,42 L36,28 L44,38 Z"),
            new('p', Array.Empty<float>(), 0xFF6C5B93, 0xFF584A78, "", "M62,42 L64,28 L56,38 Z"),
            new('e', new[] { 43.2f, 52f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 44.14f, 50.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 39.38f, 56.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 56.8f, 52f, 2.8f, 3.4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 57.73f, 50.81f, 0.94f, 1.02f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 60.62f, 56.67f, 2.89f, 1.7f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFD1D1D1, "", "M46,58 L48,62 L50,58 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFD1D1D1, "", "M50,58 L52,62 L54,58 Z"),
        }),
        new("cat", "Котик", "misc", new Shape[]
        {
            new('e', new[] { 50f, 94f, 30f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ff9f1c:6", "M72,80 Q92,76 88,56"),
            new('e', new[] { 50f, 74f, 22f, 18f }, 0xFFFFB347, 0xFFF08A1C, "", ""),
            new('e', new[] { 50f, 74f, 12f, 12f }, 0xFFFFF1DC, 0xFFFFE0B8, "nooutline", ""),
            new('e', new[] { 40f, 88f, 6f, 4f }, 0xFFFFB347, 0xFFD1923A, "", ""),
            new('e', new[] { 60f, 88f, 6f, 4f }, 0xFFFFB347, 0xFFD1923A, "", ""),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFF08A1C, "", "M28,34 L30,12 L44,24 Z"),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFF08A1C, "", "M72,34 L70,12 L56,24 Z"),
            new('p', Array.Empty<float>(), 0xFFFF9FB2, 0xFFFF9FB2, "nooutline", "M32,28 L32,18 L40,25 Z"),
            new('p', Array.Empty<float>(), 0xFFFF9FB2, 0xFFFF9FB2, "nooutline", "M68,28 L68,18 L60,25 Z"),
            new('e', new[] { 50f, 40f, 24f, 20f }, 0xFFFFB347, 0xFFF59A2E, "", ""),
            new('e', new[] { 42f, 42f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 40.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 47.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 42f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 40.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 47.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,47.0 Q50,50.0 52.6,47.0"),
            new('p', Array.Empty<float>(), 0xFFFF7A9A, 0xFFD1647E, "", "M48,46 L52,46 L50,48.5 Z"),
            new('l', new[] { 36f, 47f, 26f, 45f, 1f }, 0xFF8A5A2B, 0xFF8A5A2B, "nooutline", ""),
            new('l', new[] { 36f, 50f, 26f, 51f, 1f }, 0xFF8A5A2B, 0xFF8A5A2B, "nooutline", ""),
            new('l', new[] { 64f, 47f, 74f, 45f, 1f }, 0xFF8A5A2B, 0xFF8A5A2B, "nooutline", ""),
            new('l', new[] { 64f, 50f, 74f, 51f, 1f }, 0xFF8A5A2B, 0xFF8A5A2B, "nooutline", ""),
        }),
        new("penguin", "Пингвин", "misc", new Shape[]
        {
            new('e', new[] { 50f, 94f, 26f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('e', new[] { 50f, 58f, 26f, 32f }, 0xFF2F3650, 0xFF1B1F30, "", ""),
            new('e', new[] { 50f, 64f, 18f, 24f }, 0xFFFFFFFF, 0xFFE6ECF5, "nooutline", ""),
            new('e', new[] { 24f, 62f, 6f, 14f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('e', new[] { 76f, 62f, 6f, 14f }, 0xFF2F3650, 0xFF262C41, "", ""),
            new('e', new[] { 42.4f, 42f, 3.13f, 3.8f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.45f, 40.67f, 1.04f, 1.14f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 38.12f, 47.23f, 3.23f, 1.9f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 57.6f, 42f, 3.13f, 3.8f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 58.65f, 40.67f, 1.04f, 1.14f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 61.88f, 47.23f, 3.23f, 1.9f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0xFFFFB347, 0xFFFF8C1A, "", "M45,48 L55,48 L50,54 Z"),
            new('e', new[] { 40f, 90f, 8f, 4f }, 0xFFFFB347, 0xFFD1923A, "", ""),
            new('e', new[] { 60f, 90f, 8f, 4f }, 0xFFFFB347, 0xFFD1923A, "", ""),
            new('p', Array.Empty<float>(), 0xFFFF4D5E, 0xFFD13F4D, "", "M30,28 Q30,3.0 50,3.0 Q70,3.0 70,28 Z"),
            new('r', new[] { 28.5f, 24f, 43f, 7f, 3.5f }, 0xFFD8414F, 0xFFB13540, "", ""),
            new('e', new[] { 50f, 1f, 4.5f, 4.5f }, 0xFFFFFFFF, 0xFFD1D1D1, "", ""),
            new('r', new[] { 30f, 56f, 40f, 6f, 3f }, 0xFF3A86FF, 0xFF2F6DD1, "", ""),
        }),
        new("robot", "Робот-помощник", "misc", new Shape[]
        {
            new('e', new[] { 50f, 94f, 26f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('l', new[] { 50f, 16f, 50f, 6f, 2.4f }, 0xFF9AA1B2, 0xFF9AA1B2, "", ""),
            new('e', new[] { 50f, 5f, 4f, 4f }, 0xFFFF5FA2, 0xFFD93A80, "spark", ""),
            new('r', new[] { 22f, 16f, 56f, 40f, 16f }, 0xFFE9EDF5, 0xFFC5CCDB, "", ""),
            new('r', new[] { 28f, 22f, 44f, 28f, 12f }, 0xFF2B2F45, 0xFF1A1D2C, "", ""),
            new('e', new[] { 40f, 35f, 5f, 6f }, 0xFF5EF2FF, 0xFF2BC4FF, "eye", ""),
            new('e', new[] { 60f, 35f, 5f, 6f }, 0xFF5EF2FF, 0xFF2BC4FF, "eye", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#5ef2ff:2", "M44,43 Q50,47 56,43"),
            new('e', new[] { 20f, 36f, 4f, 7f }, 0xFFC5CCDB, 0xFFA1A7B3, "", ""),
            new('e', new[] { 80f, 36f, 4f, 7f }, 0xFFC5CCDB, 0xFFA1A7B3, "", ""),
            new('r', new[] { 32f, 58f, 36f, 26f, 10f }, 0xFF9B8CFF, 0xFF6F5EF0, "", ""),
            new('e', new[] { 50f, 70f, 5f, 5f }, 0xFFFFD23F, 0xFFFFB000, "spark", ""),
            new('e', new[] { 26f, 68f, 5f, 9f }, 0xFFC5CCDB, 0xFFA1A7B3, "", ""),
            new('e', new[] { 74f, 68f, 5f, 9f }, 0xFFC5CCDB, 0xFFA1A7B3, "", ""),
            new('r', new[] { 36f, 84f, 10f, 6f, 3f }, 0xFF6B7282, 0xFF575D6A, "", ""),
            new('r', new[] { 54f, 84f, 10f, 6f, 3f }, 0xFF6B7282, 0xFF575D6A, "", ""),
        }),
        new("floe", "Льдинка Floe", "misc", new Shape[]
        {
            new('e', new[] { 50f, 94f, 30f, 3.2f }, 0x40000000, 0x40000000, "shadow", ""),
            new('p', Array.Empty<float>(), 0xFFBFEFFF, 0xFF6CC8FF, "", "M50,8 Q74,30 82,56 Q86,86 50,88 Q14,86 18,56 Q26,30 50,8 Z"),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#ffffffcc:3", "M30,52 Q32,34 46,22"),
            new('e', new[] { 42f, 60f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 43.1f, 58.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 37.5f, 65.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('e', new[] { 58f, 60f, 3.3f, 4f }, 0xFF2B2340, 0xFF2B2340, "eye", ""),
            new('e', new[] { 59.1f, 58.6f, 1.1f, 1.2f }, 0xFFFFFFFF, 0xFFFFFFFF, "eye", ""),
            new('e', new[] { 62.5f, 65.5f, 3.4f, 2f }, 0x99FF7A9A, 0x99FF7A9A, "nooutline", ""),
            new('p', Array.Empty<float>(), 0x00000000, 0x00000000, "stroke:#2b2340:1.8", "M47.4,65.0 Q50,68.0 52.6,65.0"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M16,18 Q16,22 20,22 Q16,22 16,26 Q16,22 12,22 Q16,22 16,18 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M86,26.5 Q86,30 89.5,30 Q86,30 86,33.5 Q86,30 82.5,30 Q86,30 86,26.5 Z"),
            new('p', Array.Empty<float>(), 0xFFFFFFFF, 0xFFCFEFFF, "spark", "M84,73 Q84,76 87,76 Q84,76 84,79 Q84,76 81,76 Q84,76 84,73 Z"),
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

    // ---------- отрисовка ----------
    sealed class Prepared
    {
        public SKPath Path; public SKRect Bounds; public SKShader Fill; public SKColor Outline; public bool HasOutline;
        public bool StrokeOnly; public SKColor StrokeCol; public float StrokeW;
        public string Kind = ""; public float SpinX, SpinY;
    }
    static readonly Dictionary<Shape, Prepared> cache = new();

    static SKColor Col(uint argb) => new((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));
    static SKColor Dark(SKColor c, float k) => new((byte)(c.Red * k), (byte)(c.Green * k), (byte)(c.Blue * k), c.Alpha);

    static Prepared Prep(Shape s)
    {
        if (cache.TryGetValue(s, out var p)) return p;
        p = new Prepared();
        var n = s.N;
        switch (s.K)
        {
            case 'e': p.Path = new SKPath(); p.Path.AddOval(new SKRect(n[0] - n[2], n[1] - n[3], n[0] + n[2], n[1] + n[3])); break;
            case 'r': p.Path = new SKPath(); p.Path.AddRoundRect(new SKRoundRect(new SKRect(n[0], n[1], n[0] + n[2], n[1] + n[3]), n[4], n[4])); break;
            case 'l': p.Path = new SKPath(); p.Path.MoveTo(n[0], n[1]); p.Path.LineTo(n[2], n[3]); p.StrokeOnly = true; p.StrokeCol = Col(s.C1); p.StrokeW = n[4]; break;
            default: p.Path = SKPath.ParseSvgPathData(s.D) ?? new SKPath(); break;
        }
        p.Bounds = p.Path.Bounds;
        string part = s.Part ?? "";
        if (part.StartsWith("stroke:"))
        {
            var bits = part.Split(':');
            p.StrokeOnly = true;
            p.StrokeCol = Hex(bits[1]);
            p.StrokeW = float.Parse(bits[2], System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (part.StartsWith("spin:"))
        {
            var xy = part[5..].Split(',');
            p.Kind = "spin";
            p.SpinX = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture);
            p.SpinY = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
        }
        else p.Kind = part;
        if (!p.StrokeOnly)
        {
            var c1 = Col(s.C1); var c2 = Col(s.C2);
            p.Fill = SKShader.CreateLinearGradient(new SKPoint(0, p.Bounds.Top), new SKPoint(0, p.Bounds.Bottom), new[] { c1, c2 }, null, SKShaderTileMode.Clamp);
            p.HasOutline = p.Kind is "" && c1.Alpha > 150;
            p.Outline = Dark(c1, 0.55f);
        }
        cache[s] = p;
        return p;
    }

    static SKColor Hex(string h)
    {
        h = h.TrimStart('#');
        uint v = Convert.ToUInt32(h.Length == 8 ? h[..6] : h, 16);
        byte a = h.Length == 8 ? Convert.ToByte(h[6..8], 16) : (byte)255;
        return new SKColor((byte)(v >> 16), (byte)(v >> 8), (byte)v, a);
    }

    static readonly SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    static readonly SKPaint stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    // настроения персонажа
    public const int Idle = 0, Music = 1, Hover = 2, Thinking = 3, Waiting = 4, Happy = 5, Eating = 6, Sleeping = 7;

    /// <summary>
    /// mood: Idle, Music (танцует), Hover (прыгает), Thinking (ИИ думает — точки), Waiting (ждёт ответа — «!»),
    /// Happy (радуется — сердечки), Eating (ест файл — жуёт), Sleeping (спит — глаза закрыты, «z»).
    /// kick — сила удара бита 0…1, flip — смотреть влево.
    /// </summary>
    public static void Draw(SKCanvas c, Info ch, SKRect box, double t, int mood, bool flip, float kick = 0, float alpha = 1)
    {
        if (ch == null) return;
        float sc = Math.Min(box.Width, box.Height) / 108f;
        // движение
        float lift, sx = 1, sy = 1, rot = 0;
        bool floaty = ch.Id is "ghost" or "balloon" or "bat" or "floe";
        if (mood == 1)
        {
            float b = (float)Math.Abs(Math.Sin(t * 5.2));
            b = Math.Max(b, kick);
            lift = b * 7;
            sy = 1 - 0.06f * (1 - b); sx = 1 + 0.04f * (1 - b);
            rot = (float)Math.Sin(t * 2.6) * (ch.Cat is "riders" or "moto" ? 7 : 4);
        }
        else if (mood == Hover) lift = (float)Math.Abs(Math.Sin(t * 9)) * 9;
        else if (mood == Happy) { lift = (float)Math.Abs(Math.Sin(t * 7)) * 8; rot = (float)Math.Sin(t * 7) * 5; }
        else if (mood == Eating) { lift = 0; float chew = (float)Math.Abs(Math.Sin(t * 12)); sy = 1 - 0.08f * chew; sx = 1 + 0.06f * chew; }
        else if (mood == Sleeping) { lift = 0; sy = 1 + 0.025f * (float)Math.Sin(t * 1.6); }
        else if (mood == Thinking) { lift = 0.8f; rot = (float)Math.Sin(t * 1.2) * 6; }
        else if (mood == Waiting) { lift = (float)Math.Abs(Math.Sin(t * 3)) * 2; }
        else
        {
            lift = (float)(Math.Sin(t * (floaty ? 1.8 : 2.2)) * 0.5 + 0.5) * (floaty ? 5 : 1.6f);
            if (ch.Cat is "riders") rot = (float)Math.Sin(t * 1.3) * 4;
        }
        bool blink = mood == Sleeping || (mood != Eating && (t % 3.7) < 0.13);
        float spin = (float)(t * (mood == 1 ? 540 : 200) % 360);
        byte A(byte a) => (byte)(a * alpha);

        c.Save();
        c.Translate(box.MidX - 50 * sc, box.MidY - 50 * sc);
        c.Scale(sc);
        if (flip) { c.Translate(100, 0); c.Scale(-1, 1); }
        int idx = 0;
        // тень на земле — не подпрыгивает, а сжимается
        foreach (var s in ch.Shapes)
        {
            if (s.Part != "shadow") continue;
            var p = Prep(s);
            c.Save();
            float k = 1 - Math.Min(0.4f, lift / 25f);
            c.Translate(p.Bounds.MidX, p.Bounds.MidY); c.Scale(k, k); c.Translate(-p.Bounds.MidX, -p.Bounds.MidY);
            fill.Shader = p.Fill; fill.Color = SKColors.Black.WithAlpha(A(255));
            c.DrawPath(p.Path, fill);
            fill.Shader = null;
            c.Restore();
        }
        c.Translate(50, 92 - lift);
        c.RotateDegrees(rot);
        c.Scale(sx, sy);
        c.Translate(-50, -92);
        foreach (var s in ch.Shapes)
        {
            idx++;
            if (s.Part == "shadow") continue;
            var p = Prep(s);
            int saved = -1;
            float extraA = 1;
            if (p.Kind == "eye" && blink)
            {
                saved = c.Save();
                c.Translate(p.Bounds.MidX, p.Bounds.MidY); c.Scale(1, 0.12f); c.Translate(-p.Bounds.MidX, -p.Bounds.MidY);
            }
            else if (p.Kind == "spin")
            {
                saved = c.Save();
                c.RotateDegrees(spin, p.SpinX, p.SpinY);
            }
            else if (p.Kind == "spark")
            {
                float tw = (float)(0.5 + 0.5 * Math.Sin(t * 3.1 + idx * 1.7));
                extraA = 0.25f + 0.75f * tw;
                saved = c.Save();
                float k = 0.7f + 0.3f * tw;
                c.Translate(p.Bounds.MidX, p.Bounds.MidY); c.Scale(k, k); c.Translate(-p.Bounds.MidX, -p.Bounds.MidY);
            }
            if (p.StrokeOnly)
            {
                stroke.Color = p.StrokeCol.WithAlpha((byte)(p.StrokeCol.Alpha * alpha * extraA));
                stroke.StrokeWidth = p.StrokeW;
                c.DrawPath(p.Path, stroke);
            }
            else
            {
                fill.Shader = p.Fill;
                fill.Color = SKColors.Black.WithAlpha((byte)(255 * alpha * extraA));
                c.DrawPath(p.Path, fill);
                fill.Shader = null;
                if (p.HasOutline)
                {
                    stroke.Color = p.Outline.WithAlpha((byte)(p.Outline.Alpha * alpha * extraA));
                    stroke.StrokeWidth = 1.4f;
                    c.DrawPath(p.Path, stroke);
                }
            }
            if (saved >= 0) c.RestoreToCount(saved);
        }
        c.Restore();
        Overlay(c, box, sc, t, mood, alpha);
    }

    static readonly SKPaint ov = new() { IsAntialias = true };
    static readonly SKPaint zp = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    /// <summary>Значки настроения над персонажем: точки «думаю», «!», сердечки, крошки, «z».</summary>
    static void Overlay(SKCanvas c, SKRect box, float sc, double t, int mood, float alpha)
    {
        if (mood is Idle or Music or Hover) return;
        float x0 = box.MidX - 50 * sc, y0 = box.MidY - 50 * sc;
        SKPoint P(float x, float y) => new(x0 + x * sc, y0 + y * sc);
        byte A(double a) => (byte)Math.Clamp(255 * a * alpha, 0, 255);
        switch (mood)
        {
            case Thinking:
                for (int i = 0; i < 3; i++)
                {
                    float k = (float)(0.5 + 0.5 * Math.Sin(t * 5 - i * 0.9));
                    var p = P(66 + i * 11, 10 - k * 5);
                    ov.Color = new SKColor(255, 255, 255, A(0.45 + 0.55 * k));
                    c.DrawCircle(p.X, p.Y, (3.2f + k) * sc, ov);
                }
                break;
            case Waiting:
            {
                var p = P(84, 12);
                float k = (float)(0.85 + 0.15 * Math.Sin(t * 6));
                ov.Color = new SKColor(255, 159, 10, A(1));
                c.DrawCircle(p.X, p.Y, 9 * sc * k, ov);
                ov.Color = new SKColor(255, 255, 255, A(1));
                c.DrawRoundRect(new SKRect(p.X - 1.6f * sc, p.Y - 5.5f * sc, p.X + 1.6f * sc, p.Y + 1.5f * sc), 1.4f * sc, 1.4f * sc, ov);
                c.DrawCircle(p.X, p.Y + 4 * sc, 1.7f * sc, ov);
                break;
            }
            case Happy:
                for (int i = 0; i < 3; i++)
                {
                    double ph = (t * 0.9 + i / 3.0) % 1;
                    var p = P(20 + i * 30 + (float)Math.Sin(t * 3 + i) * 4, 30 - (float)ph * 30);
                    float r = (4 + i % 2) * sc;
                    ov.Color = new SKColor(255, 90, 130, A(1 - ph));
                    using var hp = new SKPath();
                    hp.MoveTo(p.X, p.Y + r * 0.9f);
                    hp.CubicTo(p.X - r * 1.6f, p.Y - r * 0.2f, p.X - r * 0.7f, p.Y - r * 1.4f, p.X, p.Y - r * 0.5f);
                    hp.CubicTo(p.X + r * 0.7f, p.Y - r * 1.4f, p.X + r * 1.6f, p.Y - r * 0.2f, p.X, p.Y + r * 0.9f);
                    c.DrawPath(hp, ov);
                }
                break;
            case Eating:
                for (int i = 0; i < 4; i++)
                {
                    double ph = (t * 1.6 + i * 0.25) % 1;
                    var p = P(40 + i * 7 + (float)ph * (i % 2 == 0 ? -10 : 10), 62 + (float)ph * 26);
                    ov.Color = new SKColor(230, 190, 120, A(1 - ph));
                    c.DrawRect(p.X - 1.6f * sc, p.Y - 1.6f * sc, 3.2f * sc, 3.2f * sc, ov);
                }
                break;
            case Sleeping:
                for (int i = 0; i < 2; i++)
                {
                    double ph = (t * 0.45 + i * 0.5) % 1;
                    var p = P(70 + (float)ph * 18, 22 - (float)ph * 20);
                    float size = (8 + i * 3 + (float)ph * 4) * sc;
                    // буква «z» линиями — без шрифтов
                    zp.Color = new SKColor(200, 210, 255, A(Math.Sin(ph * Math.PI)));
                    zp.StrokeWidth = Math.Max(1.2f, size * 0.16f);
                    using var z = new SKPath();
                    z.MoveTo(p.X, p.Y - size * 0.7f); z.LineTo(p.X + size * 0.6f, p.Y - size * 0.7f);
                    z.LineTo(p.X, p.Y); z.LineTo(p.X + size * 0.6f, p.Y);
                    c.DrawPath(z, zp);
                }
                break;
        }
    }
}
