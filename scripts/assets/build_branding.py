"""Generates the KB - ORBIT brand assets (SVG masters -> PNG + ICO).

Reproducible: run `python scripts/assets/build_branding.py` from the repo root.
Requires: cairosvg, Pillow. All artwork is original and authored in this file.
"""
from pathlib import Path
import io
import cairosvg
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "assets" / "branding"
ICONS = ROOT / "assets" / "icons"
OUT.mkdir(parents=True, exist_ok=True)
ICONS.mkdir(parents=True, exist_ok=True)

TITANIUM, GRAPHITE, CELESTE, STEEL, ICE, SPACE = "#A9B6C3", "#202832", "#79C9F2", "#596B7B", "#EAF2F7", "#101820"


def isotype(size=512, variant="color", plate=True):
    """The ORBIT mark: a satin titanium plate, a tilted elliptical orbit ring and a luminous core.

    The ring passes *behind* the core on the upper arc and *in front* on the lower arc,
    which gives the mark its three-dimensional reading at every size.
    """
    if variant == "mono-dark":
        ring_a, ring_b, core_a, core_b, glow, plate_a, plate_b, edge = (SPACE,) * 2 + (SPACE,) * 2 + ("none", "none", "none", "none")
    elif variant == "mono-light":
        ring_a, ring_b, core_a, core_b, glow, plate_a, plate_b, edge = (ICE,) * 2 + (ICE,) * 2 + ("none", "none", "none", "none")
    else:
        ring_a, ring_b, core_a, core_b, glow = "#F4F8FB", "#7E8E9E", "#D9F2FF", CELESTE, CELESTE
        plate_a, plate_b, edge = "#2C3744", "#121921", "#4A5866"
    mono = variant.startswith("mono")
    plate_svg = "" if (not plate or mono) else f"""
      <rect x="16" y="16" width="480" height="480" rx="112" fill="url(#plate)"/>
      <rect x="16" y="16" width="480" height="480" rx="112" fill="url(#sheen)"/>
      <rect x="17.5" y="17.5" width="477" height="477" rx="110.5" fill="none" stroke="url(#rim)" stroke-width="3"/>"""
    glow_svg = "" if mono else f"""<circle cx="256" cy="256" r="120" fill="url(#glow)"/>"""
    core_hl = "" if mono else """<ellipse cx="236" cy="230" rx="26" ry="18" fill="#FFFFFF" opacity="0.55"/>"""
    ring_stroke_back = "url(#ringBack)" if not mono else ring_a
    ring_stroke_front = "url(#ringFront)" if not mono else ring_a
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 512 512">
  <defs>
    <linearGradient id="plate" x1="0" y1="0" x2="0.35" y2="1">
      <stop offset="0" stop-color="{plate_a}"/><stop offset="1" stop-color="{plate_b}"/>
    </linearGradient>
    <linearGradient id="sheen" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#FFFFFF" stop-opacity="0.10"/>
      <stop offset="0.45" stop-color="#FFFFFF" stop-opacity="0.02"/>
      <stop offset="1" stop-color="#000000" stop-opacity="0.10"/>
    </linearGradient>
    <linearGradient id="rim" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#C9D4DE" stop-opacity="0.7"/>
      <stop offset="0.5" stop-color="{edge}" stop-opacity="0.4"/>
      <stop offset="1" stop-color="#000000" stop-opacity="0.5"/>
    </linearGradient>
    <linearGradient id="ringFront" x1="0" y1="0" x2="1" y2="0.3">
      <stop offset="0" stop-color="{ring_b}"/><stop offset="0.5" stop-color="{ring_a}"/><stop offset="1" stop-color="{ring_b}"/>
    </linearGradient>
    <linearGradient id="ringBack" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="{ring_b}" stop-opacity="0.55"/><stop offset="0.5" stop-color="{ring_b}" stop-opacity="0.9"/><stop offset="1" stop-color="{ring_b}" stop-opacity="0.55"/>
    </linearGradient>
    <radialGradient id="core" cx="0.4" cy="0.36" r="0.7">
      <stop offset="0" stop-color="{core_a}"/><stop offset="0.55" stop-color="{core_b}"/><stop offset="1" stop-color="#2D7FAE"/>
    </radialGradient>
    <radialGradient id="glow" cx="0.5" cy="0.5" r="0.5">
      <stop offset="0" stop-color="{glow}" stop-opacity="0.38"/><stop offset="1" stop-color="{glow}" stop-opacity="0"/>
    </radialGradient>
    <clipPath id="upper"><rect x="0" y="0" width="512" height="256"/></clipPath>
    <clipPath id="lower"><rect x="0" y="256" width="512" height="256"/></clipPath>
  </defs>
  {plate_svg}
  {glow_svg}
  <g transform="rotate(-24 256 256)">
    <ellipse cx="256" cy="256" rx="176" ry="62" fill="none" stroke="{ring_stroke_back}" stroke-width="16" clip-path="url(#upper)"/>
  </g>
  <circle cx="256" cy="256" r="70" fill="{'url(#core)' if not mono else core_a}"/>
  {core_hl}
  <g transform="rotate(-24 256 256)">
    <ellipse cx="256" cy="256" rx="176" ry="62" fill="none" stroke="{ring_stroke_front}" stroke-width="18" clip-path="url(#lower)"/>
  </g>
  <circle cx="398.5" cy="169.3" r="13" fill="{ring_a if mono else ICE}"/>
</svg>"""


def wordmark(dark_bg=True, width=1600, height=440):
    fg = ICE if dark_bg else SPACE
    sub = TITANIUM if dark_bg else STEEL
    bg = f'<rect width="{width}" height="{height}" fill="{SPACE}"/>' if dark_bg else f'<rect width="{width}" height="{height}" fill="{ICE}"/>'
    mark = isotype(320, "color" if dark_bg else "color").split("\n", 1)[1].rsplit("</svg>", 1)[0]
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
  {bg}
  <svg x="60" y="60" width="320" height="320" viewBox="0 0 512 512">{mark}</svg>
  <text x="430" y="238" font-family="Segoe UI, Inter, Helvetica, Arial, sans-serif" font-size="156" font-weight="600" letter-spacing="18" fill="{fg}">KB<tspan fill="{CELESTE}" dx="10">·</tspan><tspan dx="10">ORBIT</tspan></text>
  <text x="436" y="312" font-family="Segoe UI, Inter, Helvetica, Arial, sans-serif" font-size="40" font-weight="400" letter-spacing="9" fill="{sub}">DESKTOP EXPERIENCE  ·  CASTRO LABS</text>
  <text x="436" y="364" font-family="Segoe UI, Inter, Helvetica, Arial, sans-serif" font-size="30" font-weight="300" letter-spacing="3" fill="{sub}" opacity="0.8">Your universe. Your workspace.</text>
</svg>"""


def save_svg(name, svg):
    (OUT / name).write_text(svg, encoding="utf-8")


def png(svg, w, h=None):
    data = cairosvg.svg2png(bytestring=svg.encode(), output_width=w, output_height=h or w)
    return Image.open(io.BytesIO(data)).convert("RGBA")


def tray_icon(size):
    # Tray icons are tiny: no plate, thicker ring, flat core for legibility on both taskbar colours.
    svg = f"""<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">
  <g transform="rotate(-24 32 32)"><ellipse cx="32" cy="32" rx="27" ry="10" fill="none" stroke="{TITANIUM}" stroke-width="4.2" stroke-opacity="0.75"/></g>
  <circle cx="32" cy="32" r="11.5" fill="{CELESTE}"/>
  <g transform="rotate(-24 32 32)"><path d="M5 32 A27 10 0 0 0 59 32" fill="none" stroke="{ICE}" stroke-width="4.6"/></g>
</svg>"""
    return svg


def main():
    variants = {
        "orbit-isotype.svg": isotype(512, "color"),
        "orbit-isotype-noplate.svg": isotype(512, "color", plate=False),
        "orbit-isotype-mono-dark.svg": isotype(512, "mono-dark"),
        "orbit-isotype-mono-light.svg": isotype(512, "mono-light"),
        "orbit-logo-dark.svg": wordmark(True),
        "orbit-logo-light.svg": wordmark(False),
        "orbit-tray.svg": tray_icon(64),
    }
    for name, svg in variants.items():
        save_svg(name, svg)

    for size in (1024, 512, 256):
        png(variants["orbit-isotype.svg"], size).save(OUT / f"orbit-isotype-{size}.png")
    png(variants["orbit-isotype-noplate.svg"], 512).save(OUT / "orbit-isotype-noplate-512.png")
    png(variants["orbit-isotype-mono-dark.svg"], 512).save(OUT / "orbit-isotype-mono-dark-512.png")
    png(variants["orbit-isotype-mono-light.svg"], 512).save(OUT / "orbit-isotype-mono-light-512.png")
    png(variants["orbit-logo-dark.svg"], 3200, 880).save(OUT / "orbit-logo-dark.png")
    png(variants["orbit-logo-light.svg"], 3200, 880).save(OUT / "orbit-logo-light.png")

    # Multi-resolution Windows icons. Each size is rendered natively from vector (no downscaling blur).
    app_sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    app_imgs = [png(variants["orbit-isotype.svg"] if s >= 32 else variants["orbit-isotype-noplate.svg"], s) for s in app_sizes]
    app_imgs[-1].save(ICONS / "orbit.ico", format="ICO", sizes=[(s, s) for s in app_sizes], append_images=app_imgs[:-1])
    tray_sizes = [16, 20, 24, 32, 48]
    tray_imgs = [png(variants["orbit-tray.svg"], s) for s in tray_sizes]
    tray_imgs[-1].save(ICONS / "orbit-tray.ico", format="ICO", sizes=[(s, s) for s in tray_sizes], append_images=tray_imgs[:-1])
    png(variants["orbit-isotype.svg"], 256).save(ICONS / "orbit-256.png")
    # Installer wizard artwork (Inno Setup: 164x314 large, 55x55 small; provide 2x for HiDPI).
    for scale, suffix in ((1, ""), (2, "@2x")):
        w, h = 164 * scale, 314 * scale
        side = f"""<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 164 314">
  <defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#202832"/><stop offset="1" stop-color="#0B1118"/></linearGradient></defs>
  <rect width="164" height="314" fill="url(#g)"/>
  <g opacity="0.35" fill="none" stroke="#79C9F2" stroke-width="0.8"><ellipse cx="82" cy="250" rx="140" ry="40" transform="rotate(-18 82 250)"/><ellipse cx="82" cy="250" rx="100" ry="28" transform="rotate(-18 82 250)"/></g>
  <svg x="32" y="60" width="100" height="100" viewBox="0 0 512 512">{variants['orbit-isotype.svg'].split(chr(10), 1)[1].rsplit('</svg>', 1)[0]}</svg>
  <text x="82" y="196" text-anchor="middle" font-family="Segoe UI, sans-serif" font-size="17" font-weight="600" letter-spacing="3" fill="#EAF2F7">KB · ORBIT</text>
  <text x="82" y="214" text-anchor="middle" font-family="Segoe UI, sans-serif" font-size="7.5" letter-spacing="1.6" fill="#A9B6C3">CASTRO LABS</text>
</svg>"""
        png(side, w, h).convert("RGB").save(ROOT / "installer" / f"wizard-large{suffix}.bmp")
        png(variants["orbit-isotype.svg"], 55 * scale).convert("RGB").save(ROOT / "installer" / f"wizard-small{suffix}.bmp") if False else None
        small = Image.new("RGB", (55 * scale, 55 * scale), (255, 255, 255))
        mark = png(variants["orbit-isotype.svg"], 55 * scale)
        small.paste(mark, (0, 0), mark)
        small.save(ROOT / "installer" / f"wizard-small{suffix}.bmp")
    print("branding ok")


if __name__ == "__main__":
    main()
