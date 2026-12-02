# WPHelper

Lightweight, open-source local companion helper for **Wallpaper Engine** Web wallpapers.

## Features

### Desktop Icon toggle
Wallpaper Engine runs Web wallpapers inside a sandboxed browser that cannot directly call Windows APIs. Running `WPHelper` unlocks native Windows desktop features—starting with a 1-click **Hide/Show Desktop Icons** toggle right on supported wallpapers. If `WPHelper` is not installed, supported wallpapers simply hide those buttons automatically.

## Quick Install (Windows 10 / 11)

1. Download this repository (**Code → Download ZIP**) and extract it.
2. Double-click **`install.bat`**.
   - Compiles `WPHelper.cs` locally using Windows' built-in C# compiler (`csc.exe`)—no external downloads, no admin privileges, and no SmartScreen warnings.
   - Choose **`Y`** if you want `WPHelper` to start automatically with Windows.
3. Reload your wallpaper in Wallpaper Engine; the **`ICONS`** button will appear automatically.

## Uninstall

Double-click **`uninstall.bat`** to stop `WPHelper` and delete both the executable and Startup shortcut.

## Local API Endpoints (`127.0.0.1:47821`)

- `GET /status` *(or `/icons/status`)* — returns `{"ok":true,"app":"WPHelper","visible":true|false}`
- `POST /toggle` *(or `/icons/toggle`)* — toggles Windows desktop icons via Explorer's `WM_COMMAND 0x7402` and returns the updated visibility state.

## Security & Resource Usage

- **100% open source:** Single ~165-line C# file (`WPHelper.cs`) with zero external dependencies.
- **Local-only:** Listens strictly on `127.0.0.1:47821` (loopback only—unreachable from your network or the internet).
- **Lightweight:** Compiles to ~9 KB, runs silently with no console window, uses **~2–6 MB RAM** (depends on Windows built-in .NET runtime) and **0% idle CPU**.


