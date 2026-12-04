"""Procedural, original wallpapers for the six factory themes (3840x2160 JPEG + 1920x1080 preview).

Composition: a lit gradient field, two or three very faint elliptical orbit traces with a soft
glow, a radial key light and a vignette. Fine grain is added to prevent banding.
Run from the repo root: python scripts/assets/build_wallpapers.py
"""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "assets" / "wallpapers"
OUT.mkdir(parents=True, exist_ok=True)
W, H = 3840, 2160


def hex2rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float32) / 255.0


def ellipse_trace(X, Y, cx, cy, rx, ry, angle, width):
    a = np.deg2rad(angle)
    xr = (X - cx) * np.cos(a) + (Y - cy) * np.sin(a)
    yr = -(X - cx) * np.sin(a) + (Y - cy) * np.cos(a)
    # Approximate distance to the ellipse via normalised radius.
    r = np.sqrt((xr / rx) ** 2 + (yr / ry) ** 2)
    d = np.abs(r - 1.0) * min(rx, ry)
    return np.exp(-(d / width) ** 2)


def render(theme, rng):
    c = theme["colors"]
    light = theme["isLight"]
    bg, bg2, accent, hl = hex2rgb(c["Background"]), hex2rgb(c["BackgroundAlt"]), hex2rgb(c["Accent"]), hex2rgb(c["Highlight"])
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    X, Y = x / W, y / H * (H / W)  # aspect-correct units

    # Base: diagonal gradient between the two background tones.
    t = np.clip(0.65 * (1 - Y / (H / W)) * 0.6 + 0.4 * X, 0, 1)[..., None]
    img = bg * (1 - t) + bg2 * t

    tid = theme["id"]
    params = {
        "orbital-titanium": dict(cx=0.70, cy=0.33, key=0.22, orbits=[(0.70, 0.34, 0.52, 0.13, -16, 0.0016, 0.20), (0.70, 0.34, 0.36, 0.09, -16, 0.0012, 0.12)]),
        "arctic": dict(cx=0.30, cy=0.12, key=0.10, orbits=[(0.35, 0.26, 0.60, 0.16, -10, 0.0018, 0.10), (0.35, 0.26, 0.42, 0.11, -10, 0.0012, 0.07)]),
        "carbon": dict(cx=0.82, cy=0.05, key=0.10, orbits=[(0.85, 0.10, 0.55, 0.12, -22, 0.0012, 0.10)]),
        "deep-space": dict(cx=0.62, cy=0.30, key=0.30, orbits=[(0.62, 0.30, 0.58, 0.15, -20, 0.0014, 0.26), (0.62, 0.30, 0.40, 0.10, -20, 0.0011, 0.16), (0.62, 0.30, 0.25, 0.065, -20, 0.0009, 0.10)]),
        "industrial": dict(cx=0.15, cy=0.48, key=0.12, orbits=[(0.18, 0.42, 0.62, 0.14, 8, 0.0014, 0.12)]),
        "absolute-minimal": dict(cx=0.5, cy=0.0, key=0.04, orbits=[]),
    }[tid]

    # Key light: soft radial bloom of the highlight colour.
    d2 = (X - params["cx"]) ** 2 + (Y - params["cy"]) ** 2
    bloom = np.exp(-d2 / 0.09)[..., None]
    img = img + (hl - img) * bloom * params["key"] * (0.6 if light else 1.0)

    # Orbital traces with a soft halo.
    for (ox, oy, rx, ry, ang, w, strength) in params["orbits"]:
        line = ellipse_trace(X, Y, ox, oy, rx, ry, ang, w)
        halo = ellipse_trace(X, Y, ox, oy, rx, ry, ang, w * 14)
        k = (line * strength + halo * strength * 0.18)[..., None]
        tone = accent if not light else accent * 0.6 + bg * 0.4
        img = img + (tone - img) * k

    if tid == "deep-space":
        # Sparse, dim starfield (static, deterministic).
        n = 900
        sx, sy = rng.integers(0, W, n), rng.integers(0, H, n)
        mag = rng.random(n) ** 3 * 0.55
        stars = np.zeros((H, W), np.float32)
        stars[sy, sx] = mag
        from PIL import ImageFilter
        s_img = Image.fromarray((np.clip(stars, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1))
        stars = np.asarray(s_img, np.float32) / 255.0 * 3.0
        img = img + stars[..., None] * np.array([0.85, 0.92, 1.0], np.float32)

    # Vignette.
    vx, vy = (x / W - 0.5), (y / H - 0.5)
    vig = 1 - 0.38 * np.clip((vx ** 2 + vy ** 2) * 1.6, 0, 1) ** 1.4
    if light:
        vig = 1 - (1 - vig) * 0.35
    img = img * vig[..., None]

    # Grain / dither (±0.6 LSB) to avoid banding in smooth gradients.
    img = img + (rng.random(img.shape, dtype=np.float32) - 0.5) * (1.2 / 255.0)
    return Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8))


def main():
    rng = np.random.default_rng(20261204)
    for f in sorted((ROOT / "assets" / "themes").glob("*.json")):
        theme = json.loads(f.read_text(encoding="utf-8"))
        im = render(theme, rng)
        im.save(OUT / theme["wallpaper"], quality=90, subsampling=0, optimize=True)
        im.resize((640, 360), Image.LANCZOS).save(OUT / ("thumb-" + theme["wallpaper"]), quality=88)
        print("wallpaper", theme["id"])


if __name__ == "__main__":
    main()
