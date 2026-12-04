# KB - ORBIT — User guide

*Your universe. Your workspace.* · Castro Labs

## Installing
1. Run `KB-ORBIT-<version>-win-x64-setup.exe`. No administrator rights are needed: it installs for your user only.
2. If **"Windows protected your PC"** appears, it is because the build is not digitally signed yet.
   Check the SHA-256 hash (see `docs/security/smartscreen.md`) and choose **More info → Run anyway**.
3. **Portable**: unzip anywhere and run `KB-ORBIT.exe`. Data is stored in `OrbitData\`.

## First start
The wizard lets you pick language, theme, performance mode, sounds, tab and dock position, and optionally create
panels from your current desktop. **Your files never move**: ORBIT only stores references.

## Concepts
- **ORBIT Spaces**: tabs such as Home, Work or Music studio. Each has its own panels and can have its own theme,
  wallpaper, dock and performance mode. Right-click a tab to manage it.
- **Panels**: groups of shortcuts. Drag files or folders from Explorer. Drag a panel by its header (it snaps
  magnetically; hold **Alt** to move freely) and resize it from the corner.
- **Dock**: quick access and launch groups. Drag items onto it.
- **Widgets**: the handle on the right edge or `Ctrl+Alt+W`.
- **ORBIT Command** (`Ctrl+Alt+Space`): search apps, folders, recent documents, spaces, settings and actions.
  Enter opens, Ctrl+Enter reveals in Explorer.
- **ORBIT Studio** (`Ctrl+Alt+O`): every setting with live preview. *Undo/Redo*, *Cancel* (returns to the state
  when Studio opened) and *Apply*.

## Features
- **Ghost Mode** (`Ctrl+Alt+G` or double-click the background): hides the interface, leaving the wallpaper.
  To exit: the same shortcut, the "Exit Ghost Mode" button, double-click or the tray icon.
- **Studio Silence**: when Reason, Reaper, Ableton, Cubase, Studio One, FL Studio or Audacity is open, ORBIT goes
  silent and minimises its effects. It never touches ASIO, drivers or priorities. Editable list in Studio.
- **Time Capsule**: snapshots of your whole setup. One automatic capsule per day (10 kept).
- **Smart Organize**: proposes panels by category from your desktop.
- **ORBIT Launch**: groups that open several apps and folders in order.
- **Performance**: ECO, BALANCED or PREMIUM, plus optional adaptive mode.

## Emergency exits
- **Ctrl+Alt+Shift+F12** closes ORBIT immediately.
- Tray icon → *Exit* or *Restart in safe mode*.
- Start menu → **KB - ORBIT (safe mode)**.
- After an unexpected exit, the next start offers safe mode.
- `KB-ORBIT.exe --reset` sets the current configuration aside (it is not deleted) and starts fresh.

## Privacy
Everything is local. No telemetry, no accounts, no network connections of its own. Data lives in
`%LOCALAPPDATA%\CastroLabs\KB-ORBIT`.

## Uninstalling
Windows Settings → Apps → KB - ORBIT → Uninstall. Autostart is removed; the uninstaller asks whether to delete your data too.
