"""Writes assets/i18n/es.json and en.json from strings.py (sorted, UTF-8)."""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from strings import S
root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
out = os.path.join(root, "assets", "i18n")
os.makedirs(out, exist_ok=True)
for i, lang in enumerate(("es", "en")):
    data = {k: v[i] for k, v in sorted(S.items())}
    with open(os.path.join(out, lang + ".json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")
print(f"{len(S)} keys")
