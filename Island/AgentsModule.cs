using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

// ============================================================================
// ИИ-АГЕНТЫ: кто сейчас работает (Claude Code, Codex, Gemini CLI…) и открытые приложения ИИ
// ============================================================================
public sealed class AgentsModule : ModuleBase
{
    public override string Id => "agents";
    public override string Glyph => "";
    public override string Name => "ИИ-агенты";
    public override bool Ticking => true;

    static readonly SKColor Clay = new(217, 119, 87);

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        var mon = AppHost.Agents;
        if (!Store.S.Agents || mon == null)
        {
            Gfx.Icon(c, "", R(a.Left, a.Top + 40, a.Width, 40), 28, t.Dim);
            Gfx.Text(c, "Слежение за агентами выключено — включите в Floe Studio", R(a.Left, a.Top + 86, a.Width, 22), 13, t.Dim, false, Align.Center);
            return;
        }
        var list = mon.List.OrderByDescending(x => x.Working).ThenBy(x => x.Cli ? 0 : 1).ToList();
        if (list.Count == 0)
        {
            Push(c, 0, a);
            Gfx.Icon(c, "", R(a.Left, a.Top + 30, a.Width, 40), 28, t.Dim);
            Gfx.Text(c, "Агентов не видно", R(a.Left, a.Top + 76, a.Width, 22), 14, t.Text, true, Align.Center);
            Gfx.Text(c, "Запустите Claude Code, Codex или Gemini CLI в терминале — здесь появится, когда агент работает и когда закончил.", R(a.Left + 40, a.Top + 102, a.Width - 80, 40), 12, t.Dim, false, Align.Center);
            Pop(c);
            return;
        }
        float y = a.Top;
        int i = 0;
        double sec = Environment.TickCount64 / 1000.0;
        foreach (var ag in list.Take(5))
        {
            float h = 52;
            var r = R(a.Left, y, a.Width, h);
            y += h + 6;
            if (r.Bottom > a.Bottom + 2) break;
            Push(c, i, r);
            string id = "ag" + ag.Hwnd;
            float hv = ui.Hov(id);
            Gfx.Fill(c, r, 14, Gfx.Mix(t.Card, t.CardHover, hv));
            var ic = R(r.Left + 10, r.Top + 10, 32, 32);
            Gfx.Fill(c, ic, 10, ag.Working ? Clay.WithAlpha(60) : t.CardHover);
            if (ag.Working)
            {
                using var sp = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, StrokeCap = SKStrokeCap.Round, Color = Gfx.A(Clay) };
                var ar = ic; ar.Inflate(-8, -8);
                c.DrawArc(ar, (float)(sec * 360 % 360), 250, false, sp);
                busy = true;
            }
            else Gfx.Icon(c, ag.Cli ? "" : "", ic, 14, ag.Cli ? t.Text : Clay);
            Gfx.Text(c, ag.Name, R(r.Left + 52, r.Top + 7, r.Width - 170, 20), 13, t.Text, true);
            string what = AgentMonitor.Clean(ag.Title);
            Gfx.Text(c, what, R(r.Left + 52, r.Top + 27, r.Width - 170, 18), 11.5f, t.Dim);
            string state = ag.Working ? "работает · " + Fmt(DateTime.Now - ag.WorkStart) : ag.Cli ? "ждёт вас" : "открыт";
            Gfx.Text(c, state, R(r.Right - 116, r.Top, 104, h), 12, ag.Working ? Clay : t.Dim, ag.Working, Align.Right);
            var hw = ag.Hwnd;
            ui.Add(r, id, () => { Native.ActivateWindow(hw); Host.Collapse(); });
            Pop(c);
            i++;
        }
    }
}
