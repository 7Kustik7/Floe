# Security

## Reporting a vulnerability

Please do not open a public issue. Use **Security → Report a vulnerability** on this repository (GitHub private vulnerability reporting). We'll reply as soon as we can.

## How Floe protects you

- **No accounts, no telemetry.** Settings and logs stay in `%LOCALAPPDATA%\Floe`. AI keys and tokens are encrypted with Windows DPAPI.
- **Updates** come only from this repository's GitHub Releases over HTTPS. Every release is built from source by GitHub Actions; SHA-256 checksums are in the release notes.
- **Phone remote** is off by default. When on, it answers only devices in your local network and needs the secret code from Floe Studio; repeated wrong codes are blocked.
- **Jarvis** treats song titles, window titles, button and file names as data, never as commands. It only opens normal web links and known app links, does not press Win+R / Win+X, types text only when you ask it to, and never runs scripts or installers by voice.
- **Diagnostics report** leaves out keys, tokens, what you said to Jarvis, pinned clipboard items, to-dos and your city.
