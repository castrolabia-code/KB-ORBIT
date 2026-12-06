"""Make static font instances from the Google Fonts variable fonts (SIL OFL).

Usage: python3 scripts/brochure/make_fonts.py <dir-with-Sora.ttf,Inter.ttf,JetBrainsMono.ttf> <out-dir>
Variable fonts end up as Type 3 glyphs in Chromium PDFs; static instances embed cleanly.
"""
import sys
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

src, out = Path(sys.argv[1]), Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)
for fam, weights in {"Sora": [300, 400, 500, 600, 700, 800], "Inter": [400, 500, 600, 700], "JetBrainsMono": [400, 500]}.items():
    for w in weights:
        f = TTFont(src / f"{fam}.ttf")
        axes = {"wght": w}
        if "opsz" in [a.axisTag for a in f["fvar"].axes]:
            axes["opsz"] = 14
        instancer.instantiateVariableFont(f, axes, inplace=True)
        f.save(out / f"{fam}-{w}.ttf")
