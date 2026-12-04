"""ORBIT Sound Engine — procedural synthesis of the five factory sound collections.

Every sound is generated from scratch here (filtered noise, damped resonators, pitch-dropping
thumps, FM tones and envelopes). No samples or third-party recordings are used, so all output
is original and owned by Castro Labs. Deterministic: a fixed seed per sound.

Output: assets/sounds/<collection>/<event>.wav, 48 kHz, 16-bit, mono.
Run from the repo root: python scripts/assets/build_sounds.py
"""
from pathlib import Path
import json
import zlib
import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 48000
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "assets" / "sounds"

# Target duration (seconds) per event, inside the ranges set by the product brief.
EVENTS = {
    "hover": 0.06, "confirm": 0.14, "tab_open": 0.22, "space_switch": 0.26, "panel_open": 0.30,
    "panel_close": 0.20, "widget_expand": 0.26, "widget_collapse": 0.20, "save": 0.18,
    "lock": 0.22, "unlock": 0.22, "error": 0.26, "ghost": 0.32, "theme_change": 0.34, "startup": 0.68,
}
# Peak level (dBFS) per event: hover is deliberately very quiet, startup slightly fuller.
PEAK_DB = {"hover": -20, "confirm": -12, "error": -11, "startup": -9}


def t_axis(d):
    return np.arange(int(SR * d)) / SR


def env(d, a=0.004, decay=None, sustain_end=None):
    """Attack + exponential decay envelope with a 3 ms safety fade-out (no clicks)."""
    t = t_axis(d)
    e = np.minimum(1.0, t / max(a, 1e-4))
    tau = decay if decay else d / 4.5
    e = e * np.exp(-np.maximum(0, t - a) / tau)
    fade = int(0.003 * SR)
    e[-fade:] *= np.linspace(1, 0, fade)
    return e


def noise(d, rng):
    return rng.standard_normal(int(SR * d))


def bandpass(x, lo, hi, order=2):
    sos = signal.butter(order, [lo, hi], btype="band", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def lowpass(x, f, order=2):
    return signal.sosfilt(signal.butter(order, f, btype="low", fs=SR, output="sos"), x)


def highpass(x, f, order=2):
    return signal.sosfilt(signal.butter(order, f, btype="high", fs=SR, output="sos"), x)


def sweep_noise(d, rng, f0, f1, q=2.5):
    """Air/pressure: noise through a band-pass whose centre glides f0 -> f1 (block-wise)."""
    x = noise(d, rng)
    n = len(x)
    out = np.zeros(n)
    blocks = 24
    win = np.hanning(2 * (n // blocks) + 2)
    for i in range(blocks):
        c = f0 * (f1 / f0) ** (i / (blocks - 1))
        y = bandpass(x, c / (1 + 1 / q), min(c * (1 + 1 / q), SR / 2 - 100))
        s = i * (n // blocks)
        seg = y[max(0, s - n // blocks): s + n // blocks + 2]
        w = win[: len(seg)]
        out[max(0, s - n // blocks): max(0, s - n // blocks) + len(seg)] += seg * w
    return out


def thump(d, f0=110, f1=48, decay=0.05):
    """Damped mechanical body: a sine whose pitch drops quickly (hatch/seal landing)."""
    t = t_axis(d)
    f = f1 + (f0 - f1) * np.exp(-t / 0.025)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph) * np.exp(-t / decay)


def resonator(d, freqs, decays, amps):
    """Inharmonic damped partials: metallic / magnetic ping."""
    t = t_axis(d)
    y = np.zeros_like(t)
    for f, dc, a in zip(freqs, decays, amps):
        y += a * np.sin(2 * np.pi * f * t) * np.exp(-t / dc)
    return y


def fm_tone(d, fc, ratio=2.0, index=1.2, index_decay=0.04, glide=1.0):
    t = t_axis(d)
    fcs = fc * (glide ** (t / d))
    mod = index * np.exp(-t / index_decay) * np.sin(2 * np.pi * fcs * ratio * t)
    return np.sin(2 * np.pi * np.cumsum(fcs) / SR + mod)


def click(d, rng, hp=2500):
    x = noise(d, rng) * np.exp(-t_axis(d) / 0.0015)
    return highpass(x, hp)


def place(buf, x, at):
    i = int(at * SR)
    n = min(len(x), len(buf) - i)
    buf[i:i + n] += x[:n]
    return buf


def mix(d, *parts):
    buf = np.zeros(int(SR * d))
    for at, x, g in parts:
        place(buf, x * g, at)
    return buf


def up_down(event):
    """+1 for 'opening' gestures, -1 for 'closing' ones, 0 for neutral."""
    return {"panel_open": 1, "widget_expand": 1, "tab_open": 1, "unlock": 1, "startup": 1,
            "panel_close": -1, "widget_collapse": -1, "lock": -1, "ghost": -1}.get(event, 0)


# ---------------------------------------------------------------------------------------------
# Collections. Each function returns the raw (un-normalised) signal for an event.
# ---------------------------------------------------------------------------------------------

def pneumatic(ev, d, rng):
    ud = up_down(ev)
    if ev == "hover":
        return sweep_noise(d, rng, 5200, 6800) * env(d, 0.006, 0.014)
    if ev in ("confirm", "save"):
        air = sweep_noise(d, rng, 2600, 4200) * env(d, 0.003, 0.03)
        return mix(d, (0, air, 1), (0.0, thump(d, 140, 70, 0.025), 0.5))
    if ev == "error":
        a = sweep_noise(0.1, rng, 900, 700) * env(0.1, 0.002, 0.03)
        return mix(d, (0, a, 1), (0.11, a, 0.9), (0, thump(d, 90, 50, 0.05), 0.6))
    f0, f1 = (1500, 5500) if ud >= 0 else (5000, 1400)
    if ev == "startup":
        air = sweep_noise(d, rng, 600, 4800) * env(d, 0.18, 0.22)
        return mix(d, (0, air, 1), (0.42, thump(0.25, 120, 46, 0.08), 0.9), (0.42, click(0.02, rng, 3000), 0.25))
    air = sweep_noise(d, rng, f0, f1) * env(d, 0.012 if ud >= 0 else 0.004, d / 3.2)
    tail = thump(d, 120, 55, 0.035)
    return mix(d, (0, air, 1), (d * (0.55 if ud >= 0 else 0.35), tail, 0.45))


def spaceship(ev, d, rng):
    ud = up_down(ev)
    if ev == "hover":
        return resonator(d, [1320, 2140], [0.012, 0.008], [1, 0.4]) * env(d, 0.003, 0.012)
    if ev in ("confirm", "save"):
        return mix(d, (0, resonator(d, [660, 990, 1485], [0.05, 0.04, 0.02], [1, 0.5, 0.25]) * env(d, 0.002), 1),
                   (0, thump(d, 100, 55, 0.03), 0.5))
    if ev == "error":
        t = fm_tone(d, 220, 1.5, 2.5, 0.08) * env(d, 0.004, 0.09)
        return mix(d, (0, t, 0.8), (0, thump(d, 80, 40, 0.06), 0.8))
    hatch = thump(d, 95, 38, 0.07)
    vent = highpass(sweep_noise(d, rng, 380, 1600) if ud >= 0 else sweep_noise(d, rng, 1600, 380), 200) * env(d, 0.02 if ud >= 0 else 0.004, d / 3)
    latch = click(0.02, rng, 1800)
    if ev == "startup":
        hum = resonator(d, [55, 110, 165], [0.3, 0.25, 0.2], [0.6, 0.4, 0.2]) * np.minimum(1, t_axis(d) / 0.25) * env(d, 0.001, 0.4)
        return mix(d, (0, hum, 0.8), (0, vent, 0.6), (0.36, hatch, 1), (0.36, latch, 0.3))
    land = d * (0.6 if ud > 0 else 0.25)
    return mix(d, (0, vent, 0.8), (land, hatch, 0.9), (land, latch, 0.28))


def magnetic(ev, d, rng):
    ud = up_down(ev)
    if ev == "hover":
        return resonator(d, [2400, 3720], [0.008, 0.005], [1, 0.5]) * env(d, 0.001, 0.01)
    seal = mix(d, (0, thump(d, 160, 90, 0.018), 1), (0, click(0.015, rng, 4000), 0.35))
    ring = resonator(d, [880, 1367, 2213], [0.06, 0.04, 0.025], [0.6, 0.35, 0.2])
    if ev == "error":
        a = resonator(0.12, [311, 466], [0.05, 0.04], [1, 0.7]) * env(0.12, 0.002)
        return mix(d, (0, a, 1), (0.12, a, 0.85), (0, seal, 0.4))
    if ev in ("confirm", "save"):
        return mix(d, (0, seal, 0.7), (0.0, ring * env(d, 0.001), 0.6))
    if ev == "startup":
        sw = fm_tone(d, 330, 1.414, 0.8, 0.2, 2.0) * env(d, 0.12, 0.25)
        return mix(d, (0, sw, 0.5), (0.4, seal, 1), (0.4, ring, 0.6))
    if ud >= 0:
        pull = fm_tone(d, 300, 2.0, 0.6, 0.05, 1.8) * env(d, 0.02, d / 3)
        return mix(d, (0, pull, 0.35), (d * 0.55, seal, 0.9), (d * 0.55, ring, 0.4))
    rel = fm_tone(d, 520, 2.0, 0.6, 0.05, 0.55) * env(d, 0.002, d / 3)
    return mix(d, (0, seal, 0.8), (0.0, rel, 0.3))


def digital(ev, d, rng):
    ud = up_down(ev)
    if ev == "hover":
        return np.sin(2 * np.pi * 1760 * t_axis(d)) * env(d, 0.002, 0.01)
    if ev in ("confirm", "save"):
        a = fm_tone(0.07, 1046, 2, 0.5, 0.02) * env(0.07, 0.002, 0.02)
        b = fm_tone(0.09, 1568, 2, 0.4, 0.02) * env(0.09, 0.002, 0.025)
        return mix(d, (0, a, 0.8), (0.05, b, 0.8))
    if ev == "error":
        a = fm_tone(0.09, 392, 1.0, 1.2, 0.04) * env(0.09, 0.002, 0.03)
        return mix(d, (0, a, 1), (0.11, a * 0.9, 0.9))
    if ev == "startup":
        notes = [523.25, 659.25, 783.99, 1046.5]
        parts = [(i * 0.09, fm_tone(0.4, f, 2, 0.6, 0.05) * env(0.4, 0.004, 0.11), 0.6) for i, f in enumerate(notes)]
        return mix(d, *parts)
    glide = 1.6 if ud > 0 else (0.62 if ud < 0 else 1.0)
    base = {"tab_open": 880, "space_switch": 740, "theme_change": 660}.get(ev, 700 if ud >= 0 else 1100)
    return fm_tone(d, base, 2.0, 0.7, 0.03, glide) * env(d, 0.004, d / 4)


def hybrid(ev, d, rng):
    """Default collection: a whisper of air, a soft damped body and a clean digital tone."""
    ud = up_down(ev)
    if ev == "hover":
        return mix(d, (0, np.sin(2 * np.pi * 1975 * t_axis(d)) * env(d, 0.002, 0.009), 0.6),
                   (0, sweep_noise(d, rng, 5000, 6500) * env(d, 0.004, 0.01), 0.25))
    if ev == "error":
        a = fm_tone(0.1, 349, 1.5, 1.0, 0.05) * env(0.1, 0.002, 0.035)
        return mix(d, (0, a, 0.9), (0.12, a, 0.8), (0, thump(d, 95, 50, 0.05), 0.5))
    if ev in ("confirm", "save"):
        tone = fm_tone(d, 1318.5 if ev == "confirm" else 987.8, 2, 0.4, 0.02) * env(d, 0.002, 0.035)
        return mix(d, (0, tone, 0.7), (0, thump(d, 140, 75, 0.022), 0.45), (0, sweep_noise(d, rng, 3500, 5000) * env(d, 0.002, 0.015), 0.2))
    if ev == "startup":
        air = sweep_noise(d, rng, 700, 4200) * env(d, 0.2, 0.2)
        chord = sum(fm_tone(0.5, f, 2, 0.35, 0.08) * env(0.5, 0.01, 0.15) for f in (440.0, 659.25, 880.0))
        return mix(d, (0, air, 0.5), (0.3, thump(0.3, 110, 45, 0.08), 0.8), (0.3, chord, 0.35))
    f0, f1 = (1200, 4200) if ud >= 0 else (4200, 1200)
    air = sweep_noise(d, rng, f0, f1) * env(d, 0.012 if ud >= 0 else 0.003, d / 3.5)
    body_at = d * (0.5 if ud > 0 else 0.15)
    tone_f = {"tab_open": 1174.7, "space_switch": 987.8, "theme_change": 880.0, "ghost": 659.3}.get(ev, 1046.5 if ud >= 0 else 784.0)
    tone = fm_tone(min(d, 0.16), tone_f, 2, 0.3, 0.02, 1.08 if ud >= 0 else 0.93) * env(min(d, 0.16), 0.003, 0.04)
    return mix(d, (0, air, 0.45), (body_at, thump(d, 120, 55, 0.03), 0.55), (body_at, tone, 0.35))


COLLECTIONS = {"pneumatic": pneumatic, "spaceship": spaceship, "magnetic": magnetic, "digital": digital, "hybrid": hybrid}


def finalize(x, d, peak_db):
    x = x[: int(SR * d)]
    x = highpass(x, 35, 2)  # remove DC / sub-rumble
    x = x - np.mean(x)
    # Gentle soft-clip then normalise to the target peak.
    x = np.tanh(x / (np.max(np.abs(x)) + 1e-9) * 1.2)
    x = x / (np.max(np.abs(x)) + 1e-9) * (10 ** (peak_db / 20))
    fi, fo = int(0.0015 * SR), int(0.006 * SR)
    x[:fi] *= np.linspace(0, 1, fi)
    x[-fo:] *= np.linspace(1, 0, fo)
    return x


def analyse(x):
    spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
    freqs = np.fft.rfftfreq(len(x), 1 / SR)
    centroid = float(np.sum(freqs * spec) / (np.sum(spec) + 1e-12))
    return {
        "durationMs": round(len(x) / SR * 1000),
        "peakDbfs": round(20 * np.log10(np.max(np.abs(x)) + 1e-12), 1),
        "rmsDbfs": round(20 * np.log10(np.sqrt(np.mean(x ** 2)) + 1e-12), 1),
        "spectralCentroidHz": round(centroid),
        "startsSilent": bool(abs(x[0]) < 1e-3),
        "endsSilent": bool(abs(x[-1]) < 1e-3),
    }


def main():
    report = {}
    for cname, fn in COLLECTIONS.items():
        (OUT / cname).mkdir(parents=True, exist_ok=True)
        report[cname] = {}
        for ev, d in EVENTS.items():
            rng = np.random.default_rng(zlib.crc32(f"{cname}/{ev}".encode()))
            x = finalize(fn(ev, d, rng), d, PEAK_DB.get(ev, -14))
            wavfile.write(OUT / cname / f"{ev}.wav", SR, (x * 32767).astype(np.int16))
            report[cname][ev] = analyse(x)
    (ROOT / "docs" / "design").mkdir(parents=True, exist_ok=True)
    (ROOT / "docs" / "design" / "sound-analysis.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print("sounds ok:", sum(len(v) for v in report.values()), "files")


if __name__ == "__main__":
    main()
