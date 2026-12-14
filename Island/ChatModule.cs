using System.Runtime.InteropServices;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace MyNotch.Island;

/// <summary>
/// ИИ-чат на острове (Ctrl+Alt+A): вопросы и файлы — картинки, PDF, Word, Excel, PowerPoint, текст.
/// Файлы можно перетащить прямо на остров, пока открыта эта вкладка, или выбрать скрепкой.
/// </summary>
public sealed class ChatModule : ModuleBase
{
    public override string Id => "chat";
    public override string Glyph => "";
    public override string Name => "ИИ-чат";
    public override bool Animating => base.Animating || AiChat.Busy;

    readonly TextField input = new() { Placeholder = "Спросите что-нибудь или перетащите файл…" };
    float scroll;          // сколько пикселей прокручено от низа
    float contentH;
    string note = "";
    long noteAt;

    public ChatModule()
    {
        input.Submit = SendNow;
        AiChat.Changed += () => { scroll = 0; Host?.Kick(); };
    }

    void SendNow()
    {
        string q = input.Text;
        if (q.Trim().Length == 0 && AiChat.Pending.Count == 0) return;
        input.Text = ""; input.Caret = 0;
        _ = AiChat.Send(q);
    }

    public void Focus() { input.Focus(); Host.RequestKeyboard(); }

    /// <summary>Файлы, брошенные на остров, когда открыт чат.</summary>
    public void AddFiles(IEnumerable<string> files)
    {
        string err = AiChat.Attach(files);
        if (err != null) { note = err; noteAt = Environment.TickCount64; }
        Host?.Kick();
    }

    public override bool Key(int vk)
    {
        if (vk == 0x1B && input.Text.Length == 0 && AiChat.Pending.Count > 0) { AiChat.Pending.Clear(); return true; }
        return input.Key(vk);
    }
    public override void Char(char ch) => input.Char(ch);
    public override void Blur() { if (input.Focused) input.Blur(); }
    public override bool Wheel(int delta)
    {
        scroll = Math.Clamp(scroll + (delta > 0 ? 40 : -40), 0, Math.Max(0, contentH));
        return true;
    }

    // ---------- выбор файлов ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OFN
    {
        public int lStructSize; public IntPtr hwndOwner, hInstance; public string lpstrFilter, lpstrCustomFilter;
        public int nMaxCustFilter, nFilterIndex; public IntPtr lpstrFile; public int nMaxFile; public string lpstrFileTitle;
        public int nMaxFileTitle; public string lpstrInitialDir, lpstrTitle; public int Flags; public short nFileOffset, nFileExtension;
        public string lpstrDefExt; public IntPtr lCustData, lpfnHook; public string lpTemplateName; public IntPtr pvReserved; public int dwReserved, FlagsEx;
    }
    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref OFN o);

    void Pick()
    {
        const int Max = 16384;
        IntPtr buf = Marshal.AllocHGlobal(Max * 2);
        try
        {
            Marshal.Copy(new byte[Max * 2], 0, buf, Max * 2);
            var o = new OFN
            {
                lStructSize = Marshal.SizeOf<OFN>(), hwndOwner = Host.Hwnd,
                lpstrFilter = L.T("Файлы для ИИ") + "\0*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.pdf;*.docx;*.xlsx;*.pptx;*.txt;*.md;*.csv;*.json;*.html;*.log;*.cs;*.py;*.js\0" + L.T("Все файлы") + "\0*.*\0\0",
                lpstrFile = buf, nMaxFile = Max, lpstrTitle = L.T("Файлы для ИИ-чата"),
                Flags = 0x1000 | 0x800 | 0x200 | 0x80000 | 0x8   // FILEMUSTEXIST | PATHMUSTEXIST | ALLOWMULTISELECT | EXPLORER | NOCHANGEDIR
            };
            if (!GetOpenFileNameW(ref o)) return;
            // несколько файлов: «папка\0файл1\0файл2\0\0», один — полный путь
            var parts = new List<string>();
            int off = 0;
            while (true)
            {
                string s = Marshal.PtrToStringUni(buf + off * 2);
                if (string.IsNullOrEmpty(s)) break;
                parts.Add(s); off += s.Length + 1;
            }
            var files = parts.Count == 1 ? parts : parts.Skip(1).Select(f => Path.Combine(parts[0], f)).ToList();
            AddFiles(files);
        }
        catch (Exception ex) { Log.Write(ex); }
        finally { Marshal.FreeHGlobal(buf); }
    }

    // ---------- перенос строк для пузырей ----------
    static List<string> Lines(string s, float width, float size)
    {
        var res = new List<string>();
        foreach (var para in (s ?? "").Replace("\r", "").Split('\n'))
        {
            string p = para.Replace("**", "").Replace("`", "").Replace("### ", "").Replace("## ", "").Replace("# ", "");
            if (p.StartsWith("* ") || p.StartsWith("- ")) p = "• " + p[2..];
            if (p.Length == 0) { res.Add(""); continue; }
            string line = "";
            foreach (var w in p.Split(' '))
            {
                string trial = line.Length == 0 ? w : line + " " + w;
                if (Gfx.Measure(trial, size) > width && line.Length > 0) { res.Add(line); line = w; }
                else line = trial;
                // очень длинное слово (ссылка) — режем
                while (Gfx.Measure(line, size) > width && line.Length > 8)
                {
                    int cut = line.Length - 1;
                    while (cut > 1 && Gfx.Measure(line[..cut], size) > width) cut--;
                    res.Add(line[..cut]); line = line[cut..];
                }
            }
            res.Add(line);
        }
        while (res.Count > 0 && res[^1].Length == 0) res.RemoveAt(res.Count - 1);
        return res;
    }

    protected override void Paint(SKCanvas c, UiState ui, SKRect a, float dt)
    {
        var t = T;
        const float fs = 12.5f, lh = 17f;
        float inputH = 40;
        float pendH = AiChat.Pending.Count > 0 ? 28 : 0;
        var list = R(a.Left, a.Top, a.Width, a.Height - inputH - pendH - 8);

        // ----- сообщения -----
        Push(c, 0, list);
        if (AiChat.Messages.Count == 0)
        {
            Gfx.Text(c, AiChat.HasKey ? "Спросите что угодно или перетащите сюда файл" : "Нужен бесплатный ключ Gemini или Groq", R(a.Left, list.MidY - 26, a.Width, 20), 14, t.Text, true, Align.Center);
            Gfx.Text(c, AiChat.HasKey ? "Картинки, PDF, Word, Excel, PowerPoint и текст — Gemini понимает всё; с Groq документы читаются как текст" : "Floe Studio → Джарвис → «Получить ключ» — карта не нужна",
                R(a.Left, list.MidY - 2, a.Width, 18), 11.5f, t.Dim, false, Align.Center);
        }
        else
        {
            float bw = a.Width * 0.82f;
            // сначала меряем высоты, потом рисуем снизу вверх
            var items = new List<(ChatMsg m, List<string> lines, float h)>();
            foreach (var m in AiChat.Messages)
            {
                string txt = m.Role == "model" && m.Text.Length == 0 && AiChat.Busy ? "Думаю" + new string('.', 1 + (int)(Environment.TickCount64 / 400 % 3)) : m.Text;
                var lines = Lines(txt, bw - 24, fs);
                float h = 14 + lines.Count * lh + (m.Files.Count > 0 ? 24 : 0);
                items.Add((m, lines, h));
            }
            contentH = Math.Max(0, items.Sum(i => i.h + 8) - list.Height);
            scroll = Math.Clamp(scroll, 0, contentH);
            c.Save();
            c.ClipRect(list);
            float y = list.Bottom + scroll;
            for (int k = items.Count - 1; k >= 0; k--)
            {
                var (m, lines, h) = items[k];
                y -= h;
                if (y > list.Bottom) { y -= 8; continue; }
                if (y + h < list.Top) break;
                bool me = m.Role == "user";
                float w = Math.Min(bw, Math.Max(lines.Select(l => Gfx.Measure(l, fs)).DefaultIfEmpty(0).Max() + 24, m.Files.Count > 0 ? 180 : 60));
                var b = me ? R(a.Right - w, y, w, h) : R(a.Left, y, w, h);
                Gfx.Fill(c, b, 14, me ? Themes.Accent.WithAlpha(230) : m.Error ? new SKColor(255, 69, 58, 50) : t.Card);
                var col = me ? Themes.AccentText : t.Text;
                float ty = b.Top + 7;
                if (m.Files.Count > 0)
                {
                    string names = string.Join(", ", m.Files.Select(f => f.Name));
                    Gfx.Icon(c, "", R(b.Left + 10, ty, 16, 18), 11, col);
                    Gfx.Text(c, names, R(b.Left + 28, ty, b.Width - 38, 18), 11, col.WithAlpha(210));
                    ty += 24;
                }
                foreach (var ln in lines) { Gfx.Text(c, ln, R(b.Left + 12, ty, b.Width - 24, lh), fs, col); ty += lh; }
                // копировать ответ
                if (!me && m.Text.Length > 0 && !m.Error)
                {
                    string id = "cpy" + k;
                    var cr = R(b.Right + 4, b.Bottom - 24, 24, 24);
                    if (ui.Hov("bub" + k) > 0.05f || ui.Hov(id) > 0.05f)
                        ui.IconButton(c, id, cr, "", 10, t.Dim, t.Card, () =>
                        {
                            ClipboardIO.WriteText(Host.Hwnd, AiChat.Plain(m.Text));
                            Host.ShowPeek("", "Скопировано", "", Themes.Accent);
                        });
                    ui.Add(b, "bub" + k);
                }
                y -= 8;
            }
            c.Restore();
            if (scroll > 2) Gfx.Text(c, "↓ к последним — колесо мыши", R(a.Left, list.Bottom - 14, a.Width, 12), 9.5f, t.Dim, false, Align.Center);
        }
        Pop(c);

        // ----- приложенные файлы -----
        float yy = list.Bottom + 4;
        if (pendH > 0)
        {
            float x = a.Left;
            for (int i = 0; i < AiChat.Pending.Count; i++)
            {
                var f = AiChat.Pending[i];
                string label = f.Name.Length > 22 ? f.Name[..19] + "…" : f.Name;
                float w = Gfx.Measure(label, 11) + 40;
                if (x + w > a.Right) break;
                var chip = R(x, yy, w, 24);
                Gfx.Fill(c, chip, 12, t.Card);
                string g = f.Kind switch { "image" => "", "pdf" => "", "office" => "", _ => "" };
                Gfx.Icon(c, g, R(chip.Left + 6, chip.Top, 16, 24), 10, Themes.Accent);
                Gfx.Text(c, label, R(chip.Left + 24, chip.Top, w - 40, 24), 11, t.Text);
                int ii = i;
                ui.IconButton(c, "rmf" + i, R(chip.Right - 20, chip.Top + 3, 18, 18), "", 8, t.Dim, SKColors.Transparent, () => { if (ii < AiChat.Pending.Count) AiChat.Pending.RemoveAt(ii); Host.Kick(); });
                x += w + 6;
            }
            yy += pendH;
        }

        // ----- строка ввода -----
        var ir = R(a.Left, a.Bottom - inputH, a.Width - 128, inputH);
        Push(c, 1, R(a.Left, a.Bottom - inputH, a.Width, inputH));
        input.Draw(c, ui, "chatin", ir, Focus);
        ui.IconButton(c, "chatfile", R(a.Right - 122, ir.Top + 4, 32, 32), "", 13, t.Text, t.Card, Pick);
        ui.IconButton(c, "chatnew", R(a.Right - 84, ir.Top + 4, 32, 32), "", 13, t.Text, t.Card, () => { AiChat.Clear(); scroll = 0; });
        ui.IconButton(c, "chatsend", R(a.Right - 46, ir.Top + 4, 46, 32), AiChat.Busy ? "" : "", 13, Themes.AccentText, Themes.Accent, SendNow);
        Pop(c);

        if (note.Length > 0 && Environment.TickCount64 - noteAt < 5000)
            Gfx.Text(c, note, R(a.Left, a.Bottom - inputH - 16, a.Width, 14), 10.5f, new SKColor(255, 159, 10), false, Align.Center);
    }
}
