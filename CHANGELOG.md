# Changelog

All notable changes to KB - ORBIT. Format: [Keep a Changelog](https://keepachangelog.com/); versions follow SemVer.

## [0.1.0-alpha] — unreleased
### Added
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
