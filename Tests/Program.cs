using MyNotch.Core;

// Простые автотесты без фреймворков: каждая проверка — строка в выводе, любой провал → код выхода 1.
int failed = 0, passed = 0;
void Check(string name, bool ok, string detail = "")
{
    if (ok) { passed++; Console.WriteLine("  ok   " + name); }
    else { failed++; Console.WriteLine("  FAIL " + name + (detail.Length > 0 ? " — " + detail : "")); }
}
void Eq(string name, string got, string want) => Check(name, got == want, $"получили «{got}», ждали «{want}»");

Console.WriteLine("Floe tests");

// ---------- напоминания
var now = new DateTime(2026, 12, 17, 13, 0, 0);    // четверг
{
    var (t, d) = ReminderParser.Parse("позвонить маме через 30 мин", now);
    Check("через 30 мин", d == now.AddMinutes(30), d?.ToString() ?? "null");
    Eq("через 30 мин — текст", t, "Позвонить маме");
}
{
    var (t, d) = ReminderParser.Parse("купить хлеб в 18:30", now);
    Check("в 18:30", d == now.Date.AddHours(18).AddMinutes(30), d?.ToString() ?? "null");
    Eq("в 18:30 — текст", t, "Купить хлеб");
}
{
    var (_, d) = ReminderParser.Parse("завтра в 9 тренировка", now);
    Check("завтра в 9", d == now.Date.AddDays(1).AddHours(9), d?.ToString() ?? "null");
}
{
    var (_, d) = ReminderParser.Parse("call mom in 2 hours", now);
    Check("in 2 hours", d == now.AddHours(2), d?.ToString() ?? "null");
}
{
    var (t, d) = ReminderParser.Parse("просто заметка", now);
    Check("без времени — без напоминания", d == null);
    Eq("без времени — текст тот же", t, "Просто заметка");
}

// ---------- диктовка
Eq("диктовка: ggggg убирается", TextClean.Dictation("So gggggggggggg"), "So");
Eq("диктовка: повтор слова", TextClean.Dictation("hello hello hello hello world"), "hello world");
Eq("диктовка: обычный текст не трогается", TextClean.Dictation("Привет, как дела?"), "Привет, как дела?");
{
    // 2 с тишины + 1 с звука + 2 с тишины → обрезается почти до 1 с
    var pcm = new byte[16000 * 2 * 5];
    for (int i = 16000 * 2 * 2; i < 16000 * 2 * 3; i += 2) { short v = (short)(Math.Sin(i * 0.05) * 8000); pcm[i] = (byte)v; pcm[i + 1] = (byte)(v >> 8); }
    var cut = TextClean.TrimSilence(pcm);
    Check("тишина по краям обрезается", cut.Length < pcm.Length / 2 && cut.Length >= 16000 * 2, $"{cut.Length} байт");
}

// ---------- перевод
try
{
    Store.S.Language = "en";
    Eq("перевод: точное совпадение", L.T("Настройки"), "Settings");
    Eq("перевод: фрагмент", L.T("5 мин назад"), "5 min ago");
    Eq("перевод: шаблон", string.Format(L.T("{0} закончится к {1}"), L.T("Снег"), "18:00"), "Snow ends by 18:00");
    Check("перевод: в английских строках нет кириллицы", !L.T("Время вышло · 5 мин").Any(ch => ch >= '\u0400' && ch <= '\u04FF'), L.T("Время вышло · 5 мин"));
    Store.S.Language = "ru";
    Eq("русский не меняется", L.T("Настройки"), "Настройки");
}
catch (Exception ex) { Check("перевод: словарь без повторов ключей", false, ex.GetBaseException().Message); }

Console.WriteLine($"\n{passed} ok, {failed} failed");
return failed == 0 ? 0 : 1;
