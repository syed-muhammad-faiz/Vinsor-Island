# VINSOR ISLAND

A real Windows Dynamic Island — a floating, liquid-glass pill anchored at the top center of
your screen. It shows the time, now-playing media, battery and connectivity at a glance,
opens into a compact hover card, and expands into a full control dashboard with spring
physics animations.

Built with C# / .NET 8 (WPF). Runs entirely on your PC — no telemetry, no network account,
no cloud storage.

![VINSOR ISLAND icon](assets/images/vinsor-icon.png)

---

## Contents

1. [Overview](#overview)
2. [Features](#features)
3. [Requirements](#requirements)
4. [Install (Setup EXE)](#install-setup-exe)
5. [Portable EXE](#portable-exe)
6. [First run](#first-run)
7. [Using the island](#using-the-island)
8. [Settings reference](#settings-reference)
9. [Uninstall](#uninstall)
10. [Build from source](#build-from-source)
11. [Publish a self-contained EXE](#publish-a-self-contained-exe)
12. [Build the setup EXE](#build-the-setup-exe)
13. [Project structure](#project-structure)
14. [Architecture](#architecture)
15. [Data, logs and privacy](#data-logs-and-privacy)
16. [Troubleshooting](#troubleshooting)
17. [Known limitations](#known-limitations)

---

## Overview

VINSOR ISLAND is a WPF desktop app that draws a transparent, always-on-top, click-through
window across the screen and renders a single animated "island" pill inside it. The pill has
three visual states:

| State | What it is | Size (default) |
| --- | --- | --- |
| Compact | Clock, media chip, battery | 300 × 42 DIP |
| Hover | Glance card: clock, date, single media chip, battery | 380 × 64 DIP |
| Expanded | Dashboard: media controls, volume/brightness, radios, focus timer, quick actions | 680 × 340 DIP |

State changes are animated with a custom spring integrator (stiffness/damping), so the island
morphs smoothly instead of popping. The hover card only opens after a 150 ms dwell, so simply
moving the cursor across the top edge doesn't flash a panel.

An optional **Liquid glass** surface turns the island into translucent frosted glass.
The effect is strictly island-only — the Settings window always stays opaque.

---

## Features

**Glance surface**
- 12-hour clock with date; optional seconds
- Now-playing media: app icon, track title, animated waveform
- Battery glyph + percentage
- Connectivity status dot (green online / red offline)
- Weather chip (city, temperature, °C/°F)

**Expanded dashboard**
- Media transport controls (previous / play-pause / next) via Windows GSMTC
- Volume and screen-brightness sliders
- Wi-Fi and Bluetooth toggle buttons (fall back to the Windows Settings page when the OS
  blocks a direct radio toggle)
- Focus timer with configurable work/break durations
- Quick settings shortcuts

**Notifications**
- Windows UserNotificationListener integration; preview banners slide in when other apps notify
- Preview text is disableable in Settings → Privacy

**Appearance**
- Graphite and AMOLED-black surfaces, accent color, adjustable opacity
- Liquid glass mode (island only)
- Island scale, corner radius and a vector "halo" shadow (30-ring layered shadow, revealed
  after morphs, dimmed while resizing)

**Motion**
- Spring-based morphs with speed and elasticity controls
- Distance-aware expand: large expansions unfold instead of snapping
- Floating bob animation (pauses during show/hide; settles smoothly)
- Show/hide animations (scale + fade + slide) — no one-frame flash on re-enable
- Reduced-motion option

**Desktop integration**
- System tray: Settings, Show/hide island, Restart, Exit
- Single instance (a named mutex plus a named pipe; a second launch opens Settings on the
  running copy instead of starting a duplicate island)
- Start with Windows / start hidden
- Always-on-top and hide-in-fullscreen options
- Monitor selection, center/left/right alignment, horizontal offset and top offset

**Privacy**
- All data stays on the device
- Clipboard monitoring and clipboard preview are separate toggles and can be turned off;
  clipboard contents are held in memory only and never written to disk
- Notification previews can be disabled

---

## Requirements

### To run the installed / portable build

- **Windows 10 version 2004 (build 19041) or newer, or Windows 11**, 64-bit (x64).
- Nothing else. The published EXE is **self-contained**: the .NET 8 runtime is bundled, so
  the Microsoft .NET Desktop Runtime does **not** need to be installed.
- Optional: notification access permission, granted on first use for notification banners.
- 32-bit Windows is not supported.

### To build from source

- **.NET 8 SDK** (not just the runtime) on Windows 10/11 x64.
  Verify with `dotnet --info` — the SDK version should be `8.x`.
- The projects target `net8.0-windows10.0.19041.0`. The Windows Desktop targeting pack is
  restored automatically by the SDK.
- Two NuGet packages are restored at build time: `NAudio` and `System.Management`.
- Inno/NSIS are not required; the installer is produced with the built-in Windows
  **IExpress** tool.

---

## Install (Setup EXE)

`installer\VINSOR-Island-Setup.exe` is a self-extracting IExpress package that contains the
app, `install.cmd` and `uninstall.cmd`.

1. Double-click **VINSOR-Island-Setup.exe**.
2. If Windows SmartScreen appears ("Windows protected your PC"), click **More info** →
   **Run anyway**. The app is unsigned (no code-signing certificate).
3. The installer copies the app to:
   `%LocalAppData%\Programs\VinsorIsland\`
4. It creates:
   - Desktop shortcut **VINSOR Island.lnk**
   - Start Menu shortcut **VINSOR Island.lnk**
   - Uninstall entry **VINSOR Island** under
     `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VinsorIsland`
5. The island starts immediately. On a fresh install the Settings window opens so you can
   flip the **Turn on island** switch.

Silent install (no extraction UI): run the setup with `/Q`.

The installer runs per-user and never requests administrator rights.

---

## Portable EXE

`dist\VinsorIsland.exe` is the same app as a single self-contained file (about 69 MB).

- Copy it anywhere and double-click it.
- No installation, no .NET runtime needed.
- Settings and logs still live under `%AppData%\VinsorIsland` and
  `%LocalAppData%\VinsorIsland`.
- Only one instance runs; launching the EXE again re-opens Settings on the running copy.

---

## First run

1. Launch the app (installed shortcut or portable EXE).
2. The island appears centered at the top of the screen (if the master switch is on).
3. On a fresh install, the **Settings** window opens automatically.
4. **General → Turn on island** is the master switch; it applies instantly and animates the
   island in or out.
5. Close Settings — the app keeps running in the system tray (bottom-right, near the clock).

---

## Using the island

- **Hover** the pill: after a 150 ms dwell it opens the compact glance card.
  Disable in Settings → Animations → *Expand on hover*.
- **Click** the pill: it expands into the full dashboard. Click again (or press the collapse
  control) to close it.
- The status dot shows connectivity (green = online, red = offline).
- When media is playing, the waveform and track title animate in the pill.
- Notification banners slide in when other Windows apps notify you, if enabled.

### Tray icon (right-click)

- **Settings** — open the Settings window
- **Show / hide island** — same as the master switch
- **Restart island** — relaunch the app cleanly (`--restart` hand-off path)
- **Exit** — quit completely

---

## Settings reference

**General**
- Turn on island (master switch)
- Start with Windows; Start hidden
- Always on top; Hide in fullscreen
- Monitor; alignment (Center / Left / Right); horizontal offset; top offset

**Appearance**
- Surface theme (Graphite / AMOLED), accent color, show seconds, status dot
- Island scale, corner radius, surface opacity
- Compact width, hover height, expansion width/height, shadow intensity

**Animations**
- Animation speed and elasticity
- Expand on hover, spring effect, floating motion, reduced motion

**Modules**
- Media, clock & date, weather (city, °C/°F, refresh interval), notifications, battery,
  performance (CPU/RAM), focus timer (work/break minutes), volume overlay

**Privacy**
- Clipboard preview, clipboard monitoring (contents never persisted),
  notification previews, open data folder, reset defaults

**Reset defaults** is also available in the Settings footer.

---

## Uninstall

Either:

- **Windows Settings → Apps → Installed apps → VINSOR Island → Uninstall**, or
- run `%LocalAppData%\Programs\VinsorIsland\uninstall.cmd`.

The uninstaller stops the running app, removes the uninstall registry key, both shortcuts and
the install folder. Your settings in `%AppData%\VinsorIsland` are kept; delete that folder too
if you want a fully clean removal.

---

## Build from source

```powershell
git clone git@github.com:syed-muhammad-faiz/vinsor-island.git
cd vinsor-island
dotnet build VINSOR-ISLAND.sln -c Debug
dotnet run --project src\VinsorIsland.App\VinsorIsland.App.csproj
```

If `dotnet` is not on PATH but you keep a portable SDK in your user profile:

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
```

The built app lands at:

```
src\VinsorIsland.App\bin\Debug\net8.0-windows10.0.19041.0\VinsorIsland.exe
```

> The `Main` entry point lives in `Program.cs` (WPF `App` is started manually so the named
> mutex can be acquired before any window is created).

---

## Publish a self-contained EXE

The exact command used to produce `dist\VinsorIsland.exe`:

```powershell
dotnet publish src\VinsorIsland.App\VinsorIsland.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None -p:DebugSymbols=false `
  -o dist
```

Output: a single `dist\VinsorIsland.exe` (roughly 69 MB) that runs on any x64 Windows 10
2004+ machine without installing .NET.

---

## Build the setup EXE

The installer is a self-extracting IExpress package built from three payload files in
`installer\`:

- `VinsorIsland.exe` — copy of the published app (not committed; copy it in after publishing)
- `install.cmd` — copies the app to `%LocalAppData%\Programs\VinsorIsland`, creates shortcuts,
  writes the HKCU uninstall key and starts the app
- `uninstall.cmd` — the per-user uninstaller

Steps:

```powershell
# 1. Publish the app (see previous section), then copy it into the installer folder
Copy-Item dist\VinsorIsland.exe installer\VinsorIsland.exe -Force

# 2. Generate the IExpress SED file (ASCII + CRLF, absolute paths, no quotes)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-setup-sed.ps1

# 3. Compile the package silently
C:\Windows\System32\iexpress.exe /N /Q installer\vinsor_setup.sed
```

Result: `installer\VINSOR-Island-Setup.exe`.

IExpress is sensitive to the SED format: the file must be ASCII, use CRLF line endings and
contain **unquoted** absolute paths. `tools\make-setup-sed.ps1` writes it correctly for the
current checkout location.

---

## Project structure

```
VINSOR-ISLAND.sln
Directory.Build.props          shared build properties (version, company, nullable)
assets/
  icons/vinsor.ico             app + shortcut icon
  images/vinsor-icon.png       README artwork
installer/
  install.cmd                  per-user installer script
  uninstall.cmd                per-user uninstaller
src/
  VinsorIsland.App/            WPF host: Program, App, MainWindow, tray, settings window
  VinsorIsland.Core/           settings model, diagnostics, shared primitives
  VinsorIsland.UI/             XAML styles, island templates, converters, controls
  VinsorIsland.Services/       GSMTC media, volume, weather, notifications, clipboard,
                               focus timer, brightness, connectivity, system monitor
  VinsorIsland.Infrastructure/ startup, logging, low-level Win32 helpers
  VinsorIsland.Settings/       settings persistence and theme handling
tests/
  VinsorIsland.Tests/          test project placeholder
tools/
  make-setup-sed.ps1           generates the IExpress SED for this checkout
  background helpers (.ps1)    pixel/uptime probes used during development
```

---

## Architecture

### Window and state machine

`MainWindow` is a transparent, borderless, non-activating WPF window sized to the virtual
screen area of the selected monitor. The visible island is an element tree (`IslandShell`)
inside it:

- **State sizes** are declared per `IslandState` (Compact / Hover / Expanded) and applied to
  the shell's width/height/corner radius.
- **Morphs** run through `IslandMorph`, which drives width, height, radius, content opacity
  and a small pop-scale with a damped spring (`stiffness = 560 × speed²`,
  `damping ratio = 1 − 0.55 × bounce`). Large height changes (≥ 200 DIP) use a softer,
  distance-scaled profile so the dashboard unfolds rather than snaps.
- **Hover** is owned by a 25 ms pointer poll with a two-sample debounce and a 150 ms dwell,
  so crossing the top edge does not trigger an expansion.
- **Show / hide** animations are explicitly primed (opacity 0, scale 0.7 × 0.3, translate −6)
  before the window becomes visible, which prevents the "one opaque frame" flash that a
  layered window would otherwise present. Hiding is protected by a `_hideAnimating` guard so
  settings changes cannot cut the collapse animation short.
- **Floating bob** is a looping translate animation that is paused during show/hide, settled
  to zero on completion, and re-armed only when no animation remains on the transform.

### Single instance

`Program.Main` acquires a named mutex (`VinsorIsland.SingleInstance.7F3C2A`) before creating
the WPF application. A second launch connects to a named pipe
(`VinsorIsland.Commands.7F3C2A`) and sends `SHOW_SETTINGS`, then exits. The `--restart` path
retries mutex acquisition for up to 10 seconds so a restarted copy can take over from the
exiting one.

### Services

| Service | Implementation |
| --- | --- |
| Media | Windows GSMTC (`GlobalSystemMediaTransportControlsSessionManager`) |
| Notifications | `UserNotificationListener` (access requested on first use) |
| Volume | Core Audio / NAudio |
| Brightness | WMI brightness API, with Settings-page fallback |
| Wi-Fi / Bluetooth | Windows radio API, with Settings-page fallback |
| Weather | HTTP lookup for the configured city; cached; offline-safe |
| Clipboard | Win32 clipboard listener, in-memory only |
| Focus timer | In-process timer with work/break phases |
| System monitor | CPU usage counters and memory info |

### Rendering notes

- The window is layered (`AllowsTransparency`), doesn't steal focus and is always-on-top per
  settings; fullscreen detection hides the island automatically when requested.
- The halo shadow is a 30-ring vector composition (no blur effects), revealed ~360 ms after a
  morph arrives and dimmed while the island is resizing.
- Liquid glass is implemented with layered translucent backgrounds and is applied only to the
  island surface. Settings windows use the solid dark theme.

---

## Data, logs and privacy

| What | Where |
| --- | --- |
| Settings | `%AppData%\VinsorIsland\settings.json` |
| Logs | `%LocalAppData%\VinsorIsland\logs\app.log` |
| Installed app | `%LocalAppData%\Programs\VinsorIsland\` |

- No telemetry, analytics or account is used.
- Clipboard contents are never written to disk; monitoring and previews are opt-in/out
  switches in Settings → Privacy.
- Notification previews can be turned off; text is only shown from the live notification
  event.
- Delete `settings.json` while the app is closed for a completely fresh start
  (Settings → Privacy → *Open data folder* opens the folder).

---

## Troubleshooting

- **"You must install .NET" dialog** — you are probably running a build published with
  `--self-contained false`. Use the self-contained publish command above, or install the
  .NET 8 Desktop Runtime (x64).
- **Nothing appears** — check the tray icon, then Settings → General → **Turn on island**.
  Also confirm *Monitor* points at the display you are looking at.
- **Island hides during games or videos** — turn off *Hide in fullscreen* in General.
- **Media is not detected** — the player must publish media session info (Spotify, Chrome,
  Edge and Windows Media Player do).
- **Wi-Fi / Bluetooth buttons open Windows Settings** — Windows refused the direct radio
  toggle for this app; flip it in Settings once and the island state updates.
- **Notification banners don't show** — allow notification access when Windows asks, and
  enable notifications in Settings → Modules.
- **Second launch doesn't start a second island** — by design: it opens Settings on the
  running instance. If a crashed copy ever leaves the island missing, exit from the tray and
  start again (or use *Restart island*).
- **SmartScreen warning during install** — expected for unsigned software: More info → Run
  anyway.

---

## Known limitations

- Windows 10 2004+ / Windows 11, x64 only.
- The setup EXE is not code-signed, so SmartScreen shows a warning until you allow it.
- Wi-Fi/Bluetooth direct toggles depend on device drivers and Windows radio permissions.
- Screen brightness control is unavailable on some desktops (falls back to Windows Settings).
- The repository has no automated test suite yet (`tests/VinsorIsland.Tests` is a placeholder).
- Weather requires an internet connection; the chip is hidden when offline.

---

Copyright © 2026 VINSOR Labs. All rights reserved.
