"""Original procedural neon / futuristic wallpapers (3840x2160 JPEG + 640x360 thumbnails).

Designs: synthwave horizon, cyber grid, neon ribbons, aurora, nebula, circuit, hex lattice.
Everything is computed from maths and a fixed random seed: no third-party imagery.
Run from the repo root: python scripts/assets/build_wallpapers_neon.py
"""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "assets" / "wallpapers"
OUT.mkdir(parents=True, exist_ok=True)
W, H = 3840, 2160
rng = np.random.default_rng(20261206)
y, x = np.mgrid[0:H, 0:W].astype(np.float32)
U, V = x / W, y / H


def rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255.0


def blur(a, r):
    """Gaussian blur of a float field (H,W) or (H,W,C), computed at quarter scale for speed."""
    if a.ndim == 2:
        a = a[..., None]
    k = 4
    small = zoom(a.astype(np.float32), (1 / k, 1 / k, 1), order=1)
    small = gaussian_filter(small, sigma=(r / k, r / k, 0))
    big = zoom(small, (H / small.shape[0], W / small.shape[1], 1), order=1)
    return big[:H, :W]


def glow(mask, color, core=1.0, halo=0.9, r1=6, r2=60):
    """Neon look: bright core + two blurred halos, tinted."""
    m = mask.astype(np.float32)
    g = m * core + blur(m, r1)[..., 0] * 0.8 + blur(m, r2)[..., 0] * halo
    return g[..., None] * color


def fbm(octaves=6, base=4, seed=0):
    r = np.random.default_rng(seed)
    acc = np.zeros((H, W), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        n = base * 2 ** o
        g = r.random((n * 9 // 16 + 2, n + 2)).astype(np.float32)
        im = Image.fromarray(g, "F").resize((W, H), Image.BICUBIC)
        acc += np.asarray(im, np.float32) * amp
        tot += amp
        amp *= 0.5
    return acc / tot


def finish(img, name, vignette=0.45):
    vx, vy = U - 0.5, V - 0.5
    img = img * (1 - vignette * np.clip((vx ** 2 + vy ** 2) * 1.8, 0, 1) ** 1.3)[..., None]
    # Filmic soft clip keeps neon cores from banding into flat white.
    img = 1 - np.exp(-np.clip(img, 0, None) * 1.15)
    img = img + (rng.random(img.shape, dtype=np.float32) - 0.5) * (1.5 / 255)
    im = Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8))
    im.save(OUT / f"{name}.jpg", quality=88, subsampling=0, optimize=True)
    im.resize((640, 360), Image.LANCZOS).save(OUT / f"thumb-{name}.jpg", quality=88)
    print("wallpaper", name)


def stars(n, power=4, scale=0.8, tint=(0.9, 0.95, 1.0)):
    s = np.zeros((H, W), np.float32)
    sx, sy = rng.integers(0, W, n), rng.integers(0, H, n)
    s[sy, sx] = rng.random(n) ** power * scale
    s = blur(s, 2.2)[..., 0] * 5
    return s[..., None] * np.array(tint, np.float32)


def perspective_grid(horizon, spacing_x=0.06, rows=18, width=1.6, speed=1.0):
    """Floor grid in perspective below `horizon` (0..1). Returns a line mask."""
    below = V > horizon
    depth = np.where(below, (V - horizon) / (1 - horizon), 1e-3)
    z = 1 / np.maximum(depth, 1e-3)
    # Vertical lines converge to the vanishing point.
    xv = (U - 0.5) * z
    fx = np.abs(((xv / spacing_x) + 0.5) % 1 - 0.5) * spacing_x / z * W
    # Horizontal lines: evenly spaced in z.
    zz = z * speed
    fz = np.abs((zz % 1) - 0.5)
    fy = fz / np.maximum(np.abs(np.gradient(zz, axis=0)), 1e-6)
    m = (np.exp(-(fx / width) ** 2) + np.exp(-(fy / width) ** 2)) * below
    fade = np.clip(depth * 3, 0, 1)
    return np.clip(m, 0, 1) * fade


# ---------------------------------------------------------------- synthwave
def synthwave():
    sky = rgb("#120625") * (1 - V[..., None]) + rgb("#3A0B4E") * V[..., None]
    img = sky.copy()
    img += stars(2500, scale=0.7)
    hz = 0.62
    # Sun with horizontal cut stripes.
    cx, cy, r = 0.5, 0.47, 0.20
    d = np.sqrt(((U - cx) * W / H) ** 2 + ((V - cy)) ** 2)
    sun = d < r
    t = np.clip((V - (cy - r)) / (2 * r), 0, 1)
    stripes = ~((V > cy) & (((V - cy) * 90) % 1 < 0.18 + 0.5 * t))
    sun_col = rgb("#FFD36E")[None, None] * (1 - t[..., None]) + rgb("#FF2E88")[None, None] * t[..., None]
    sunm = (sun & stripes & (V < hz)).astype(np.float32)
    img = img * (1 - sunm[..., None]) + sun_col * sunm[..., None]
    img += blur(sunm, 120) * rgb("#FF3D8B") * 0.9
    # Mountains silhouette.
    ridge = hz - 0.06 - 0.05 * np.abs(np.sin(U * 9.0 + 1.3)) * np.abs(np.sin(U * 3.1)) - 0.02 * fbm(4, 8, 3)[0:1, :]
    mount = (V > ridge) & (V < hz)
    img[mount] = rgb("#14061F") + (rgb("#2A0B3D") - rgb("#14061F")) * 0.5
    edge = np.exp(-((V - ridge) * H / 2.0) ** 2) * (V < hz)
    img += glow(edge, rgb("#B84DFF"), 0.9, 0.5, 4, 30)
    # Floor.
    floor = V >= hz
    img[floor] = rgb("#0B0216")
    img += glow(perspective_grid(hz, 0.05, width=1.8), rgb("#FF2BD6"), 1.0, 0.8, 5, 40)
    img += glow(np.exp(-((V - hz) * H / 3) ** 2), rgb("#FF66CC"), 1.0, 1.0, 6, 90)
    finish(img, "neon-synthwave", 0.35)


# ---------------------------------------------------------------- cyber grid
def cyber_grid():
    img = rgb("#02080D") + (rgb("#04212B") - rgb("#02080D")) * np.clip(1 - np.abs(V - 0.55) * 2.2, 0, 1)[..., None]
    hz = 0.55
    img += glow(perspective_grid(hz, 0.035, width=1.4, speed=1.6), rgb("#00E5FF"), 1.0, 0.7, 4, 36)
    # Mirror grid on the ceiling, dimmer.
    flip = perspective_grid(hz, 0.035, width=1.4, speed=1.6)[::-1]
    img += glow(flip * (V < 1 - hz) * np.clip((0.5 - V) * 3, 0, 1), rgb("#00A3FF"), 0.14, 0.12, 4, 36)
    img += glow(np.exp(-((V - hz) * H / 2.5) ** 2), rgb("#3DFFB8"), 1.0, 1.4, 8, 160)
    # Floating data particles.
    p = np.zeros((H, W), np.float32)
    n = 900
    px, py = rng.integers(0, W, n), rng.integers(0, H, n)
    p[py, px] = rng.random(n) ** 2
    img += glow(blur(p, 1.5)[..., 0] * 6, rgb("#7CFFEA"), 1.0, 0.6, 3, 24)
    finish(img, "neon-cyber-grid", 0.5)


# ---------------------------------------------------------------- neon ribbons
def ribbons():
    img = rgb("#07030F") + (rgb("#140726") - rgb("#07030F")) * U[..., None]
    cols = [rgb("#FF2BD6"), rgb("#00E5FF"), rgb("#8B5CFF"), rgb("#FF8A3D"), rgb("#2BFFB0")]
    for i in range(9):
        c = cols[i % len(cols)]
        ph, fr, amp, off = rng.random() * 6.28, 1.2 + rng.random() * 2.2, 0.08 + rng.random() * 0.14, 0.2 + i * 0.07
        curve = off + amp * np.sin(U * fr * 6.28 + ph) + 0.05 * np.sin(U * fr * 15 + ph * 2)
        d = np.abs(V - curve) * H
        line = np.exp(-(d / (1.2 + 1.5 * rng.random())) ** 2)
        img += glow(line, c * (0.55 + 0.45 * rng.random()), 1.0, 0.55, 5, 70)
    # Bokeh.
    b = np.zeros((H, W), np.float32)
    n = 140
    b[rng.integers(0, H, n), rng.integers(0, W, n)] = rng.random(n)
    img += blur(b, 30)[..., 0][..., None] * 160 * rgb("#B98CFF") * 0.05
    finish(img, "neon-pulse", 0.5)


# ---------------------------------------------------------------- aurora
def aurora():
    img = rgb("#020611") + (rgb("#0A1630") - rgb("#020611")) * (1 - V)[..., None]
    img += stars(3500, scale=0.9)
    n = fbm(5, 3, 11)
    for k, (col, base, amp) in enumerate([(rgb("#2BFFB0"), 0.42, 0.12), (rgb("#9B5CFF"), 0.30, 0.10), (rgb("#00D4FF"), 0.52, 0.08)]):
        curve = base + amp * np.sin(U * (3 + k) + k * 2.1) + 0.08 * (n[0:1, :] - 0.5)
        above = np.clip((curve - V) * 6, 0, 1) * np.exp(-np.clip(curve - V, 0, None) * 5)
        streak = 0.6 + 0.4 * np.sin(U * (70 + 25 * k) + n * 18 + k) ** 2
        curtain = above * streak * np.exp(-np.clip(V - curve, 0, None) * 60)
        img += (blur(curtain, 5)[..., 0] * 0.7 + blur(curtain, 40)[..., 0] * 0.6)[..., None] * col * 1.4
    # Mountains.
    ridge = 0.80 - 0.07 * fbm(4, 6, 5)[0:1, :] - 0.04 * np.abs(np.sin(U * 5))
    m = V > ridge
    img[m] = rgb("#01030A")
    finish(img, "neon-aurora", 0.4)


# ---------------------------------------------------------------- nebula
def nebula():
    a, b = fbm(8, 3, 21), fbm(8, 4, 22)
    d = fbm(6, 24, 23)
    a = a * (0.75 + 0.5 * d); b = b * (0.75 + 0.5 * (1 - d))
    img = rgb("#04020C") * 1.0 + np.zeros((H, W, 3), np.float32)
    img += np.exp(-((U - 0.62) ** 2 * 3 + (V - 0.45) ** 2 * 5) / 0.05)[..., None] * rgb("#FFD1F5") * 0.5
    img += (np.clip(a - 0.45, 0, 1) ** 1.6)[..., None] * rgb("#FF2BD6") * 3.0
    img += (np.clip(b - 0.48, 0, 1) ** 1.5)[..., None] * rgb("#00C8FF") * 3.2
    img += (np.clip(a * b - 0.25, 0, 1) ** 1.2)[..., None] * rgb("#8B5CFF") * 2.0
    img += stars(5000, scale=1.0)
    finish(img, "neon-nebula", 0.45)


# ---------------------------------------------------------------- circuit
def circuit():
    img = rgb("#02060A") + np.zeros((H, W, 3), np.float32)
    m = np.zeros((H, W), np.float32)
    nodes = np.zeros((H, W), np.float32)
    g = 48
    for _ in range(120):
        cx, cy = int(rng.integers(0, W // g)) * g, int(rng.integers(0, H // g)) * g
        for _ in range(int(rng.integers(3, 9))):
            dx, dy = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1)][int(rng.integers(0, 6))]
            L = int(rng.integers(2, 8)) * g
            for s in range(0, L, 2):
                px, py = cx + dx * s, cy + dy * s
                if 0 <= px < W - 2 and 0 <= py < H - 2:
                    m[py:py + 2, px:px + 2] = 1
            cx, cy = cx + dx * L, cy + dy * L
            if 0 <= cx < W - 8 and 0 <= cy < H - 8:
                nodes[cy - 6:cy + 6, cx - 6:cx + 6] = 1
    fade = np.clip(1.1 - np.sqrt((U - 0.7) ** 2 + (V - 0.4) ** 2) * 1.8, 0.05, 1) ** 1.5
    img += glow(m * fade, rgb("#00FFC6"), 0.7, 0.6, 3, 40)
    img += glow(nodes * fade, rgb("#5CF2FF"), 1.0, 0.6, 4, 30)
    img += blur(fade, 10)[..., 0][..., None] * rgb("#05303A") * 0.6
    finish(img, "neon-circuit", 0.5)


# ---------------------------------------------------------------- hex lattice
def hexes():
    img = rgb("#06030D") + (rgb("#170A2C") - rgb("#06030D")) * (1 - V)[..., None]
    s = 70.0
    q = (x * np.sqrt(3) / 3 - y / 3) / s
    r = (y * 2 / 3) / s
    # Cube rounding to find distance to hex edge.
    cx_, cz_ = q, r
    cy_ = -cx_ - cz_
    rx, ry, rz = np.round(cx_), np.round(cy_), np.round(cz_)
    dx, dy, dz = np.abs(rx - cx_), np.abs(ry - cy_), np.abs(rz - cz_)
    rx = np.where((dx > dy) & (dx > dz), -ry - rz, rx)
    rz = np.where(~((dx > dy) & (dx > dz)) & ~(dy > dz), -rx - ry, rz)
    fx, fz = cx_ - rx, cz_ - rz
    fy = -fx - fz
    edge = np.max(np.abs(np.stack([fx, fy, fz])), axis=0)
    line = np.exp(-((0.5 - edge) * s / 2.2) ** 2)
    light = np.exp(-((U - 0.3) ** 2 + (V - 0.65) ** 2) / 0.08) + 0.6 * np.exp(-((U - 0.8) ** 2 + (V - 0.25) ** 2) / 0.05)
    img += glow(line * light, rgb("#FF2BD6"), 0.9, 0.5, 3, 30)
    img += glow(line * np.exp(-((U - 0.8) ** 2 + (V - 0.25) ** 2) / 0.05), rgb("#00E5FF"), 0.9, 0.5, 3, 30)
    finish(img, "neon-hex", 0.45)


if __name__ == "__main__":
    import sys
    todo = sys.argv[1:] or ["synthwave", "cyber_grid", "ribbons", "aurora", "nebula", "circuit", "hexes"]
    for name in todo:
        globals()[name]()
