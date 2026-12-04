# Performance targets and measurement method

**No performance figures in this repository are measurements unless a dated result table below says so.**
Targets come from the product specification; they must be verified on physical hardware.

## Targets
| Mode | Working set (idle, 1 monitor, default config) | Idle CPU | Start-up to interactive desktop |
|---|---|---|---|
| ECO | 60–100 MB | ≈ 0–0.5 % | 2–4 s |
| BALANCED | 80–150 MB | ≈ 0–0.5 % | 2–4 s |
| PREMIUM | 100–180 MB | ≈ 0–0.5 % | 2–4 s |

## Design measures already in the code
- No continuous animations or timers while idle: clock and system-monitor timers run only while the widget
  sidebar is open; Studio Silence polls every 4 s only when enabled; the adaptive governor samples every 10 s only
  when enabled; the save timer only runs after an edit.
- Frosted glass is pre-computed once per wallpaper/monitor at reduced resolution.
- Icons are loaded lazily and cached per path; wallpapers are decoded at monitor resolution.
- Workstation, non-concurrent GC with conserve-memory mode; a working-set trim 8 s after start-up and every 10 min.
- Search index is built on a background thread with bounded scans.

## How to measure (repeatable)
1. Clean Windows 10 22H2 and Windows 11 23H2+ machines (or VMs with GPU acceleration noted), 1080p and 4K.
2. Install the release build. Reboot. Wait 2 min after logon for the system to settle.
3. Start-up: `Measure-Command { Start-Process KB-ORBIT.exe; ... }` is not enough; use Windows Performance Recorder
   or note the log line `started` timestamp minus process start time (`Get-Process KB-ORBIT | select StartTime`).
4. Memory: after 5 min idle, record `WorkingSet64` and `PrivateMemorySize64` every 10 s for 10 min
   (`Get-Process KB-ORBIT`), report median and max for each mode.
5. CPU: `typeperf "\Process(KB-ORBIT)\% Processor Time" -si 1 -sc 600` while idle; divide by logical cores; report mean.
6. Repeat with 8 spaces × 4 panels × 12 items, with 2 monitors, and with Studio Silence active.
7. Record results with date, hardware, OS build and version in the table below.

## Results
| Date | Hardware / OS | Version | Mode | WS median | CPU mean | Start-up |
|---|---|---|---|---|---|---|
| — | No measurements on physical hardware yet | — | — | — | — | — |

The CI snapshot run reports the process working set after rendering every view for every theme; that number is
**not** representative of idle use and is not reported as such.
