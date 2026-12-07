# OverPane

**[Русская версия](README.ru.md)**

A floating always-on-top overlay for Windows 10/11 that shows a **live mirror of any window** on top of your game or fullscreen app. Watch a video, monitor a chat, or control your music player without ever alt-tabbing.

![OverPane mirroring a window](docs/images/mirror-hero.png)

## Features

- **Live mirror of any window** — pick a running app and its content floats above everything, updating in real time (GPU-composited DWM thumbnails, near-zero overhead)
- **Three modes** — full control, click-through ghost, and a UI-less interactive mode
- **Click-through ghost mode** — clicks fall through the overlay straight into your game
- **Hold-to-interact** — hold a key to temporarily click/type in the mirrored app, release and the overlay is a ghost again. No mode juggling
- **Hold + mouse wheel** — smooth opacity control right on the mirror
- **Crop** — Paint-style selection: drag a rectangle over the image to keep only the area you care about (survives source resizes, minimized windows, slow drags)
- **Global hotkeys that work inside games** — low-level keyboard hook, fully remappable
- **Remembers everything** — position, size, crop and the source window are restored on the next launch (optional)
- **Browser-friendly** — automatically relaunches Chromium browsers (Chrome, Edge, Brave, Opera, Vivaldi, Yandex) with the flag that keeps them rendering when covered — no manual setup
- **English and Russian UI** — auto-detected from the system, switchable in settings
- **Tray icon, autostart with Windows, adjustable opacity**

## Download

Grab `OverPane.exe` from [**Releases**](https://github.com/Krabek515/OverPane/releases). It's a single self-contained file — no installation and no .NET runtime required. Put it anywhere and run it.

> Windows SmartScreen may warn about an unrecognized app — that's expected for an unsigned binary. Click **More info → Run anyway**.

## Quick start

1. Run `OverPane.exe` — it appears in the system tray.
2. In the overlay press **Pick window** and choose the app to mirror (or use *Pick by clicking* and click the window itself).
3. Move the overlay by dragging the empty space, resize it by its edges and corners like a normal window.
4. Press `F1` to enter ghost mode — clicks now pass through into your game.

![Window picker](docs/images/picker.png)

## Modes

| Mode | What it does |
|---|---|
| **Control** | Toolbar visible, clicks and keystrokes go to the mirrored app |
| **Ghost** | No UI, the overlay is fully click-through — play your game |
| **No-UI interactive** | No UI, but clicks reach the mirrored app — control a player without any chrome |

## Hotkeys

All hotkeys are remappable in Settings (click the field, press the combo). A key can also be a bare modifier like `Alt`.

| Default | Action |
|---|---|
| `F1` | Control ⇄ Ghost |
| `F2` | Ghost ⇄ No-UI interactive |
| `F4` | Show / hide the overlay |
| `F3` (hold) | While held: clicks reach the app even in ghost mode. Hold + wheel = opacity |
| `Ctrl+Alt+M` | Backup control-mode toggle, always active |

![Settings](docs/images/settings.png)

## Known limitations

These are Windows platform restrictions, not bugs — every similar tool (OBS, Discord, OnTopReplica) has them:

- **Exclusive-fullscreen games** draw over everything, including any overlay. Use *borderless windowed* mode in the game.
- **Minimized source windows freeze** — Windows does not render minimized windows at all, so the mirror holds its last frame until you restore the window.
- **DRM-protected video** (Netflix and similar) shows black in any mirror — protection happens below the compositor.
- **Only the active browser tab can be mirrored** — inactive tabs are never rendered by the OS.

## How it works

- Live mirroring uses the **DWM thumbnail API** — the same GPU-composited redirection the taskbar and Alt-Tab use, so it costs almost nothing and works for hardware-accelerated apps.
- Input forwarding posts mouse/keyboard messages to the source window's queue.
- Hotkeys use a **low-level keyboard hook** (`WH_KEYBOARD_LL`), which keeps working while games eat normal global hotkeys, and swallows the bound keys so they never leak into the game.
- The overlay is a WPF window plus a raw Win32 layered window hosting the thumbnail — that's what allows true per-pixel transparency.

## Building from source

Requires the .NET 8 SDK on Windows:

```
git clone https://github.com/Krabek515/OverPane.git
cd OverPane
dotnet publish OverPane.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

The single-file exe lands in `bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/`.

## License

[MIT](LICENSE)
