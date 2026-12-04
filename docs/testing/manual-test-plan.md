# Manual test plan (physical hardware)

Mark each case: **Aprobada / Fallida / Bloqueada / No ejecutada / Requiere hardware físico**.
Record OS build, display setup and version.

## Install / uninstall
1. Install with the setup on a clean user (no admin prompt expected); SmartScreen warning documented.
2. Optional tasks: desktop icon, start with Windows → check `HKCU\…\Run\KB-ORBIT`.
3. Upgrade over a running instance (installer must close it).
4. Uninstall: Run value removed; data kept unless the user answers Yes; no files left in the install folder.
5. Portable ZIP: data stays in `OrbitData\`; nothing written to `%LOCALAPPDATA%\CastroLabs`.

## First run and core
6. Wizard: every step, language switch, Skip, desktop import creates panels with references only.
7. Spaces: create, rename, reorder, duplicate, hide, delete + undo, per-space theme/wallpaper/performance.
8. Panels: create, drag with magnets (Alt bypass), resize, collapse, lock, sort, colour, opacity, move to space, delete + undo.
9. Items: drop from Explorer (reference, file unchanged), open, reveal, rename, custom icon, add to dock, remove + undo, missing-target badge.
10. Dock: positions, alignment, auto-hide, drop items, launch groups.
11. Command: Ctrl+Alt+Space, fuzzy search (accents, typos), Enter/Ctrl+Enter/Esc, spaces/settings/actions.
12. Widgets: clock 12/24, analog, calendar events, system monitor values vs Task Manager, notes persistence, recent list.

## Windows integration
13. Alt+Tab never lists desktop/dock. 14. Win+D and "Show desktop" button. 15. Fullscreen game and video (dock hidden, no sounds).
16. Restart Explorer (`taskkill /f /im explorer.exe` then `explorer`). 17. Sleep/resume. 18. Lock/unlock.
19. Second monitor plug/unplug, different DPI per monitor, DPI change while running. 20. Taskbar on every edge and auto-hidden.
21. Hotkey conflicts with another app. 22. Emergency exit Ctrl+Alt+Shift+F12 in every state (Ghost, Studio open, dialog open).
23. Kill the process from Task Manager → next start offers safe mode.

## Studio Silence (requires a DAW)
24. With Reason / Reaper / Ableton / FL Studio open: ORBIT sounds off, effects minimal; no audio dropouts in a
    64-sample ASIO buffer project during 10 min of ORBIT use; ORBIT never changes DAW priority.

## Accessibility
25. Full keyboard navigation of Studio, Command, dialogs, wizard. 26. Narrator reads names of buttons and tiles.
27. Text scale 160 % without clipping. 28. Reduced motion removes slides and fades. 29. High-contrast mode warning.

## Performance
30. Follow docs/performance/method.md for every mode.

## Sound
31. Human listening review of the 5 collections at low and high system volume (clicks, harshness, loudness balance).
