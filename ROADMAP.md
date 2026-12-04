# Roadmap — KB - ORBIT

| Phase | Scope | State |
|---|---|---|
| 0 | Repository, architecture, core library, tests, CI | Done (CI being verified) |
| 1 | Brand identity, wallpapers, sound collections | Done (human listening review pending) |
| 2 | Design system, component gallery, visual QA pipeline | Done in code; visual review from CI snapshots |
| 3 | Desktop layer, spaces, panels, dock, widgets, Command | Implemented; needs physical-hardware testing |
| 4 | ORBIT Studio, Time Capsule, Smart Organize, Launch groups | Implemented; needs physical-hardware testing |
| 5 | Studio Silence, adaptive performance, multi-monitor, Ghost Mode | Implemented; needs DAW and multi-monitor testing |
| 6 | Installer, portable build, hashes | Implemented in CI; install/uninstall test on clean VMs pending |
| 7 | Performance and accessibility measurement | Method written; measurements pending on hardware |
| 8 | Commercial material, release candidate | Drafts written |

## Next
- Physical-hardware test campaign (see docs/testing/manual-test-plan.md).
- Code-signing certificate (paid: requires Castro Labs authorisation).
- Running-app indicators in the dock; per-monitor dock.
- Weather and media widgets (need an external weather service and the Windows media session API).
- GPU load metric (needs PDH/D3DKMT investigation; currently shown as N/A).
- Windows Search integration for documents (currently: Start Menu + Windows Recent).
- More languages (only a new `assets/i18n/<lang>.json` is needed).
- Architecture is ready for a future perpetual-license Pro edition (no DRM, no subscription).
