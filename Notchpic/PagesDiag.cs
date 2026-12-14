using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using MyNotch.Core;
using MyNotch.Render;
using SkiaSharp;

namespace Notchpic;

/// <summary>Сценарии на странице «Джарвис», страница «Диагностика».</summary>
public sealed partial class MainWindow
{
    // ======================= Сценарии =======================
    readonly List<(TextField name, TextField cmds)> scFields = new();

    void SyncScenarioFields()
    {
        var list = S.Scenarios;
        while (scFields.Count < list.Count)
        {
            int i = scFields.Count;
            var n = new TextField { Placeholder = "название" };
            var c = new TextField { Placeholder = "команды через ;" };
            n.Changed = () => { if (i < S.Scenarios.Count) { S.Scenarios[i].Name = n.Text; Changed(true); } };
            c.Changed = () => { if (i < S.Scenarios.Count) { S.Scenarios[i].Commands = c.Text; Changed(true); } };
            scFields.Add((n, c));
        }
        while (scFields.Count > list.Count) scFields.RemoveAt(scFields.Count - 1);
        for (int i = 0; i < list.Count; i++)
        {
            if (!scFields[i].name.Focused && scFields[i].name.Text != list[i].Name) scFields[i].name.Text = list[i].Name ?? "";
            if (!scFields[i].cmds.Focused && scFields[i].cmds.Text != list[i].Commands) scFields[i].cmds.Text = list[i].Commands ?? "";
        }
    }

    void ScenarioRows()
    {
        Group("Режимы (сценарии)");
        Note("Одна фраза — несколько действий: «Джарвис, режим игры». Команды — те же, что говорите Джарвису, через «;». Можно «подожди 3». Создать голосом: «Джарвис, создай режим работа — открой почту, потом громкость 30».");
        SyncScenarioFields();
        for (int i = 0; i < S.Scenarios.Count; i++)
        {
            int k = i;
            var (nf, cf) = scFields[i];
            Block(52, "режим сценарий " + S.Scenarios[i].Name + " " + S.Scenarios[i].Commands, r =>
            {
                float y = r.MidY - 17;
                Field(pc, "scn" + k, new SKRect(r.Left, y, r.Left + 130, y + 34), nf);
                Field(pc, "scc" + k, new SKRect(r.Left + 138, y, r.Right - 84, y + 34), cf);
                Button(pc, "scr" + k, new SKRect(r.Right - 76, y, r.Right - 40, y + 34), "", () =>
                {
                    Changed(); S.ScenarioTest = S.Scenarios[k].Name; Changed(); Bridge.Send(Bridge.RunScenario);
                }, false, "");
                Button(pc, "scd" + k, new SKRect(r.Right - 34, y, r.Right, y + 34), "", () =>
                {
                    if (k < S.Scenarios.Count) { S.Scenarios.RemoveAt(k); BlurField(); scFields.Clear(); Changed(); }
                }, false, "");
            });
        }
        Row("Новый режим", null, 150, 34, r => Button(pc, "scadd", r, "Добавить", () =>
        {
            S.Scenarios.Add(new Scenario { Name = "новый", Commands = "громкость 30; пауза" });
            Changed();
        }, true, ""));
    }

    // ======================= Диагностика =======================
    Dictionary<string, JsonElement> diag;
    DateTime diagAt, diagAsked;
    string keyCheck = "";
    bool keyChecking;
    string reportMsg = "";
    bool floeRunning;
    DateTime runCheckedAt;

    void AskStatus()
    {
        diagAsked = DateTime.Now;
        Bridge.Send(Bridge.Status);
    }

    void ReadStatus()
    {
        try
        {
            string p = Path.Combine(Store.Dir, "status.json");
            if (!File.Exists(p)) return;
            var t = File.GetLastWriteTime(p);
            if (t <= diagAt) return;
            diagAt = t;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            diag = doc.RootElement.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.Clone());
        }
        catch { }
    }

    string D(string k)
    {
        if (diag == null || !diag.TryGetValue(k, out var v)) return "—";
        return v.ValueKind switch
        {
            JsonValueKind.True => "да", JsonValueKind.False => "нет",
            JsonValueKind.String => string.IsNullOrEmpty(v.GetString()) ? "—" : v.GetString(),
            _ => v.ToString()
        };
    }

    void PageDiag()
    {
        Header("Диагностика");
        if ((DateTime.Now - runCheckedAt).TotalSeconds > 2) { floeRunning = Bridge.Running(); runCheckedAt = DateTime.Now; }
        bool running = floeRunning;
        if (running && (DateTime.Now - diagAsked).TotalSeconds > 5) AskStatus();
        ReadStatus();
        if ((DateTime.Now - diagAsked).TotalSeconds < 2 || keyChecking) Invalidate();   // ждём ответ Floe

        Note(running ? "Если что-то не работает — нажмите «Сохранить отчёт» и пришлите файл с рабочего стола." : "Floe сейчас не запущен — запустите его, чтобы увидеть состояние.");
        Row("Обновить", diag == null ? "Нет данных" : "Данные на " + diagAt.ToString("HH:mm:ss"), 150, 34, r => Button(pc, "dgref", r, "Обновить", AskStatus, true, ""));

        Group("Floe");
        Info("Версия", D("version"));
        Info("Windows", D("windows"));
        Info("Работает", D("uptimeMin") + " мин");
        Info("Память", D("memoryMb") + " МБ (в работе " + D("workingSetMb") + " МБ)");
        Info("Спит (игра)", D("sleeping"));

        Group("Джарвис");
        Info("Включён", D("jarvisOn"));
        Info("Состояние", D("jarvisState"));
        Info("Слово «Джарвис»", D("wake"));
        Info("Модель речи", D("speechModel"));
        Info("Голос", D("voice"));
        Info("Микрофон", (D("micRunning") == "да" ? "слушает" : "не слушает") + (D("micMuted") == "да" ? ", выключен в Windows" : "") + (D("micError") != "—" ? " — " + D("micError") : ""));
        Info("Уровень микрофона", D("micLevel"));
        Info("Ключ Gemini / Groq", D("gemini") + " / " + D("groq"));
        Row("Проверить ключи ИИ", keyCheck.Length > 0 ? keyCheck : "Floe Studio спросит Gemini и Groq, принимают ли они ключи", 150, 34, r => Button(pc, "dgkeys", r, keyChecking ? "Проверяю…" : "Проверить", CheckKeys, false, ""));
        Row("Проверить голос", "Джарвис скажет короткую фразу", 150, 34, r => Button(pc, "dgvoice", r, "Сказать", () => Bridge.Send(Bridge.VoiceTest), false, ""));
        Row("Проверить слух", "Джарвис начнёт слушать — скажите что-нибудь", 150, 34, r => Button(pc, "dglisten", r, "Слушать", () => Bridge.Send(Bridge.JarvisListen), false, ""));

        Group("Звук и музыка");
        Info("Музыка", D("music"));
        Info("Перемотка", D("canSeek"));
        Info("Вывод звука", D("output"));

        Group("Отчёт");
        Row("Сохранить отчёт", reportMsg.Length > 0 ? reportMsg : "Архив на рабочем столе: журнал, состояние и настройки без ключей", 150, 34, r => Button(pc, "dgrep", r, "Сохранить", SaveReport, true, ""));
        Row("Папка Floe", Store.Dir, 150, 34, r => Button(pc, "dgdir", r, "Открыть", () => { try { Process.Start("explorer.exe", Store.Dir); } catch { } }));
    }

    void Info(string title, string value) => Row(title, null, 330, 30, r => Gfx.Text(pc, value, r, 12.5f, Dim));

    void CheckKeys()
    {
        if (keyChecking) return;
        keyChecking = true; keyCheck = ""; Invalidate();
        string gem = S.GeminiKey?.Trim() ?? "", grq = S.GroqKey?.Trim() ?? "";
        Task.Run(async () =>
        {
            var parts = new List<string>();
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            async Task<string> Try(string name, HttpRequestMessage req)
            {
                try
                {
                    using var res = await http.SendAsync(req);
                    int c = (int)res.StatusCode;
                    return name + (c == 200 ? ": работает" : c is 401 or 403 or 400 ? ": ключ не подходит" : c == 429 ? ": лимит на сейчас исчерпан" : ": ошибка " + c);
                }
                catch (Exception ex) { return name + ": нет связи (" + ex.Message + ")"; }
            }
            if (gem.Length > 0)
            {
                var q = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1");
                q.Headers.Add("x-goog-api-key", gem);
                parts.Add(await Try("Gemini", q));
            }
            if (grq.Length > 0)
            {
                var q = new HttpRequestMessage(HttpMethod.Get, "https://api.groq.com/openai/v1/models");
                q.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", grq);
                parts.Add(await Try("Groq", q));
            }
            keyCheck = parts.Count == 0 ? "Ключей нет — добавьте на странице «Джарвис»" : string.Join(" · ", parts);
            keyChecking = false;
        });
    }

    void SaveReport()
    {
        try
        {
            AskStatus();
            Thread.Sleep(600);
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string zip = Path.Combine(desk, "Floe report " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".zip");
            if (File.Exists(zip)) File.Delete(zip);
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (var name in new[] { "log.txt", "status.json" })
                {
                    string p = Path.Combine(Store.Dir, name);
                    if (!File.Exists(p)) continue;
                    using var src = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var dst = z.CreateEntry(name).Open();
                    src.CopyTo(dst);
                }
                // настройки — без ключей и токенов
                string sp = Path.Combine(Store.Dir, "settings4.json");
                if (File.Exists(sp))
                {
                    string json = File.ReadAllText(sp);
                    json = System.Text.RegularExpressions.Regex.Replace(json, "\"(GeminiKey|GroqKey|YmToken|PhoneToken)\"\\s*:\\s*\"[^\"]*\"", "\"$1\": \"(скрыто)\"");
                    using var w = new StreamWriter(z.CreateEntry("settings.json").Open());
                    w.Write(json);
                }
            }
            reportMsg = "Сохранено на рабочий стол: " + Path.GetFileName(zip);
            try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
        }
        catch (Exception ex) { reportMsg = "Не получилось: " + ex.Message; }
        Invalidate();
    }
}

public sealed partial class MainWindow
{
    // ======================= Персонажи =======================
    readonly System.Diagnostics.Stopwatch charClock = System.Diagnostics.Stopwatch.StartNew();
    readonly TextField bdayField = new() { Placeholder = "дд.мм" };
    static readonly SKColor CharAccent = new(110, 92, 255);

    void PageCharacters()
    {
        Header("Персонажи");
        Note("Пиксельный персонаж живёт в свёрнутом островке: покачивается в покое, танцует под музыку (в такт, если включено «Под бит»), подпрыгивает, когда наводите мышь, и смотрит в сторону курсора.");
        var cur = Characters.Get(S.Character);
        Row("Сейчас", cur == null ? "Без персонажа" : cur.Name, 150, 34, r => Button(pc, "chnone", r, "Убрать", () => { S.Character = ""; Changed(); }, false, ""));
        RowToggle("chmus", "Танцует под музыку", "Пока играет музыка — вместо эквалайзера", S.CharacterMusic, v => S.CharacterMusic = v);
        RowToggle("chhol", "Праздники", "С 20 декабря по 7 января — снеговик, Дед Мороз, ёлка; на Хэллоуин — тыква и призраки; в день рождения — торт", S.CharacterHolidays, v => S.CharacterHolidays = v);
        if (!bdayField.Focused && bdayField.Text != S.Birthday) bdayField.Text = S.Birthday ?? "";
        bdayField.Changed = () => { string v = bdayField.Text.Trim(); if (v.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d{1,2}\.\d{1,2}$")) { S.Birthday = v; Changed(true); } };
        Row("День рождения", "Например 14.12 — в этот день появятся торт, шарик или подарок", 120, 34, r => Field(pc, "chbd", r, bdayField));

        bool any = false;
        foreach (var (cat, catName) in Characters.Cats)
        {
            var list = Characters.All.Where(x => x.Cat == cat).ToList();
            Group(catName);
            const float cell = 112, ch = 118;
            int cols = Math.Max(1, (int)((View.Width - 60) / cell));
            for (int i = 0; i < list.Count; i += cols)
            {
                var row = list.Skip(i).Take(cols).ToList();
                Block(ch, "персонаж " + string.Join(" ", row.Select(x => x.Name)), r =>
                {
                    any = true;
                    for (int k = 0; k < row.Count; k++)
                    {
                        var it = row[k];
                        var cr = new SKRect(r.Left + k * cell, r.Top + 4, r.Left + k * cell + cell - 10, r.Bottom - 6);
                        bool sel = S.Character == it.Id;
                        string id = "char:" + it.Id;
                        float hv = ui.Hov(id);
                        Gfx.Fill(pc, cr, 14, sel ? CharAccent.WithAlpha(60) : Card.WithAlpha((byte)(Card.Alpha * (0.6f + 0.4f * hv))));
                        if (sel) Gfx.Stroke(pc, cr, 14, CharAccent, 1.5f);
                        int mood = hv > 0.3f ? 2 : sel ? 1 : 0;
                        Characters.Draw(pc, it, new SKRect(cr.MidX - 32, cr.Top + 8, cr.MidX + 32, cr.Top + 72), charClock.Elapsed.TotalSeconds + k * 0.7, mood, false);
                        Gfx.Text(pc, it.Name, new SKRect(cr.Left + 4, cr.Bottom - 30, cr.Right - 4, cr.Bottom - 8), 11.5f, sel ? Txt : Dim, sel, Align.Center);
                        var pick = it;
                        ui.Add(cr, id, () => { S.Character = pick.Id; Changed(); });
                    }
                });
            }
        }
        if (any) Invalidate();   // персонажи в галерее двигаются
    }
}
