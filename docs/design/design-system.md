# Design system — ORBIT

## Principles
Calm surfaces, precise edges, light that suggests material (titanium, glass, carbon) without imitating
any other product. Information first: decoration never lowers contrast below WCAG AA.

## Tokens
Every theme (`assets/themes/*.json`) defines 18 colour tokens — `Background`, `BackgroundAlt`, `Surface`,
`SurfaceRaised`, `SurfaceSunken`, `Border`, `BorderStrong`, `Highlight`, `TextPrimary`, `TextSecondary`,
`TextDisabled`, `Accent`, `AccentStrong`, `AccentText`, `Success`, `Warning`, `Error`, `Shadow` — and material
values (`gloss`, `metal`, `glass`). `ThemeManager` derives the rest: `SurfaceMaterial`, `SurfaceSheen`,
`RimLight`, `ShadowPlate`, `DockMaterial`, `TabStrip`, `Hover`, `Pressed`, `Selected`, `AccentSoft`, `AccentGlow`,
`Scrim`, `Field`, `Track`, radii, icon sizes, font sizes and the three elevation effects.

Contrast rules enforced by `ThemeValidator` and unit tests: TextPrimary ≥ 7:1 and TextSecondary ≥ 4.5:1 on
Surface and SurfaceRaised (at the configured opacity, composited over Background), AccentText ≥ 4.5:1 on Accent,
Accent ≥ 3:1 on Surface. Studio shows a warning when the user's opacity or accent breaks them.

## Type
Segoe UI Variable (system). Scale: Display 30, Title 20, Subtitle 15 semibold, Body 13.5, Caption 12, Overline 11
tracked. All sizes multiply by the user's text scale. Icons: Segoe Fluent Icons with MDL2 fallback.

## Motion
100–300 ms, one-shot. Easings: *Damped* (cubic out) for settles, *Pneumatic* (exponential out) for panels and
tabs, *Symmetric* (sine in-out) for fades. Reduced motion or ECO sets durations to zero.

## Components
See the executable gallery (`ORBIT menu › Component gallery`, or `--snapshot` output `*-gallery.png`):
typography, colour tokens, buttons (accent, default, ghost, danger, disabled, icon), inputs (text, combo,
slider, switch, segmented), space tabs, panel with live tiles, chips, list, inset, elevation.

## Visual QA
Every CI run renders desktop, dock, Studio, Command and gallery for the six themes, every Studio section, every
wizard step, the left-tab layout and the English UI (`snapshots` artifact). Review checklist: alignment on the 4 px
grid, no clipped text, focus visibility, contrast, consistent radii, no overlapping panels on first run.
