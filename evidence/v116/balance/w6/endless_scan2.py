"""W6 endless calibration, step 2: the two pure-geometric candidates on every saved won state (B10 asks for >= 300 won
runs per tier: D1 327, D3 324).

Scan 1 (endless_scan1.py, 60-state subsets) passed B10 with all four candidates, but their tails were short (p90 5-7);
DEV_PLAN Q11 (user: "按推荐") aims at median 3, top 10% at 8 groups, nobody past 15. The pure geometric curve (q = 1) had
the steadiest per-group pass rate (about 80% in D1) and the longest tail, so step 2 runs g = 4.0 (as in scan 1) and the
gentler g = 3.5, both q = 1.0. Candidates change only `endless` of v116_r2.json (the won states' config).
Usage: python evidence/v116/balance/w6/endless_scan2.py   (writes the new candidate into artifacts/cache/v116/w6/)
"""
import json
from pathlib import Path

W6 = Path("artifacts/cache/v116/w6")
base = json.loads((W6 / "v116_r2.json").read_text(encoding="utf-8-sig"))
for name, g, q in (("e350q100", 350, 100), ("e400q100", 400, 100)):
    path = W6 / f"v116_r2_{name}.json"
    c = json.loads(json.dumps(base)); c["endless"]["growth100"], c["endless"]["growthStep100"] = g, q
    text = json.dumps(c, indent=1, ensure_ascii=False) + "\n"
    if path.exists():
        assert path.read_text(encoding="utf-8") == text, f"{path} differs from what scan 1 wrote"
        print("unchanged", path)
    else:
        path.write_text(text, encoding="utf-8"); print("wrote", path)
