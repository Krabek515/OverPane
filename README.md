# OverPane

**[Русская версия](README.ru.md)**

A floating always-on-top overlay for Windows. Watch a video, mirror any window, or control your music on top of a game or any other app — without ever minimizing it.

## How it works

OverPane lives in one of two modes:

- **Ghost mode** (default) — the overlay is click-through and never steals focus. Clicks pass straight to whatever is underneath.
- **Control mode** — press `Scroll Lock` (or `Ctrl+Alt+M`) to toggle. The overlay becomes a normal interactive window: move it, resize it by its edges, use the toolbar.

## Three content sources

- **Mirror** — a live clone of any window (video player, Spotify, another browser), rendered by the DWM thumbnail API with near-zero overhead. Supports cropping to show just the video area.
- **Web** — a built-in mini-browser (WebView2 / Chromium) for YouTube, Twitch, etc. In control mode you get full native interaction. This is also the way to watch DRM-protected services, which show black in mirror mode.
- **Media** — system-wide music controls (play/pause/next/prev + now playing) via Windows media API. Works with Spotify, Chrome, and most players.

## Hotkeys

| Key | Action |
|---|---|
| `Scroll Lock` or `Ctrl+Alt+M` | Toggle ghost ⇄ control mode |
| `Ctrl+Alt+O` | Show / hide the overlay |

## Usage

1. Run `OverPane.exe`.
2. Press `Scroll Lock` — a toolbar appears.
3. `Mirror → Pick` to clone a window (choose from the list or click it directly), `Web` for the built-in browser, `Media` for music controls.
4. Drag the ⠿ handle to move, drag window edges to resize, use the slider for opacity.
5. `Crop` lets you cut the mirrored image down to just the video area; `Fit` restores it.
6. Press `Scroll Lock` again — the overlay goes ghost and clicks fall through to your app.

## Known limitations

- Games must run in **borderless windowed** mode. True exclusive fullscreen bypasses the Windows compositor, so no normal window can draw over it (only injected overlays like Steam's can, which is out of scope and unfriendly to anti-cheat).
- DRM video (Netflix etc.) shows black in mirror mode — that is deliberate OS-level capture protection. Use the **Web** tab instead.
- Click/key forwarding into the mirrored window is best-effort: it works with browsers and most players, but apps that require real foreground focus may not respond.

## Build

Requires .NET 8 SDK (Windows).

```
dotnet build OverPane.sln
dotnet publish OverPane.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```
