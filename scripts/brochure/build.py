"""Build the KB - ORBIT product brochure (A4 PDF).

Usage: python3 scripts/brochure/build.py <snapshots-dir> <fonts-dir> <out.pdf>

<snapshots-dir> is the unzipped "snapshots" CI artifact (Spanish UI).
<fonts-dir> holds static instances Sora-<w>.ttf, Inter-<w>.ttf, JetBrainsMono-<w>.ttf
(SIL OFL, Google Fonts; see make_fonts.py). Static fonts embed as real TrueType in the PDF.
Requires Pillow and Playwright (Chromium).
"""
import shutil, subprocess, sys, tempfile
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
snaps, fonts, out = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]).resolve()
work = Path(tempfile.mkdtemp(prefix="orbit-brochure-"))
img = work / "img"; img.mkdir()
shutil.copy(ROOT / "scripts/brochure/brochure.html", work / "index.html")
shutil.copytree(fonts, work / "fonts")

def jpg(src, name, crop=None, width=None, q=90):
    im = Image.open(src).convert("RGB")
    if crop: im = im.crop(crop)
    if width and im.width > width:
        im = im.resize((width, round(im.height * width / im.width)), Image.LANCZOS)
    im.save(img / name, quality=q, optimize=True, progressive=True)

for w in (ROOT / "assets/wallpapers").glob("[!t]*.jpg"):
    jpg(w, "wall-" + w.name, width=1600, q=86)
for t in ("neon-pulse", "cyber-grid", "synthwave"):
    jpg(snaps / f"showcase-{t}.png", f"showcase-{t}.jpg", crop=(0, 0, 1920, 1032))
jpg(snaps / "showcase-synthwave.png", "showcase-synthwave-crop.jpg", crop=(0, 80, 1200, 720))
jpg(snaps / "showcase-neon-pulse.png", "tabs-bar.jpg", crop=(0, 0, 1180, 78))
jpg(snaps / "neon-pulse-command.png", "command.jpg")
jpg(snaps / "neon-pulse-studio-appearance.png", "studio-appearance.jpg")
jpg(snaps / "welcome-0.png", "welcome.jpg")
for m in ("music-full", "music-eq", "music-mini"):
    jpg(snaps / f"{m}.png", f"{m}.jpg")
shutil.copy(ROOT / "assets/branding/orbit-isotype-512.png", img / "isotype.png")

js = f"""
const {{ chromium }} = require('playwright');
(async () => {{
  const b = await chromium.launch();
  const p = await b.newPage();
  await p.goto('file://{work}/index.html', {{ waitUntil: 'networkidle' }});
  await p.evaluate(() => document.fonts.ready);
  await p.pdf({{ path: '{out}', format: 'A4', printBackground: true, preferCSSPageSize: true,
    margin: {{ top: 0, right: 0, bottom: 0, left: 0 }} }});
  await b.close();
}})();
"""
(work / "render.js").write_text(js)
subprocess.run(["node", str(work / "render.js")], check=True, cwd=work)
print(out)
