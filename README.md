<p align="center"><img src="docs/hero.png" alt="Floe — Dynamic Island for Windows"></p>

<h1 align="center">Floe</h1>

<p align="center">
  <b>A free, open-source Dynamic Island and floating taskbar for Windows 10 &amp; 11</b><br>
  music · calls · weather · widgets · clipboard · quick launch · offline voice assistant · dictation
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/7Kustik7/Floe?label=download&color=6E5CFF" alt="Latest release"></a>
  <a href="../../releases"><img src="https://img.shields.io/github/downloads/7Kustik7/Floe/total?color=C14FD6" alt="Downloads"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/7Kustik7/Floe?color=444" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 and 11">
</p>

<p align="center"><a href="#русский">Русский</a> · <a href="#install">Install</a> · <a href="PRIVACY.md">Privacy</a></p>

---

Floe puts a small capsule at the top of your screen that grows into an island when you need it — like Dynamic Island on iPhone — and can replace the Windows taskbar with a clean floating dock.
Everything is configured in a separate app, **Floe Studio**, that doesn't run in the background.

<p align="center"><img src="docs/tour.gif" width="720" alt="Floe in 20 seconds"></p>

### How it works — 3 steps

1. **Install** — download [Floe-Setup.exe](../../releases/latest/download/Floe-Setup.exe) and run it. A short tour on the island shows you around.
2. **Just use your PC** — the pill at the top shows what's happening: the song that's playing, a call, a timer, a download. Scroll over it to change the volume.
3. **Hover to open** — the island expands with tabs: music with lyrics, weather, widgets, app launcher, AI chat. Press **Ctrl+Alt+J** for Jarvis or **Ctrl+Alt+D** to dictate.

Want to change something? Open **Floe Studio** from the Start menu.

<p align="center"><img src="docs/demo.gif" width="760" alt="Floe island tabs"></p>

<table>
  <tr>
    <td><img src="docs/music.png" alt="Music"></td>
    <td><img src="docs/widgets.png" alt="Widgets"></td>
  </tr>
  <tr>
    <td><img src="docs/controls.png" alt="Controls"></td>
    <td><img src="docs/launcher.png" alt="Quick launch"></td>
  </tr>
  <tr>
    <td><img src="docs/system.png" alt="System"></td>
    <td><img src="docs/studio.png" alt="Floe Studio"></td>
  </tr>
</table>

<p align="center"><img src="docs/characters.gif" width="760" alt="25 characters"><br><sub>25 characters that live in the collapsed island and dance to your music</sub></p>

## Features

**Island**
- Now playing for any player (Spotify, YouTube, Yandex Music, Apple Music…): cover, controls, seeking, synced lyrics, likes for Spotify, Yandex Music and YouTube Music, 10 progress-bar styles that move to the beat
- Call timer for Telegram, Discord, WhatsApp, Zoom and browser calls
- Widgets: weather (incl. any ski resort — top and base of the slopes), world clock, focus timer, calendar, to-dos, network speed, countdown
- Clipboard history with search and images, a shelf for dragging files
- Quick launch (Alt+Space): apps, calculator, web search
- AI chat (Ctrl+Alt+A) with your own free Gemini or Groq key — drop in images, PDF, Word, Excel or PowerPoint files
- Weather tab: hourly and 7-day forecast, wind, humidity, pressure, sunrise/sunset, precipitation and UV cards
- Live pill: time and weather, downloads, camera/mic in use dots, labeled timer with a ring, files on the shelf, holiday garland, liquid wave with music
- Event cards with buttons: reminder "+10 min" / done, timer "Again"
- Characters have moods: thinking, waiting, happy, eating a file, sleeping
- Dictation (Ctrl+Alt+D): speak and the text is typed into any field
- Notes and reminders that understand time: "call mom in 30 min", "tomorrow 9:00 meeting"
- 25 cute animated characters — riders, bikes, holidays — that dance to your music
- Controls: volume, brightness, Wi-Fi, Bluetooth, microphone, audio output
- Windows notifications on the island, "Do not disturb"

**Jarvis — voice assistant**
- Say "Jarvis, …" or press Ctrl+Alt+J; keeps listening for a follow-up after answering
- Instant offline commands: music, volume, brightness, timers, open files and folders, Chrome profiles, Steam accounts, "click …", "scroll down"
- Short commands without the name while music plays: "stop", "next", "louder"
- Modes: one phrase runs several actions ("game mode" → Steam, Discord, volume 40)
- Questions and complex requests through your own free Gemini or Groq key
- Speech recognition (Vosk) and a neural voice (Piper) run on your PC
- Understands Russian and English: with the English interface it downloads an English speech model and answers with the Windows voice

**Taskbar and more**
- Floating dock with magnification, live window previews and tray icons
- Window snapping: hold Shift while dragging a window
- Live video wallpapers, stream mode (hidden from OBS), game mode (Floe sleeps in fullscreen games)
- Phone remote over Wi-Fi: music, volume, touchpad, screen view — via QR code
- 11 themes, 6 fonts, notch or capsule; interface in English, Russian and Uzbek

## Install

Download **[Floe-Setup.exe](../../releases/latest/download/Floe-Setup.exe)** and run it — it downloads the latest release and installs Floe in under a minute.

Or manually: download **Floe.zip** from [Releases](../../releases/latest), extract it and run **Floe Setup**.

Releases are not code-signed yet, so Windows SmartScreen may say "Windows protected your PC" — click **More info → Run anyway**.
Every release is built from this source by GitHub Actions; its SHA-256 checksums are listed in the release notes. You can also check any file on [VirusTotal](https://www.virustotal.com/gui/home/upload).
Floe updates itself: at start and every 6 hours it installs the newest release from GitHub (can be turned off in Floe Studio → General).
Uninstall: Floe Studio → About → Uninstall (restores the Windows taskbar and wallpaper).

## Privacy

No accounts, no telemetry, no ads. Online features (weather, lyrics, covers, Jarvis with your AI key) are optional — see [PRIVACY.md](PRIVACY.md).

## Build

```
dotnet publish MyNotch.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o App
dotnet publish Notchpic\Notchpic.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o App
```

C#, .NET 8, WinUI 3 (Windows App SDK), SkiaSharp. Every push to `main` is built by GitHub Actions and published as a release.

## Authors

- **Tommy** ([@7Kustik7](https://github.com/7Kustik7)) — idea, design, testing, everything that matters
- **Claude** (AI by Anthropic) — coding partner

## License

[MIT](LICENSE) © 2026 tomscorp.

If you like Floe, a ⭐ helps other people find it.

---

<a id="русский"></a>

# Floe — по-русски

**Floe** — бесплатный островок в стиле Dynamic Island и плавающая панель задач для Windows 10 и 11.
Вверху экрана живёт маленькая капсула: музыка, звонки, виджеты, буфер обмена, быстрый запуск. Внизу — аккуратная панель-остров вместо обычной панели задач.
И голосовой помощник **Джарвис**: открывает программы, папки, профили Chrome и аккаунты Steam, управляет музыкой и отвечает на вопросы.
Настройки — в отдельном приложении **Floe Studio**: открыли, поменяли, закрыли. В фоне оно не работает.

### Как это работает — 3 шага

1. **Установите** — скачайте [Floe-Setup.exe](../../releases/latest/download/Floe-Setup.exe) и запустите. Короткое знакомство на островке всё покажет.
2. **Просто пользуйтесь компьютером** — пилюля вверху показывает, что происходит: какая песня играет, звонок, таймер, загрузка. Колесо мыши над ней — громкость.
3. **Наведите курсор** — островок раскроется: музыка с текстом песни, погода, виджеты, запуск программ, ИИ-чат. **Ctrl+Alt+J** — Джарвис, **Ctrl+Alt+D** — диктовка.

Хотите что-то поменять — откройте **Floe Studio** из меню «Пуск».

## Что умеет

**Островок**
- Сейчас играет: обложка, управление, перемотка (тянуть полоску или колёсиком), 10 стилей полоски (волна, комета, сердечки, неон, «Бит»…), полоска двигается под бит, синхронные тексты песен
- Таймер звонков и голосовых: Telegram, Discord, WhatsApp, WeChat, Zoom и браузер
- Виджеты: погода (и любой горнолыжный курорт — верх и низ трасс), часы мира, фокус-таймер, календарь, дела, скорость сети, обратный отсчёт
- История буфера обмена с поиском и картинками, полка для перетаскивания файлов
- Быстрый запуск: программы, команды, калькулятор, поиск в интернете
- ИИ-чат (Ctrl+Alt+A) с вашим бесплатным ключом Gemini или Groq: можно перетащить картинки, PDF, Word, Excel, PowerPoint
- Вкладка «Погода»: прогноз по часам и на неделю, ветер, влажность, давление, восход и закат, осадки, УФ
- Живая пилюля: часы и погода, загрузки, точки занятых камеры и микрофона, таймер с подписью и кольцом, файлы на полке, новогодняя гирлянда, жидкая волна под музыку
- Карточки событий с кнопками: напоминание «+10 мин» / готово, таймер «Ещё раз»
- У персонажей настроения: думает, ждёт, радуется, ест файл, спит
- Диктовка (Ctrl+Alt+D): говорите — текст печатается в любое поле
- Заметки и напоминания понимают время: «позвонить маме через 30 минут», «завтра в 9 встреча»; голосом — «Джарвис, напомни…»
- 25 персонажей: райдеры, мото, праздники — моргают и танцуют под музыку в свёрнутом островке
- Управление: звук, яркость, Wi-Fi, Bluetooth, микрофон, устройства вывода
- Система: очистка памяти и временных файлов
- ИИ-агенты: Claude Code, Codex, Gemini CLI — видно, кто работает и кто закончил
- Уведомления Windows прямо на островке

**Джарвис — голосовой помощник**
- «Джарвис, …» или Ctrl+Alt+J; после ответа слушает продолжение без имени, как Алиса
- Без имени, пока играет музыка: «играй», «стоп», «дальше», «громче», «тише», «лайк»
- Быстрые команды работают на компьютере без интернета: музыка и перемотка, громкость, яркость, таймер, папки и файлы, профили Chrome, аккаунты Steam, «нажми …», «листай вниз»
- Вопросы и сложные просьбы — через бесплатный ключ Gemini или Groq
- Нейроголос Piper (Дмитрий, Денис, Руслан, Ирина) прямо на компьютере
- Режимы: «режим игры» — несколько действий одной фразой; создаются в Studio или голосом
- Понимает английский; «Не беспокоить»
- Страница «Диагностика» в Floe Studio и отчёт одной кнопкой

**Панель задач**
- Плавающая панель с увеличением иконок, живыми превью окон и значками программ в фоне
- Уступает место развёрнутым окнам, автоскрытие, жидкое стекло

**И ещё**
- Лёгкая привязка окон: зажмите Shift и тащите окно — появятся зоны
- Живые обои из видео (декодирует видеокарта, на паузе в играх)
- Режим стрима: островок не попадает в запись OBS, текст уведомлений скрыт
- Игры: Floe засыпает в полноэкранных играх и не тратит процессор, а после игры показывает сводку
- Пульт для телефона по Wi-Fi: музыка, громкость, микрофон, буфер обмена — по QR-коду
- 11 тем, 6 шрифтов, вырез или капсула, тонкая настройка размеров

## Установка

Скачайте **[Floe-Setup.exe](../../releases/latest/download/Floe-Setup.exe)** и запустите — он сам скачает последнюю версию и установит Floe меньше чем за минуту.

Или вручную: скачайте **Floe.zip** из раздела [Releases](../../releases/latest), распакуйте и запустите **Floe Setup**.

В релизе Floe уже собран: установщик просто копирует программу и создаёт ярлыки на рабочем столе и в меню «Пуск» (папка tomscorp) — за несколько секунд.
Удаление: Floe Studio → «О программе» → «Удалить…» — убирает всё и возвращает панель задач и обои Windows.

Сборки пока не подписаны, поэтому Windows может показать «Windows защитила ваш компьютер» — нажмите «Подробнее» → «Выполнить в любом случае».
Каждый релиз собирается из этого кода в GitHub Actions; контрольные суммы SHA-256 — в описании релиза. Любой файл можно проверить на [VirusTotal](https://www.virustotal.com/gui/home/upload).

Подробная инструкция на русском — в **README.txt** внутри архива.

## Готовая сборка

В репозитории есть GitHub Actions (`.github/workflows/build.yml`): собирает Floe при каждом обновлении ветки main и публикует релиз.
Получится Floe.zip с папкой `Prebuilt` — «Floe Setup» тогда ставит программу за секунды, без .NET и сборки.

## Сборка из исходников

```
dotnet publish MyNotch.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o App
dotnet publish Notchpic\Notchpic.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o App
```

Стек: C#, .NET 8, WinUI 3 (Windows App SDK), SkiaSharp, Windows.UI.Composition.

## Приватность

Без аккаунтов, телеметрии и рекламы. Настройки и журнал хранятся только на компьютере, в `%LOCALAPPDATA%\Floe`.
Онлайн-функции (погода, тексты песен, обложки, Джарвис с вашим ключом ИИ, лайки Яндекс Музыки) включаются и выключаются в Floe Studio — подробно в [PRIVACY.md](PRIVACY.md).

## Авторы

- **Tommy** ([@7Kustik7](https://github.com/7Kustik7)) — идея, дизайн, тестирование и всё главное
- **Claude** (ИИ от Anthropic) — помощник по коду

## Лицензия

[MIT](LICENSE) © 2026 tomscorp.

## Сторонние компоненты

Скачиваются при первом включении Джарвиса:
- Vosk и модель vosk-model-small-ru — распознавание речи на компьютере (Apache-2.0)
- Piper и голоса ru_RU (Дмитрий, Денис, Руслан, Ирина) — нейроголос на компьютере (MIT)
