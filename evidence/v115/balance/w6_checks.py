"""W6 acceptance numbers from BalanceSim run JSONs (UPDATE_PLAN V115-B01..B04).

python w6_checks.py run1.json [run2.json ...]
Prints, per run: tier, runs, win %, the B01 band, boss share of failures (B02), share of runs failing by stage 8 (B03),
lowest single-stage pass rate and its stage (B04), and failures by 4-stage block.
"""
import json
import sys

BANDS = {"D1": (46, 54), "D2": (36, 44), "D3": (26, 34), "D4": (16, 24), "D5": (3, 8)}
FLOOR = {"D1": 75, "D2": 75, "D3": 75, "D4": 75, "D5": 60}


def check(path, pooled=None):
    if pooled:
        parts = [json.load(open(p, encoding="utf-8")) for p in pooled]
        tiers = {p.get("difficulty") for p in parts}
        if len(tiers) != 1:
            raise ValueError("pooled runs of different tiers")
        if len({p.get("configSha256") for p in parts}) != 1:
            raise ValueError("pooled runs of different configurations")
        seeds = [l["seed"] for p in parts for l in p["logs"]]
        if len(seeds) != len(set(seeds)):
            raise ValueError("pooled runs share seeds")
        d = {"logs": [l for p in parts for l in p["logs"]], "difficulty": tiers.pop(),
             "errors": sum(p.get("errors", 0) for p in parts),
             "plannerSelfCheck": {k: sum(p["plannerSelfCheck"][k] for p in parts) for k in ("predicted", "mispredicted")}}
        path = " + ".join(pooled)
    else:
        d = json.load(open(path, encoding="utf-8"))
    logs = d["logs"]
    tier = d.get("difficulty") or "?"
    n = len(logs)
    wins = sum(1 for l in logs if l["won"])
    losses = [l for l in logs if not l["won"]]
    boss = sum(1 for l in losses if l.get("failKind") == "boss")
    early = sum(1 for l in losses if 0 < l["failStage"] <= 8)
    reached = [0] * 25
    failed = [0] * 25
    for l in logs:
        last = 24 if l["won"] else l["failStage"]
        for s in range(1, last + 1):
            reached[s] += 1
        if not l["won"]:
            failed[l["failStage"]] += 1
    rates = [(100.0 * (reached[s] - failed[s]) / reached[s], s) for s in range(1, 25) if reached[s]]
    low, low_stage = min(rates)
    blocks = [sum(failed[s] for s in range(b, b + 4)) for b in range(1, 25, 4)]
    lo, hi = BANDS.get(tier, (0, 100))
    win = 100.0 * wins / n
    errors = d.get("errors", 0)
    self_check = d.get("plannerSelfCheck")
    print(f"{path}\n  tier {tier}  runs {n}  win {win:.1f}% (band {lo}-{hi}: {'ok' if lo <= win <= hi else 'OUT'})"
          f"  errors {errors}  self-check {json.dumps(self_check)[:120]}")
    print(f"  B02 boss share of failures {100.0 * boss / max(1, len(losses)):.0f}% ({boss}/{len(losses)}; limit 50)"
          f"  B03 failed by stage 8 {100.0 * early / n:.1f}% (limit 10, D1-D4)"
          f"  B04 lowest stage pass {low:.0f}% at stage {low_stage} (floor {FLOOR.get(tier, 0)})")
    print("  failures by block 1-4..21-24:", blocks)
    print("  pass % by stage:", " ".join(f"{s}:{r:.0f}" for r, s in rates))


if __name__ == "__main__":
    if sys.argv[1] == "--pool":
        check(None, sys.argv[2:])
    else:
        for p in sys.argv[1:]:
            check(p)
