# Code signing policy

> **Status:** releases are not signed yet. This policy is prepared for the SignPath Foundation program, which we plan to reapply to once the project is more widely used.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## What is signed

Only files built from this repository by GitHub Actions (`.github/workflows/build.yml`) on GitHub-hosted runners:

- `Floe.exe` — the island and taskbar
- `FloeStudio.exe` — settings
- `Floe Setup.exe` — installer

Third-party libraries shipped with Floe (Windows App SDK, SkiaSharp, Vosk, QRCoder) keep their original signatures or stay unsigned; they are not signed as Floe.
Components downloaded at runtime (the Vosk speech model, Piper voice engine and voices) are not part of the signed release.

## Team roles

| Role | Members |
|---|---|
| Authors (committers) | [@7Kustik7](https://github.com/7Kustik7) |
| Reviewers | [@7Kustik7](https://github.com/7Kustik7) |
| Approvers (approve every signing request) | [@7Kustik7](https://github.com/7Kustik7) |

All team members use multi-factor authentication for GitHub and SignPath.
Changes from outside contributors are merged only after review.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.
Details of every optional online feature: [PRIVACY.md](PRIVACY.md).

## Uninstall

Floe Studio → About → Uninstall removes the program, shortcuts, autostart, settings and downloaded voices, and restores the Windows taskbar and wallpaper.
