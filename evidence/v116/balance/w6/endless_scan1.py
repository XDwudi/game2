"""W6 endless calibration, scan 1 (B10, B11): candidate configs and 60-state subsets of the won states.

The won states (artifacts/cache/v116/w6/won_D1, won_D3; binF run --dump-won on v116_r2.json) only accept a config whose
content outside `endless` equals v116_r2.json, so every candidate is v116_r2.json with only `endless` changed (written the
way tools/balance_sim's README describes: json.load, change `endless`, json.dump).
Subsets: every 5th state by seed, the first 60 of them, per tier (the same subset for every candidate).
Usage: python evidence/v116/balance/w6/endless_scan1.py   (writes into artifacts/cache/v116/w6/)
"""
import json, shutil
from pathlib import Path

W6 = Path("artifacts/cache/v116/w6")
BASE = W6 / "v116_r2.json"
# (name, growth100, growthStep100): g x 100 and q x 100. The current values are 200 / 110.
CANDIDATES = [("e300q120", 300, 120), ("e350q110", 350, 110), ("e250q135", 250, 135), ("e400q100", 400, 100)]


def main():
    base = json.loads(BASE.read_text(encoding="utf-8-sig"))
    for name, g, q in CANDIDATES:
        c = json.loads(json.dumps(base))
        c["endless"]["growth100"], c["endless"]["growthStep100"] = g, q
        (W6 / f"v116_r2_{name}.json").write_text(json.dumps(c, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        print("wrote", W6 / f"v116_r2_{name}.json")
    for tier in ("D1", "D3"):
        files = sorted((W6 / f"won_{tier}").glob("won_*.json"), key=lambda p: int(p.stem.split("_")[1]))
        pick = files[::5][:60]
        out = W6 / f"won_{tier}_s60"
        out.mkdir(exist_ok=True)
        for p in pick:
            shutil.copy2(p, out / p.name)
        print(tier, len(files), "states ->", len(pick), "in", out, "seeds", pick[0].stem, "...", pick[-1].stem)


main()
