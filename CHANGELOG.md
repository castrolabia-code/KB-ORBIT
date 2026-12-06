# Changelog

All notable changes to KB - ORBIT. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow SemVer.

## [0.1.0-alpha] — unreleased
### Added (third user request, 2026-12-06)
- Animated (video) background per space: wallpaper drop-down → "Animated video…" or right-click a space tab.
  Muted loop; pauses while ORBIT is minimized, during fullscreen apps and in ECO / reduced motion.
- Power button in the spaces bar: close, restart or minimize ORBIT.

### Added (second user request, 2026-12-06)
- ORBIT Music: minimalist player with playlist (files, folders, drag & drop, M3U open/save, search, reorder),
  shuffle and repeat (off/all/one), seek, volume, balance, 10-band equalizer with preamp and presets, spectrum
  visualizer with peak caps, keyboard media keys, mini mode, always-on-top, minimize to tray while playing.
- Personal panel backgrounds: any image or a looping, muted video per panel, with a darkening level. Video
  pauses while hidden, in Ghost Mode, during fullscreen apps and when effects are off.
- Browser button in the spaces bar: opens the default browser; right-click for a private window or a web address.

### Added (redesign after first user test, 2026-12-06)
- Five neon themes (Neon Pulse — new default —, Synthwave, Cyber Grid, Aurora, Nebula) with a second accent
  colour, neon rims, gradient accents and glows; seven new procedural futuristic wallpapers (original, generated
  by `scripts/assets/build_wallpapers_neon.py`).
- Wallpaper picker drop-down in the spaces bar (thumbnails, previous/next, custom file, theme default) and
  Command actions to cycle wallpapers.
- Minimize ORBIT to the notification area (bar button, tray menu, Command action); click the tray icon to restore.
- Quick add inside every panel: type a name, pick an app/folder/file, it is added to that panel.
- Drop-down space tabs listing each space's panels; animated context menus and drop-downs; panel hover lift with
  neon rim glow; per-panel colour washes; coloured Studio section banners.
- Core library: configuration model with schema version and migrations, atomic saves with backup and
  quarantine of corrupt files, Time Capsule (versioned snapshots, validated import), fuzzy search index,
  magnetic layout engine, launch security policy, safe import (zip-slip guard, size limits, WAV validation),
  theme validation with WCAG contrast checks, adaptive performance governor with hysteresis.
- Six factory themes, six original wallpapers, original logo/isotype/icons, 75 synthesised interface sounds.
- WPF application: per-monitor desktop layer, ORBIT Spaces, panels, dock, widgets, ORBIT Command,
  ORBIT Studio (16 sections, live preview, undo/redo, cancel), first-run wizard, component gallery,
  tray icon, global hotkeys with emergency exit, Ghost Mode, Studio Silence, ORBIT Launch groups,
  Smart Organize, crash detection with safe mode, Spanish and English UI.
- `--snapshot` mode for CI visual QA; GitHub Actions CI; Inno Setup per-user installer; portable ZIP; SHA-256 sums.
