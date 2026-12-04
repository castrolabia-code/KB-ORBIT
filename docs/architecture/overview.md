# Architecture — KB - ORBIT

## Layers
```
Orbit.App (WPF, KB-ORBIT.exe)  ── views, composition root (OrbitHost), lifecycle (App), snapshot renderer
   │
   ├── Orbit.UI       design system: Tokens.xaml, Controls.xaml, ThemeManager, Motion, Glyphs
   ├── Orbit.Windows  Win32 integration through documented APIs only
   ├── Orbit.Audio    ORBIT Sound Engine (PlaySound, in-memory WAV)
   └── Orbit.Core     cross-platform (net10.0): models, persistence, Time Capsule, search, layout,
                      launch policy, safe import, theme validation, adaptive governor, localisation
```
`Orbit.Core` has no Windows dependency, so the bulk of the logic is unit-tested on Linux and Windows CI.

## Runtime model
- **One desktop window per monitor**: borderless, tool window (no Alt+Tab, no taskbar button), covers the
  monitor work area, pinned to the bottom of the z-order (`WM_WINDOWPOSCHANGING` → `HWND_BOTTOM`) and
  never minimised by the user. It draws the wallpaper, panels, tabs and widgets. The real Windows desktop
  and its icons stay untouched underneath.
- **Dock**: a separate topmost, non-activating tool window inside the primary work area. It hides itself
  while a fullscreen application is in front (`ABN_FULLSCREENAPP`).
- **Command, Studio, dialogs**: ordinary top-level windows.
- **OrbitHost** owns the configuration and services and raises change events; views subscribe and re-render.
  Edits mark the configuration dirty and a 700 ms debounced **atomic save** follows.
- **Theme application**: `ThemeManager` writes colours, brushes and derived material tokens into
  `Application.Resources`; every view uses `DynamicResource`/`SetResourceReference`, so a theme change is
  a resource swap with no view rebuild.
- **Effects** are resolved once per change by `EffectProfile` (mode × appearance × Studio Silence) and
  are static: the frosted glass is a pre-blurred, down-sampled copy of the wallpaper sampled through an
  `ImageBrush` viewbox per panel. Nothing animates continuously; animations are 100–300 ms one-shots.

## Architecture decisions (ADR summary)
| # | Decision | Reason | Consequence |
|---|---|---|---|
| 1 | .NET 10 + WPF | Native Windows UI, hardware-accelerated composition, mature accessibility (UI Automation), no browser engine | Windows-only UI; Electron/Unity/Unreal excluded by requirement |
| 2 | Views built in C# with styles in XAML | Most views are data-driven and dynamic; one design system in `Controls.xaml` | Less designer tooling; consistent styling |
| 3 | No DI container | Small composition root (`OrbitHost`) is easier to audit and starts faster | Manual wiring in one place |
| 4 | Overlay window instead of shell replacement | Requirement: never modify or inject into Explorer | Desktop icons remain beneath; Win+D behaviour must be verified on hardware |
| 5 | `PlaySound` with in-memory buffers | Zero dependencies, low latency, no audio-device ownership, never interferes with ASIO | One voice at a time; gain baked into buffers |
| 6 | Self-contained publish | Users need no separate .NET install | Larger download (~70 MB zip); WPF cannot be trimmed |
| 7 | JSON configuration with schema version | Human-readable, diffable, migratable, easy to validate | Must sanitise on load (done by `ConfigValidator`) |
| 8 | CI snapshot mode | WPF cannot run on Linux; real renders on Windows runners give visual QA and a runtime smoke test | Snapshots are offscreen renders, not full interaction tests |

## Data
`%LOCALAPPDATA%\CastroLabs\KB-ORBIT\` (or `OrbitData\` next to the exe if `portable.flag` exists):
`orbit.config.json` (+ `.bak`), `capsules\*.orbitcapsule`, `themes\` (user themes), `sounds\` (imported WAVs),
`logs\orbit.log`, `session.lock` (crash detection).

## Licensing readiness
Features are plain code paths with no edition checks today. A future perpetual-license edition would add a
local, offline license file validated by signature in `Orbit.Core`; no DRM or online activation is planned.
