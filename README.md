# WPHelper

Lightweight, open-source local companion helper for **Wallpaper Engine** Web wallpapers.

## Features

### 1. Desktop Icon Toggle
Wallpaper Engine runs Web wallpapers inside a sandboxed browser that cannot directly call Windows APIs. Running `WPHelper` unlocks a 1-click **Hide/Show Desktop Icons** button right on supported wallpapers. If `WPHelper` is not installed, supported wallpapers simply hide those buttons automatically.

### 2. Auto-Hide Idle Cursor *(Off by default)*
Automatically hides the Windows mouse cursor after a configurable idle timeout and restores it the instant you move or click the mouse—configurable directly from supported Wallpaper Engine wallpaper settings (or `%LocalAppData%\WPHelper\config.ini`).

- **Default:** `cursor.enabled=false` (completely idle, 0% CPU until enabled)
- **Modes (`scope`):**
  - `desktop` — only hides when the Windows desktop is focused
  - `nonfullscreen` — hides across apps/desktop, skips fullscreen games & videos *(default when enabled)*
  - `everywhere` — hides across all apps
- **Safe restore:** Automatically restores your Windows cursor scheme on mouse move/click, lock screen (`Win + L`), sleep/wake, UAC prompts, normal exit, or restart.

## Quick Install (Windows 10 / 11)

1. Download this repository (**Code → Download ZIP**) and extract it.
2. Double-click **`install.bat`**.
   - Compiles `WPHelper.cs` locally using Windows' built-in C# compiler (`csc.exe`)—no external downloads, no admin privileges, and no SmartScreen warnings.
   - Choose **`Y`** if you want `WPHelper` to start automatically with Windows.
3. Reload your wallpaper in Wallpaper Engine; the **`ICONS`** button and cursor auto-hide settings will connect automatically.

## Uninstall

Double-click **`uninstall.bat`** to restore cursors, stop `WPHelper`, and delete both the executable and Startup shortcut.

## Local API Endpoints (`127.0.0.1:47821`)

- `GET /status` *(or `/icons/status`)* — returns desktop icon visibility + current cursor auto-hide state
- `POST /toggle` *(or `/icons/toggle`)* — toggles Windows desktop icons via Explorer's `WM_COMMAND 0x7402`
- `GET /cursor/status` — returns current cursor auto-hide config and state
- `POST /cursor/config?enabled=0|1&timeout=5&scope=desktop|nonfullscreen|everywhere&ignoreKeyboard=0|1` — updates and persists cursor auto-hide settings to `%LocalAppData%\WPHelper\config.ini`
- `POST /cursor/restore` — immediately restores the system cursor scheme

## Security & Resource Usage

- **100% open source:** Single pure Win32 C# file (`WPHelper.cs`) with zero external dependencies (no WinForms/GDI+ bloat).
- **Local-only:** Listens strictly on `127.0.0.1:47821` (loopback only—unreachable from your network or the internet).
- **Lightweight:** Compiles to ~20 KB, runs silently with no console window, uses **~3–8 MB RAM** (base Windows .NET runtime) and **0% idle CPU**.
