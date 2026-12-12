using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using MyNotch.Core;
using MyNotch.Render;

namespace MyNotch.UI;

/// <summary>Окно настроек в стиле Windows 11: фон Mica, разделы слева. Изменения применяются сразу.</summary>
public sealed class SettingsWindow : Window
{
    readonly NavigationView nav;
    Button recording;
    Action<HotKey> recordSet;
    string recordOld;

    static AppSettings S => Store.S;
    static Brush CardBrush => (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
    static Brush CardStroke => (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"];
    static Brush Secondary => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];

    public SettingsWindow()
    {
        Title = "Floe — настройки";
        try { if (File.Exists(Tray.IconPath)) AppWindow.SetIcon(Tray.IconPath); } catch { }
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        var titleBar = new Grid { Height = 40, Padding = new Thickness(16, 0, 0, 0) };
        titleBar.Children.Add(new TextBlock { Text = "Floe 4 — настройки", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });

        nav = new NavigationView
        {
            PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
            IsSettingsVisible = false,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            IsPaneToggleButtonVisible = false,
            OpenPaneLength = 230
        };
        nav.MenuItems.Add(Item("Внешний вид", "", "look"));
        nav.MenuItems.Add(Item("Островок и вкладки", "", "island"));
        nav.MenuItems.Add(Item("Виджеты", "", "widgets"));
        nav.MenuItems.Add(Item("Нижняя панель", "", "dock"));
        nav.MenuItems.Add(Item("Горячие клавиши", "", "keys"));
        nav.MenuItems.Add(Item("Поведение и сбережение", "", "behavior"));
        nav.MenuItems.Add(Item("О программе", "", "about"));
        nav.SelectionChanged += (s, e) => { if (e.SelectedItem is NavigationViewItem it) Show((string)it.Tag); };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(titleBar);
        Grid.SetRow(nav, 1);
        root.Children.Add(nav);
        root.RequestedTheme = ElementTheme.Dark;
        root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKey), true);
        Content = root;
        SetTitleBar(titleBar);
        nav.SelectedItem = nav.MenuItems[0];

        double sc = Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        if (sc <= 0) sc = 1;
        int w = (int)(940 * sc), h = (int)(700 * sc);
        var wa = DisplayArea.Primary.WorkArea;
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h));
        Closed += (s, e) => { if (recording != null) AppHost.RegisterHotkeys(); };
    }

    public void Show(string tag)
    {
        foreach (var o in nav.MenuItems) if (o is NavigationViewItem it && (string)it.Tag == tag && nav.SelectedItem != it) { nav.SelectedItem = it; return; }
        nav.Content = Page(tag);
    }

    static NavigationViewItem Item(string text, string glyph, string tag) => new() { Content = text, Icon = new FontIcon { Glyph = glyph }, Tag = tag };

    // ---------- строительные блоки ----------

    static TextBlock H1(string t) => new() { Text = t, FontSize = 26, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 8) };
    static TextBlock H2(string t) => new() { Text = t, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 2) };
    static TextBlock Note(string t) => new() { Text = t, Foreground = Secondary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };

    static Border Row(string title, string desc, FrameworkElement control, bool wide = false)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        text.Children.Add(new TextBlock { Text = title, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrEmpty(desc)) text.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = Secondary, TextWrapping = TextWrapping.Wrap });
        FrameworkElement body;
        if (wide)
        {
            var v = new StackPanel { Spacing = 10 };
            v.Children.Add(text);
            if (control != null) v.Children.Add(control);
            body = v;
        }
        else
        {
            var g = new Grid { ColumnSpacing = 16 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(text);
            if (control != null) { control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1); g.Children.Add(control); }
            body = g;
        }
        return new Border { Background = CardBrush, BorderBrush = CardStroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12), Child = body };
    }

    static ToggleSwitch Toggle(bool value, Action<bool> set)
    {
        var t = new ToggleSwitch { IsOn = value, OnContent = "Вкл", OffContent = "Выкл", MinWidth = 0 };
        t.Toggled += (s, e) => { set(t.IsOn); Store.Notify(); };
        return t;
    }

    static FrameworkElement SliderOf(double min, double max, double step, double value, Action<double> set, string unit = "", double width = 220)
    {
        var label = new TextBlock { Text = Fmt(value, unit), Width = 56, VerticalAlignment = VerticalAlignment.Center, Foreground = Secondary };
        var sl = new Slider { Minimum = min, Maximum = max, StepFrequency = step, Value = value, Width = width };
        sl.ValueChanged += (s, e) => { set(e.NewValue); label.Text = Fmt(e.NewValue, unit); Store.Notify(); };
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        p.Children.Add(sl); p.Children.Add(label);
        return p;
    }

    static string Fmt(double v, string unit) => Math.Round(v).ToString() + unit;

    static RadioButtons Radio(string[] items, int selected, Action<int> set, int columns = 1)
    {
        var r = new RadioButtons { MaxColumns = columns };
        foreach (var i in items) r.Items.Add(i);
        r.SelectedIndex = selected;
        r.SelectionChanged += (s, e) => { if (r.SelectedIndex >= 0) { set(r.SelectedIndex); Store.Notify(); } };
        return r;
    }

    static ComboBox Combo(string[] items, int selected, Action<int> set, double width = 240)
    {
        var cb = new ComboBox { Width = width };
        foreach (var i in items) cb.Items.Add(i);
        cb.SelectedIndex = Math.Clamp(selected, 0, items.Length - 1);
        cb.SelectionChanged += (s, e) => { if (cb.SelectedIndex >= 0) { set(cb.SelectedIndex); Store.Notify(); } };
        return cb;
    }

    FrameworkElement Page(string tag)
    {
        var p = new StackPanel { Spacing = 6, Padding = new Thickness(28, 8, 28, 28), MaxWidth = 880 };
        switch (tag)
        {
            case "look": Look(p); break;
            case "island": IslandPage(p); break;
            case "widgets": WidgetsPage(p); break;
            case "dock": DockPage(p); break;
            case "keys": Keys(p); break;
            case "behavior": Behavior(p); break;
            default: About(p); break;
        }
        return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    // ---------- Внешний вид ----------
    static readonly string[] Accents = { "#0A84FF", "#30D158", "#FF9F0A", "#FF375F", "#BF5AF2", "#64D2FF", "#FFD60A", "#FFFFFF" };
    static readonly string[] Fonts = { "Segoe UI Variable Text", "Segoe UI", "Bahnschrift", "Calibri", "Arial", "Consolas" };

    void Look(StackPanel p)
    {
        p.Children.Add(H1("Внешний вид"));
        p.Children.Add(Row("Тема", "Переключается мгновенно", Radio(Themes.Names, Math.Max(0, Array.IndexOf(Themes.Ids, S.Theme)), i => S.Theme = Themes.Ids[i]), true));
        p.Children.Add(Row("Режим крепления", "Вырез приклеен к верхнему краю и имеет вогнутые «ушки», как чёлка MacBook. Капсула парит с отступом и скруглена со всех сторон.",
            Radio(new[] { "Вырез (Notch)", "Парящая капсула (Pill)" }, S.Pill ? 1 : 0, i => S.Pill = i == 1, 2), true));
        p.Children.Add(Row("Отступ сверху", "Только для капсулы", SliderOf(2, 20, 1, S.TopOffset, v => S.TopOffset = v, " px")));
        p.Children.Add(Row("Ширина в покое", null, SliderOf(110, 320, 2, S.RestW, v => S.RestW = v, " px")));
        p.Children.Add(Row("Высота в покое", null, SliderOf(24, 44, 1, S.RestH, v => S.RestH = v, " px")));
        p.Children.Add(Row("Ширина открытого островка", "Только ширина, высота настраивается отдельно", SliderOf(80, 110, 5, S.ExpandedWidthPct, v => S.ExpandedWidthPct = (int)v, "%")));
        p.Children.Add(Row("Размер шрифта", "Весь текст на островке и панели", SliderOf(80, 120, 5, S.FontScalePct, v => S.FontScalePct = (int)v, "%")));
        p.Children.Add(Row("Высота открытого островка", "Уменьшается только снизу, ширина остаётся прежней. Вкладки подстраиваются под высоту.", SliderOf(250, 400, 10, S.ExpandedHeight, v => S.ExpandedHeight = (int)v, " px")));
        p.Children.Add(Row("Видимость в покое", "0% — островок полностью скрыт и появляется, когда подводите курсор к центру верхнего края",
            SliderOf(0, 100, 5, S.IdleWidthPercent, v => S.IdleWidthPercent = (int)v, "%")));

        p.Children.Add(H2("Стекло и размытие"));
        p.Children.Add(Row("Тонировка стекла", "Для темы «Жидкое стекло»: меньше — прозрачнее, больше — темнее (стекло всё равно остаётся прозрачным)", SliderOf(20, 100, 1, S.GlassOpacity * 100, v => S.GlassOpacity = v / 100, "%")));
        p.Children.Add(Row("Размытие фона", "Для темы «Жидкое стекло»: то, что под островком, размывается самой Windows — в реальном времени и без нагрузки на процессор. Островок виден на скриншотах.",
            Toggle(S.GlassBlur, v => S.GlassBlur = v)));
        p.Children.Add(Row("Сила размытия", null, SliderOf(4, 60, 1, S.BlurStrength, v => S.BlurStrength = (int)v)));

        p.Children.Add(H2("Цвет и шрифт"));
        var sw = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var a in Accents)
        {
            string hex = a;
            var col = Themes.Hex(a, SkiaSharp.SKColors.DodgerBlue);
            var dot = new Ellipse
            {
                Width = 24, Height = 24, Fill = new SolidColorBrush(new Windows.UI.Color { A = 255, R = col.Red, G = col.Green, B = col.Blue }),
                Stroke = new SolidColorBrush(S.Accent == a ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Transparent), StrokeThickness = 2
            };
            var b = new Button { Content = dot, Padding = new Thickness(2), CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0) };
            b.Click += (s, e) => { S.Accent = hex; Store.Notify(); nav.Content = Page("look"); };
            sw.Children.Add(b);
        }
        p.Children.Add(Row("Акцентный цвет", null, sw, true));
        p.Children.Add(Row("Шрифт", "Применяется ко всему тексту островка и панели", Combo(Fonts, Math.Max(0, Array.IndexOf(Fonts, S.Font)), i => S.Font = Fonts[i])));

        p.Children.Add(H2("Монитор"));
        var mons = Monitors.All();
        var names = new List<string> { "Основной монитор", "Тот, где курсор" };
        foreach (var m in mons) names.Add($"Монитор {m.Index + 1}{(m.Primary ? " (основной)" : "")} — {m.Bounds.Right - m.Bounds.Left}×{m.Bounds.Bottom - m.Bounds.Top}");
        int sel = S.Monitor == -1 ? 0 : S.Monitor == -2 ? 1 : S.Monitor + 2;
        p.Children.Add(Row("Где показывать островок", "Нижняя панель всегда на выбранном (или основном) мониторе",
            Combo(names.ToArray(), sel, i => S.Monitor = i == 0 ? -1 : i == 1 ? -2 : i - 2, 320)));
    }

    // ---------- Островок ----------
    static readonly Dictionary<string, string> ModuleNames = new()
    {
        ["music"] = "Сейчас играет: обложка, тексты песен, управление",
        ["widgets"] = "Виджеты: погода, часы мира, таймер, календарь, дела",
        ["clipboard"] = "Буфер обмена: текст, ссылки, картинки, закреплённые",
        ["system"] = "Система: очистка памяти и диска, самые тяжёлые программы",
        ["shelf"] = "Полка файлов",
        ["controls"] = "Управление: Wi-Fi, Bluetooth, звук, яркость, микрофон, звонки",
        ["alerts"] = "Уведомления"
    };

    void IslandPage(StackPanel p)
    {
        p.Children.Add(H1("Островок и вкладки"));
        p.Children.Add(Note("Снимите галочку, чтобы скрыть вкладку. Стрелками меняется порядок."));
        var order = S.TabOrder;
        for (int i = 0; i < order.Count; i++)
        {
            string id = order[i];
            int idx = i;
            var cb = new CheckBox { Content = ModuleNames.TryGetValue(id, out var n) ? n : id, IsChecked = !S.TabsOff.Contains(id) };
            cb.Click += (s, e) =>
            {
                if (cb.IsChecked == true) S.TabsOff.Remove(id);
                else if (S.TabOrder.Count(t => !S.TabsOff.Contains(t)) > 1) S.TabsOff.Add(id);
                else cb.IsChecked = true;
                Store.Notify();
            };
            var up = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 }, IsEnabled = idx > 0 };
            var down = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 }, IsEnabled = idx < order.Count - 1 };
            up.Click += (s, e) => Swap(idx, idx - 1);
            down.Click += (s, e) => Swap(idx, idx + 1);
            var g = new Grid { ColumnSpacing = 8 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(cb);
            Grid.SetColumn(up, 1); g.Children.Add(up);
            Grid.SetColumn(down, 2); g.Children.Add(down);
            p.Children.Add(new Border { Background = CardBrush, BorderBrush = CardStroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 8, 12, 8), Child = g });
        }
        p.Children.Add(H2("Уезжать вверх"));
        p.Children.Add(Row("Прятать островок за верхний край", "Чтобы не мешал вкладкам Chrome. «Только в Chrome» — прячется, когда активен развёрнутый Chrome. Выезжает, если упереть курсор в верхний край по центру экрана.",
            Radio(new[] { "Никогда", "Только в Chrome", "Любое окно у верхнего края", "Всегда" }, S.AutoHideUp, i => S.AutoHideUp = i, 2), true));
        p.Children.Add(Row("Сколько держать курсор у края", "Больше — меньше случайных выездов при клике по вкладкам", SliderOf(0, 1000, 50, S.RevealDelay, v => S.RevealDelay = (int)v, " мс")));
        p.Children.Add(H2("Анимации"));
        p.Children.Add(Row("Скорость анимации", "Пружина: упругая, но собранная", Radio(new[] { "Плавная", "Стандартная", "Быстрая" }, S.Speed, i => S.Speed = i, 3), true));
        p.Children.Add(Row("Задержка раскрытия при наведении", "Защита от случайных срабатываний", SliderOf(0, 500, 10, S.HoverDelay, v => S.HoverDelay = (int)v, " мс")));
        p.Children.Add(Row("Чуть увеличиваться при наведении", "Состояние «наведение» перед раскрытием", Toggle(S.HoverGrow, v => S.HoverGrow = v)));
        p.Children.Add(Row("Раскрываться при перетаскивании файлов", "Островок приоткрывается и подсвечивает зону приёма", Toggle(S.DragOpens, v => S.DragOpens = v)));
        p.Children.Add(H2("Музыка"));
        p.Children.Add(Row("Синхронные тексты песен", "Загружаются из открытой базы LRCLIB, когда открыта вкладка музыки", Toggle(S.Lyrics, v => S.Lyrics = v)));
        p.Children.Add(Row("Текст в свёрнутом островке", "Что показывать рядом с обложкой, пока играет музыка", Radio(new[] { "Ничего", "Название трека", "Текст песни (строка)" }, S.CollapsedText, i => S.CollapsedText = i, 3), true));
        p.Children.Add(Row("Живой эквалайзер в свёрнутом виде", "Выключите для максимальной экономии", Toggle(S.EqAnimation, v => S.EqAnimation = v)));
        p.Children.Add(Row("Показывать смену трека", "Коротко раскрываться с обложкой и названием", Toggle(S.TrackPeek, v => S.TrackPeek = v)));
        p.Children.Add(H2("Буфер обмена"));
        p.Children.Add(Row("Сколько записей помнить", "Закреплённые хранятся всегда; картинок — не больше 15", SliderOf(10, 200, 5, S.ClipMax, v => S.ClipMax = (int)v)));
    }

    void Swap(int a, int b)
    {
        var o = S.TabOrder;
        (o[a], o[b]) = (o[b], o[a]);
        Store.Notify();
        nav.Content = Page("island");
    }

    // ---------- Виджеты ----------
    static readonly (string name, string zone)[] Zones =
    {
        ("Москва", "Europe/Moscow"), ("Рим", "Europe/Rome"), ("Лондон", "Europe/London"), ("Берлин", "Europe/Berlin"), ("Париж", "Europe/Paris"),
        ("Стамбул", "Europe/Istanbul"), ("Дубай", "Asia/Dubai"), ("Ташкент", "Asia/Tashkent"), ("Алматы", "Asia/Almaty"), ("Сеул", "Asia/Seoul"),
        ("Токио", "Asia/Tokyo"), ("Пекин", "Asia/Shanghai"), ("Нью-Йорк", "America/New_York"), ("Лос-Анджелес", "America/Los_Angeles")
    };

    void WidgetsPage(StackPanel p)
    {
        p.Children.Add(H1("Виджеты"));
        var city = new TextBox { Text = S.City, Width = 200 };
        var save = new Button { Content = "Сохранить" };
        save.Click += (s, e) => { S.City = city.Text?.Trim() ?? ""; S.HasCoords = false; Store.Notify(); _ = AppHost.Weather.RefreshAsync(true); };
        p.Children.Add(Row("Город для погоды", "Open-Meteo, без регистрации", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { city, save } }));
        var zoneNames = Zones.Select(z => z.name).ToArray();
        for (int slot = 0; slot < 2; slot++)
        {
            int k = slot;
            var curZone = S.Clocks.Count > k ? S.Clocks[k].Zone : "";
            int idx = Math.Max(0, Array.FindIndex(Zones, z => z.zone == curZone));
            p.Children.Add(Row($"Часы мира {k + 1}", null, Combo(zoneNames, idx, i =>
            {
                while (S.Clocks.Count <= k) S.Clocks.Add(new WorldClock());
                S.Clocks[k] = new WorldClock { Name = Zones[i].name, Zone = Zones[i].zone };
            })));
        }
        p.Children.Add(Row("Длительность фокус-таймера по умолчанию", null, SliderOf(5, 90, 5, S.FocusMinutes, v => S.FocusMinutes = (int)v, " мин")));
    }

    // ---------- Нижняя панель ----------
    void DockPage(StackPanel p)
    {
        p.Children.Add(H1("Нижняя панель"));
        p.Children.Add(Note("Обычная панель задач Windows прячется полностью, внизу появляется плавающий остров. При выходе из Floe — и даже при аварийном завершении — сторож возвращает обычную панель."));
        p.Children.Add(Row("Панель задач-остров", null, Toggle(S.Dock, v => S.Dock = v)));
        p.Children.Add(Row("Увеличение иконок при наведении", "Как в macOS", Toggle(S.DockMagnify, v => S.DockMagnify = v)));
        p.Children.Add(Row("Автоскрытие", "Панель уезжает вниз и выезжает, когда курсор у нижнего края. Развёрнутые окна занимают весь экран.", Toggle(S.DockAutoHide, v => S.DockAutoHide = v)));
        p.Children.Add(H2("Как в Windows"));
        p.Children.Add(Row("Живые превью окон", "Наведите на программу — над ней появятся миниатюры всех её окон; щелчок переключает, крестик закрывает", Toggle(S.DockPreviews, v => S.DockPreviews = v)));
        p.Children.Add(Row("Кнопка поиска", "Открывает поиск Windows (Win+S)", Toggle(S.DockSearch, v => S.DockSearch = v)));
        p.Children.Add(Row("Представление задач", "Все окна и рабочие столы (Win+Tab)", Toggle(S.DockTaskView, v => S.DockTaskView = v)));
        p.Children.Add(Row("Значки программ в фоне", "Telegram, Discord, Steam и другие — как в трее Windows. Закреплённые в Параметрах Windows видны сразу, остальные — под «^». Щелчок, двойной и правый щелчок работают как обычно.", Toggle(S.DockTrayIcons, v => S.DockTrayIcons = v)));
        p.Children.Add(Row("Сеть, звук и батарея", "Щелчок — быстрые настройки Windows; колёсико над значками — громкость", Toggle(S.DockTray, v => S.DockTray = v)));
        p.Children.Add(Row("Язык ввода", "РУС / ENG; щелчок — сменить раскладку", Toggle(S.DockLang, v => S.DockLang = v)));
        p.Children.Add(Note("Ещё: правый щелчок по «Пуску» — меню Win+X; правый щелчок по пустому месту — диспетчер задач; средняя кнопка или Shift+щелчок по программе — новое окно; программы, которые требуют внимания, подсвечиваются оранжевым; полоска справа от часов — свернуть всё."));
        p.Children.Add(H2("Закреплённые программы"));
        if (S.DockPinned.Count == 0) p.Children.Add(Note("Пока ничего. Нажмите правой кнопкой на иконку на панели → «Закрепить на панели»."));
        foreach (var path in S.DockPinned.ToList())
        {
            string pp = path;
            var rm = new Button { Content = "Открепить" };
            rm.Click += (s, e) => { S.DockPinned.Remove(pp); Store.Notify(); nav.Content = Page("dock"); };
            p.Children.Add(Row(System.IO.Path.GetFileNameWithoutExtension(pp), pp, rm));
        }
    }

    // ---------- Горячие клавиши ----------
    void Keys(StackPanel p)
    {
        p.Children.Add(H1("Горячие клавиши"));
        p.Children.Add(Note("Нажмите на кнопку и затем нужное сочетание. Esc — отмена."));
        p.Children.Add(Row("Открыть / закрыть островок", null, KeyButton(S.KeyToggle, k => S.KeyToggle = k)));
        p.Children.Add(Row("Буфер обмена с поиском", null, KeyButton(S.KeyClipboard, k => S.KeyClipboard = k)));
        p.Children.Add(Row("Полка файлов", null, KeyButton(S.KeyShelf, k => S.KeyShelf = k)));
        p.Children.Add(Row("Микрофон вкл/выкл во всех приложениях", null, KeyButton(S.KeyMic, k => S.KeyMic = k)));
        p.Children.Add(Row("Скрыть / показать островок", null, KeyButton(S.KeyHide, k => S.KeyHide = k)));
        var reset = new Button { Content = "Вернуть по умолчанию", Margin = new Thickness(0, 10, 0, 0) };
        reset.Click += (s, e) =>
        {
            S.KeyToggle = new HotKey(3, 0x4E); S.KeyClipboard = new HotKey(3, 0x56); S.KeyMic = new HotKey(3, 0x4D); S.KeyHide = new HotKey(3, 0x48); S.KeyShelf = new HotKey(3, 0x46);
            Store.Notify();
            nav.Content = Page("keys");
        };
        p.Children.Add(reset);
    }

    Button KeyButton(HotKey k, Action<HotKey> set)
    {
        var b = new Button { Content = k.ToString(), MinWidth = 190 };
        b.Click += (s, e) =>
        {
            if (recording != null) recording.Content = recordOld;
            AppHost.UnregisterHotkeys();
            recording = b; recordSet = set; recordOld = k.ToString();
            b.Content = "Нажмите сочетание…";
        };
        return b;
    }

    void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (recording == null) return;
        uint vk = (uint)e.Key;
        e.Handled = true;
        if (vk == 0x1B) { recording.Content = recordOld; recording = null; AppHost.RegisterHotkeys(); return; }
        if (vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5)) return;
        uint mods = 0;
        if (Native.KeyDown(0x11)) mods |= Native.MOD_CONTROL;
        if (Native.KeyDown(0x12)) mods |= Native.MOD_ALT;
        if (Native.KeyDown(0x10)) mods |= Native.MOD_SHIFT;
        if (Native.KeyDown(0x5B) || Native.KeyDown(0x5C)) mods |= Native.MOD_WIN;
        if (mods == 0) { recording.Content = "Нужен Ctrl, Alt, Shift или Win"; return; }
        var hk = new HotKey(mods, vk);
        recordSet(hk);
        recording.Content = hk.ToString();
        recording = null;
        Store.Notify();
    }

    // ---------- Поведение ----------
    void Behavior(StackPanel p)
    {
        p.Children.Add(H1("Поведение и сбережение"));
        p.Children.Add(Row("Засыпать в играх и полноэкранном режиме", "Островок и панель исчезают, опросы останавливаются, приоритет процесса — самый низкий. Процессор почти 0%. Работает только горячая клавиша микрофона. Полный экран на другом мониторе островку не мешает.",
            Toggle(S.SleepInFullscreen, v => { S.SleepInFullscreen = v; Power.Check(); })));
        p.Children.Add(Row("Сторож восстановления", "Маленький фоновый процесс: если Floe вдруг закроется с ошибкой, он вернёт панель задач Windows и перезапустит Floe (не чаще 3 раз за 10 минут).",
            Toggle(S.Watchdog, v => S.Watchdog = v)));
        p.Children.Add(Row("Автообновление от Claude", Updater.SourceDir != null
                ? "Claude кладёт новую версию в папку проекта, Floe сам собирает её в фоне и перезапускается. Папка: " + Updater.SourceDir
                : "Недоступно: Floe запущен не из папки App внутри папки проекта",
            Toggle(S.AutoUpdate, v => S.AutoUpdate = v)));
        var auto = new ToggleSwitch { IsOn = Store.Autostart, OnContent = "Вкл", OffContent = "Выкл", MinWidth = 0 };
        auto.Toggled += (s, e) => Store.Autostart = auto.IsOn;
        p.Children.Add(Row("Запускать вместе с Windows", null, auto));
        p.Children.Add(H2("Уведомления Windows"));
        p.Children.Add(Note(AppHost.Alerts.ToastStatus));
    }

    // ---------- О программе ----------
    void About(StackPanel p)
    {
        p.Children.Add(H1("Floe " + AppHost.Version));
        p.Children.Add(new TextBlock { Text = "Издатель: " + InstallInfo.Publisher + "  ·  © 2026", Opacity = 0.7, Margin = new Thickness(0, 0, 0, 6) });
        p.Children.Add(H2("Что нового в версии 4"));
        foreach (var line in AppHost.WhatsNew) p.Children.Add(new TextBlock { Text = "•  " + line, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });
        var folder = new Button { Content = "Открыть" };
        folder.Click += (s, e) => { try { Directory.CreateDirectory(Store.Dir); Process.Start("explorer.exe", Store.Dir); } catch { } };
        p.Children.Add(H2("Файлы"));
        p.Children.Add(Row("Папка с настройками и журналом ошибок", Store.Dir, folder));
        var exit = new Button { Content = "Выйти из Floe", Margin = new Thickness(0, 14, 0, 0) };
        exit.Click += (s, e) => AppHost.Exit();
        p.Children.Add(exit);
    }
}
