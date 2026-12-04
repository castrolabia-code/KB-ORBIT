# ORBIT Sound Engine — sound guide

15 events × 5 collections, all synthesised by `scripts/assets/build_sounds.py` (no samples, no third-party material).
48 kHz, 16-bit mono WAV, 40–450 ms, peak −14 dBFS by default (hover −20, confirm −12, error −11, startup −9),
5 ms fade-in and fade-out to avoid clicks. Objective analysis per file: `docs/design/sound-analysis.json`.

| Collection | Character |
|---|---|
| Hybrid (default) | Soft magnetic clicks with a short pneumatic tail |
| Pneumatic | Filtered air bursts and valve releases |
| Spaceship | Short cabin chirps and sweeps |
| Magnetic | Dry, tight clicks with metallic resonance |
| Digital | Clean sine/triangle tones |

Engine rules: master volume × per-event volume baked into the buffer; one voice; hover rate-limited (140 ms)
and never interrupts other sounds; all sounds off with Studio Silence, Ghost fullscreen and mute.

**Human listening review: not yet done.** It must be performed on speakers and headphones before release.
