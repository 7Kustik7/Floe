using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>
/// Быстрый запуск (Alt+Пробел): строка поиска программ, команд, калькулятор и поиск в интернете.
/// Пока строка пустая — закреплённые и часто запускаемые программы.
/// </summary>
public sealed class LauncherModule : ModuleBase
{
    public override string Id => "launcher";
    public override string Glyph => "";
    public override string Name => "Быстрый запуск";

    readonly TextField query = new() { Placeholder = "Программа, команда, пример 2+2 или запрос в интернет…" };
    List<LaunchItem> results = new();
    int sel;
    string lastQuery = "";

    public LauncherModule()
    {
        query.Changed = () => { Refresh(); Host?.Kick(); };
        query.Submit = () => { if (results.Count > 0) Launch(results[Math.Clamp(sel, 0, results.Count - 1)]); };
        Launcher.Changed += () => { Refresh(); Host?.Kick(); };
    }

    public override void Shown() { base.Shown(); Launcher.EnsureIndex(); }

    /// <summary>Открыть с фокусом в строке поиска (Alt+Пробел).</summary>
    public void Focus()
    {
        query.Text = ""; query.Caret = 0; Refresh();
        query.Focus(); Host.RequestKeyboard();
    }

    void Refresh()
    {
        lastQuery = query.Text;
        results = Launcher.Search(query.Text);
        sel = 0;
    }

    void Launch(LaunchItem i)
    {
        Launcher.Run(i);
        if (i.Kind != "calc") { query.Text = ""; query.Caret = 0; Refresh(); Host.Collapse(); }
    }

    void TogglePin(LaunchItem i)
    {
        if (i.Kind != "app") return;
        var pins = Store.S.LauncherPins;
        if (pins.Contains(i.Target)) pins.Remove(i.Target); else if (pins.Count < 12) pins.Add(i.Target);
        Store.SaveSoon();
        Host.ShowPeek("", pins.Contains(i.Target) ? "Закреплено в быстром запуске" : "Откреплено", i.Name, Themes.Accent);
    }

    public override bool Key(int vk)
    {
        if (results.Count > 0 && query.Text.Length > 0)
        {
            if (vk == 0x28) { sel = Math.Min(results.Count - 1, sel + 1); return true; }   // ↓
            if (vk == 0x26) { sel = Math.Max(0, sel - 1); return true; }                   // ↑
        }
        if (vk == 0x1B && query.Text.Length > 0) { query.Text = ""; query.Caret = 0; Refresh(); return true; }
        return query.Key(vk);
    }
    public override void Char(char ch) => query.Char(ch);
    public override void Blur() { if (query.Focused) query.Blur(); }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        if (query.Text != lastQuery) Refresh();
        Push(c, 0, R(a.Left, a.Top, a.Width, 40));
        query.Draw(c, ui, "lq", R(a.Left, a.Top, a.Width, 40), () => { query.Focus(); Host.RequestKeyboard(); });
        Pop(c);
        float y = a.Top + 50;

        if (query.Text.Trim().Length == 0)
        {
            // закреплённые и часто запускаемые
            var pins = Store.S.LauncherPins.Select(Launcher.Find).ToList();
            var freq = Launcher.Frequent(12).Where(f => !Store.S.LauncherPins.Contains(f.Target)).Take(Math.Max(0, 12 - pins.Count)).ToList();
            var tiles = pins.Concat(freq).Take(12).ToList();
            Push(c, 1, R(a.Left, y, a.Width, a.Bottom - y));
            if (!Launcher.Ready && tiles.Count == 0) Gfx.Text(c, "Собираю список программ…", R(a.Left, y, a.Width, 30), 13, t.Dim, false, Align.Center);
            else if (tiles.Count == 0)
            {
                Gfx.Text(c, "Начните печатать — найдутся программы, команды и примеры вроде 15*4.", R(a.Left, y + 10, a.Width, 20), 13, t.Dim, false, Align.Center);
                Gfx.Text(c, "Правый щелчок по программе в результатах — закрепить её здесь.", R(a.Left, y + 32, a.Width, 20), 12, t.Dim, false, Align.Center);
            }
            else
            {
                int cols = 6;
                float tw = a.Width / cols, th = Math.Min(78, (a.Bottom - y) / 2);
                for (int i = 0; i < tiles.Count; i++)
                {
                    var it = tiles[i];
                    var r = R(a.Left + (i % cols) * tw, y + (i / cols) * th, tw, th);
                    if (r.Bottom > a.Bottom + 1) break;
                    string id = "lt" + i;
                    float hv = ui.Hov(id);
                    if (hv > 0.01f) Gfx.Fill(c, R(r.Left + 4, r.Top, r.Width - 8, r.Height - 4), 12, t.Card.WithAlpha((byte)(t.Card.Alpha * hv)));
                    var ic = Launcher.IconFor(it);
                    var ir = R(r.MidX - 18, r.Top + 6, 36, 36);
                    if (ic != null) Gfx.ImageFit(c, ic, ir); else Gfx.Icon(c, "", ir, 20, t.Dim);
                    bool pinned = Store.S.LauncherPins.Contains(it.Target);
                    int pi = Store.S.LauncherPins.IndexOf(it.Target);
                    if (pinned && pi < 6 && Store.S.LauncherQuickKeys) Gfx.Text(c, (pi + 1).ToString(), R(ir.Right - 2, ir.Top - 4, 14, 14), 9, Themes.Accent, true);
                    Gfx.Text(c, it.Name, R(r.Left + 6, r.Top + 46, r.Width - 12, 16), 11, t.Text, false, Align.Center);
                    var item = it;
                    ui.Add(r, id, () => Launch(item), () => TogglePin(item));
                }
                if (Store.S.LauncherQuickKeys && Store.S.LauncherPins.Count > 0)
                    Gfx.Text(c, "Ctrl+Alt+1…6 — первые шесть закреплённых", R(a.Left, a.Bottom - 16, a.Width, 14), 10, t.Dim, false, Align.Right);
            }
            Pop(c);
            return;
        }

        // результаты поиска
        Push(c, 1, R(a.Left, y, a.Width, a.Bottom - y));
        float rh = 34;
        int max = Math.Max(1, (int)((a.Bottom - y) / rh));
        if (!Launcher.Ready) Gfx.Text(c, "Собираю список программ…", R(a.Left, a.Bottom - 16, a.Width, 14), 10, t.Dim, false, Align.Right);
        for (int i = 0; i < Math.Min(results.Count, max); i++)
        {
            var it = results[i];
            var r = R(a.Left, y + i * rh, a.Width, rh - 2);
            string id = "lr" + i;
            float hv = ui.Hov(id);
            bool s = i == sel;
            if (s || hv > 0.01f) Gfx.Fill(c, r, 10, s ? t.CardHover : t.Card.WithAlpha((byte)(t.Card.Alpha * hv)));
            var ir = R(r.Left + 8, r.MidY - 11, 22, 22);
            var ic = Launcher.IconFor(it);
            if (ic != null) Gfx.ImageFit(c, ic, ir);
            else Gfx.Icon(c, it.Glyph.Length > 0 ? it.Glyph : "", ir, 14, it.Kind == "calc" ? Themes.Accent : t.Text);
            Gfx.Text(c, it.Name, R(r.Left + 40, r.Top, r.Width - 170, r.Height), 13, t.Text, it.Kind == "calc");
            string hint = s ? (it.Kind == "app" ? "Enter — открыть" : it.Hint.Length > 0 ? it.Hint : "Enter") : it.Hint;
            if (Store.S.LauncherPins.Contains(it.Target)) hint = "📌 " + hint;
            Gfx.Text(c, hint, R(r.Right - 160, r.Top, 150, r.Height), 11, t.Dim, false, Align.Right);
            var item = it; int k = i;
            ui.Add(r, id, () => Launch(item), () => TogglePin(item));
        }
        Pop(c);
    }
}
