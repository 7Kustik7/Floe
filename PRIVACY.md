# Privacy policy / Политика конфиденциальности

**Floe does not collect, store or send any personal data to the authors.** There are no accounts, no telemetry, no analytics and no ads.
Settings and the log are kept only on your computer, in `%LOCALAPPDATA%\Floe`.

Floe connects to other services only for features you use, and each of them can be switched off:

| Feature | Service | What is sent | How to turn off |
|---|---|---|---|
| Weather widget | Open-Meteo (open-meteo.com) | the city you chose (default Tashkent) | Floe Studio → «Виджеты» (убрать погоду) |
| Song lyrics | LRCLIB, lyrics.ovh, Genius | artist and song title | Floe Studio → «Вырез и островок» → «Тексты песен» |
| Album covers (when the player gives none) | iTunes Search, Deezer | artist and song title | Floe Studio → «Вырез и островок» → «Обложки из интернета» |
| Jarvis (voice assistant), smart mode | Google Gemini or Groq — only with **your own** API key | the recorded phrase or its text, and a short context (time, what's playing, window title) | do not add a key, or turn Jarvis off |
| Jarvis, first start | alphacephei.com, GitHub, Hugging Face | nothing — one-time download of the offline speech model and voice | turn Jarvis off |
| Yandex Music likes | Yandex Music API — only if you sign in | the like/dislike for the current track | Floe Studio → «Вырез и островок» → Яндекс Музыка → «Выйти» |
| Updates | GitHub (api.github.com) | nothing personal — asks for the latest release at start and every 6 hours | Floe Studio → «Общие» → «Обновляться автоматически» |
| Phone remote | your local Wi-Fi only, protected by a secret code | music, volume, screen picture to your phone | off by default; Floe Studio → «Телефон» |

Floe is open source: everything above can be checked in this repository.

---

**Floe не собирает и не отправляет авторам никаких личных данных.** Нет аккаунтов, телеметрии, аналитики и рекламы.
Настройки и журнал хранятся только на вашем компьютере, в `%LOCALAPPDATA%\Floe`.

Floe обращается к другим сервисам только ради функций, которыми вы пользуетесь, и каждую можно выключить:

- **Погода** — Open-Meteo: выбранный город или координаты.
- **Тексты песен** — LRCLIB, lyrics.ovh, Genius: исполнитель и название песни.
- **Обложки**, если плеер их не дал — iTunes, Deezer: исполнитель и название песни.
- **Джарвис, умный режим** — Google Gemini или Groq, только с вашим собственным ключом: записанная фраза или её текст и короткий контекст (время, что играет, заголовок окна). Без ключа — ничего.
- **Джарвис, первый запуск** — один раз скачивает модель речи и голос (alphacephei.com, GitHub, Hugging Face); ничего не отправляется.
- **Лайки Яндекс Музыки** — только если вы вошли: лайк/дизлайк текущего трека.
- **Обновления** — GitHub: при запуске и раз в 6 часов спрашивает номер последней версии; ничего личного не отправляется. Выключается в Floe Studio → «Общие».
- **Пульт с телефона** — только в вашей домашней сети и по секретному коду; по умолчанию выключен.
