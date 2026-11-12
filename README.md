# OverPane

**[Русская версия](README.ru.md)**

A floating always-on-top overlay for Windows. Pick any running window and OverPane shows a live mirror of it on top of your game or any other app — without ever minimizing it.

## How it works

OverPane lives in one of two modes:

- **Ghost mode** (default) — the overlay is click-through and never steals focus. Clicks pass straight to whatever is underneath.
- **Control mode** — press `Scroll Lock` (or `Ctrl+Alt+M`) to toggle. The overlay becomes a normal interactive window: move it, resize it by its edges, use the toolbar.

The mirrored image is rendered by the DWM thumbnail API — a live, GPU-composited copy of the source window with near-zero overhead.

## Usage

1. Run `OverPane.exe` — an icon appears in the system tray.
2. Press `Scroll Lock` — a toolbar shows up.
3. Press **Pick window** and choose from the list, or use "Pick by clicking" and click the window itself.
4. Drag the ⠿ handle to move, drag the edges to resize.
5. **Crop** lets you cut the mirrored image down to just the video area; **Fit** restores it.
6. Press `Scroll Lock` again — the overlay goes ghost and clicks fall through to your app.

## Settings

Open **Settings** (gear button in control mode, or via the tray menu):

- **Language** — system default / Русский / English
- **Opacity** — overlay transparency
- **Control mode hotkey** — click the field and press any key combo
- **Launch with Windows** — autostart

## Hotkeys

| Key | Action |
|---|---|
| `Scroll Lock` or `Ctrl+Alt+M` | Toggle ghost ⇄ control mode (configurable in settings) |
| `Ctrl+Alt+O` | Show / hide the overlay |

The tray icon's context menu offers the same actions plus Exit.

## Known limitations

- Games must run in **borderless windowed** mode. True exclusive fullscreen bypasses the Windows compositor, so no normal window can draw over it (only injected overlays like Steam's can, which is out of scope and unfriendly to anti-cheat).
- DRM video (Netflix etc.) shows black in mirror mode — that is deliberate OS-level capture protection.
- Click/key forwarding into the mirrored window is best-effort: it works with browsers and most players, but apps that require real foreground focus may not respond.
- **Browsers freeze while fully covered.** Chrome and friends pause rendering when their window is completely occluded, so the mirror shows a stale frame. Relaunch the browser with `--disable-backgrounding-occluded-windows` (e.g. append it to the Target field of the Chrome shortcut) to keep it live. Regular apps like video players are unaffected.

## Build

Requires .NET 8 SDK (Windows).

```
dotnet build OverPane.sln
dotnet publish OverPane.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```
