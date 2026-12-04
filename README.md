<p align="center"><img src="assets/branding/orbit-isotype-256.png" width="112" alt="KB - ORBIT"></p>

<h1 align="center">KB - ORBIT</h1>
<p align="center"><b>Your universe. Your workspace.</b> · <i>Tu universo. Tu espacio de trabajo.</i><br>Desktop Experience by <b>Castro Labs</b></p>

---

**KB - ORBIT** is a desktop personalisation and organisation layer for **Windows 10 and 11 (x64)**.
It adds workspaces (ORBIT Spaces), panels of shortcuts, a dock, widgets, a launcher (ORBIT Command)
and a visual editor (ORBIT Studio) on top of the normal Windows desktop, without replacing or
modifying the Windows shell.

> **Status: 0.1.0-alpha.** It compiles, its unit tests pass and CI renders every view on a Windows runner.
> It has **not yet been tested on physical hardware**. See [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md).

## Highlights
- **ORBIT Spaces**: tabs for Home, Work, Music studio, Development… each with its own panels, theme, wallpaper, dock and performance mode.
- **Panels**: frosted, magnetic, lockable groups of references to apps, folders, files and links. ORBIT never moves your files.
- **Dock**, **widgets** (clock, calendar, real system monitor, notes, recent), **ORBIT Command** (fuzzy search for apps, folders, settings and actions).
- **ORBIT Studio** with live preview, undo/redo, cancel, contrast checks, theme import/export.
- **Six themes**: Orbital Titanium, Arctic, Carbon, Deep Space, Industrial, Absolute Minimal.
- **ORBIT Sound Engine**: 15 events × 5 original collections; volume, rate limiting, custom WAV import.
- **Studio Silence**: detects Reason, Reaper, Ableton, Cubase, Studio One, FL Studio, Audacity… and reduces ORBIT to a minimum. It never touches ASIO, drivers or priorities.
- **Time Capsule**, **Smart Organize**, **ORBIT Launch groups**, **Ghost Mode**, **multi-monitor**, **ECO / BALANCED / PREMIUM** with adaptive mode.
- **Local only**: no telemetry, no account, no network connections of its own.

## Safety by design
No injection into `explorer.exe`, no shell replacement, no drivers or services, no admin rights.
Documented Win32 APIs only. Always reachable exits: tray icon, **Ctrl+Alt+Shift+F12**, safe mode
(`KB-ORBIT.exe --safe-mode`), and automatic safe-mode offer after a crash. Details: [docs/security](docs/security).

## Download
CI produces, per build: `KB-ORBIT-<version>-win-x64-setup.exe` (per-user installer), a portable ZIP and `SHA256SUMS.txt`.
The builds are **not code-signed** yet, so Windows SmartScreen may warn: see [docs/security/smartscreen.md](docs/security/smartscreen.md).

## Build from source
Requirements: .NET SDK 10.0.1xx. The core library and tests build on any OS; the app requires Windows to run.
```bash
dotnet build KB-ORBIT.sln -c Release
```
```bash
dotnet test tests/Orbit.UnitTests
```
```bash
dotnet publish src/Orbit.App/Orbit.App.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish
```

## Repository layout
| Path | Contents |
|---|---|
| `src/Orbit.Core` | Models, persistence, Time Capsule, search, layout, security policy, themes (cross-platform) |
| `src/Orbit.Windows` | Win32 integration: hotkeys, monitors, fullscreen, launcher, icons, metrics |
| `src/Orbit.Audio` | ORBIT Sound Engine |
| `src/Orbit.UI` | Design system: tokens, control styles, theme manager, motion |
| `src/Orbit.App` | The WPF application (`KB-ORBIT.exe`) |
| `tests/` | Unit tests |
| `assets/` | Branding, icons, wallpapers, sounds, themes, i18n (all original) |
| `scripts/` | Asset generators, i18n builder, CI scripts |
| `installer/` | Inno Setup script and artwork |
| `docs/` | Architecture, design, security, performance, testing, user guide, commercial |

## Español
KB - ORBIT es una capa de personalización y organización del escritorio para Windows 10/11 x64.
Añade espacios de trabajo, paneles, dock, widgets, un lanzador y un editor visual sobre el escritorio
de Windows, sin modificarlo. Todo es local y sin telemetría. Guía de usuario: [docs/user-guide/es.md](docs/user-guide/es.md).

---
DESIGNED BY CASTRO LABS · © Castro Labs · [LICENSE](LICENSE)
