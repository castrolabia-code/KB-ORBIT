# Windows integration and security audit

## APIs used (all documented)
| Purpose | API |
|---|---|
| Global hotkeys | `RegisterHotKey` / `UnregisterHotKey` on a message-only window (no keyboard hooks) |
| Desktop layer behaviour | `GetWindowLong`/`SetWindowLong` (`WS_EX_TOOLWINDOW`, `WS_EX_NOACTIVATE`), `SetWindowPos`, `WM_WINDOWPOSCHANGING`, `WM_SYSCOMMAND` |
| Fullscreen detection | `SHAppBarMessage(ABM_NEW)` notifications (`ABN_FULLSCREENAPP`), `SHQueryUserNotificationState`. The app bar never reserves screen space (no `ABM_SETPOS`). |
| Monitors and DPI | `EnumDisplayMonitors`, `GetMonitorInfo`, `GetDpiForMonitor`, `WM_DPICHANGED`; Per-Monitor V2 manifest |
| Icons | `SHGetFileInfo`, `SHGetImageList` (extra-large/jumbo), `ImageList_GetIcon`, `DestroyIcon` |
| Launching | `ShellExecute` through `Process.Start(UseShellExecute=true)`; `explorer.exe /select,` for reveal |
| Metrics | `GetSystemTimes`, `GlobalMemoryStatusEx`, `GetSystemPowerStatus`, `DriveInfo`, `NetworkInterface` |
| Sounds | `PlaySound(SND_MEMORY | SND_ASYNC)` |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value `KB-ORBIT` |
| Memory | `SetProcessWorkingSetSize(-1,-1)` after start-up (trim) |

## What KB - ORBIT never does
Inject code or DLLs; hook other processes; modify Explorer, the taskbar or the registry outside its own Run value;
install services, drivers or scheduled tasks; change process priorities, power plans or audio drivers; request
administrator rights; move, rename or delete user files; open network connections of its own.

## Scenarios and expected behaviour
| Scenario | Design | Verified |
|---|---|---|
| Alt+Tab | Desktop and dock are tool windows: not listed | Requires physical hardware |
| Win+D / Show desktop | Desktop layer is bottom-most and not minimisable; behaviour with Explorer's "show desktop" must be observed | Requires physical hardware |
| Fullscreen game/video | Dock hides, sounds muted, effects reduced via `ABN_FULLSCREENAPP` | Requires physical hardware |
| Explorer restart | ORBIT does not depend on Explorer windows; app-bar registration is renewed when the app restarts | Requires physical hardware |
| Monitor added/removed, DPI change | `DisplaySettingsChanged` → re-enumerate, rebuild or re-place windows; panel positions are clamped only for display | Requires physical hardware |
| Sleep/resume, session lock | Re-place windows on resume; save on lock | Requires physical hardware |
| Crash | `session.lock` remains → next start offers safe mode; unhandled UI exceptions are logged and recovered | Logic reviewed; requires runtime test |
| Hotkey already taken | Registration failure is reported in Studio › Hotkeys; never forced | Requires physical hardware |

## Exits that always work
Tray icon menu (Exit, safe-mode restart), **Ctrl+Alt+Shift+F12** (registered first), Ghost Mode restore button,
double-click, tray left-click, and `KB-ORBIT.exe --safe-mode` / `--reset` from the Start Menu shortcut or a terminal.
