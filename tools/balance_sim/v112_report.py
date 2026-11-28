"""p1.1.2 W6 report: the boss acceptance checks of docs/specs/v112/UPDATE_PROPOSAL.md section 3.8 from simulator runs.

    python tools/balance_sim/v112_report.py run   RUN.json              BY-07, BY-08, failure shares, boss clear rates
    python tools/balance_sim/v112_report.py lab   RUN.json [--matrix]   BY-01, BY-02 (per cycle, inside each window), BY-03

`lab` reads the modifier lab of every boss stage (--lab runs). With --matrix the run used tools/balance_sim/v112_candidates.py
matrix, so every regular modifier was measured in every cycle; the windows are taken from the game configuration.
"""
import json
import statistics
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CFG = json.loads((ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json").read_text(encoding="utf-8-sig"))
MODS = {m["id"]: m for m in CFG["bossModifiers"]}
BANDS = {1: (10, 25), 2: (15, 35), 3: (20, 40), 4: (25, 45), 5: (30, 50), 6: (35, 55), 7: (35, 55)}
SLACK = 5


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def cycle_of(stage):
    return (stage - 1) // 3 + 1


def run_report(data):
    logs = data["logs"]
    n = len(logs); wins = sum(1 for l in logs if l["won"])
    print(f"config {data.get('config')} sha256 {data.get('configSha256', '?')[:12]}  runs {n}  wins {wins} ({100 * wins / n:.1f}%)")
    fails = [l for l in logs if not l["won"]]
    kinds = defaultdict(int)
    for l in fails:
        kinds[l.get("failKind") or "?"] += 1
    share = {k: 100 * v / max(1, len(fails)) for k, v in kinds.items()}
    print("failures by stage kind: " + "  ".join(f"{k} {v} ({share[k]:.0f}%)" for k, v in sorted(kinds.items())))
    blocks = defaultdict(int)
    for l in fails:
        blocks[(l["failStage"] - 1) // 6] += 1
    print("failures by stage 1-6 / 7-12 / 13-18 / 19-24: " + " / ".join(str(blocks[i]) for i in range(4)))
    # Boss clear rate per modifier actually met (not lifted), and the final boss in particular.
    met = defaultdict(lambda: [0, 0])
    entered24 = cleared24 = 0
    for l in logs:
        for s in l["stages"]:
            if s.get("kind") != "boss":
                continue
            if s["stage"] == 24:
                entered24 += 1; cleared24 += 1 if s.get("cleared") else 0
            if not s.get("modifier") or s.get("nullifiedBy"):
                continue
            met[s["modifier"]][0] += 1; met[s["modifier"]][1] += 1 if s.get("cleared") else 0
    print(f"stage 24: entered {entered24}, cleared {cleared24} ({100 * cleared24 / max(1, entered24):.0f}%)")
    print("boss clear rate by modifier met (id name window: met cleared%):")
    rows = sorted(met.items(), key=lambda kv: (MODS[kv[0]]["minCycle"], kv[0]))
    for mid, (seen, ok) in rows:
        m = MODS[mid]; print(f"  {mid} {m['displayName']} {m['minCycle']}-{m['maxCycle']}: {seen} {100 * ok / seen:.0f}%")
    finals = [(mid, seen, ok) for mid, (seen, ok) in met.items() if MODS[mid]["minCycle"] == 8 and seen >= 10]
    if finals:
        rates = [100 * ok / seen for _, seen, ok in finals]
        gap = max(rates) - min(rates)
        print(f"BY-08 final pass rates (>=10 met): spread {gap:.0f} pp ({'PASS' if gap <= 25 else 'FAIL'})")
    print(f"BY-07 win rate {100 * wins / n:.1f}% ({'PASS' if abs(100 * wins / n - 30) <= 3 else 'FAIL'}); boss share of failures {share.get('boss', 0):.0f}% ({'PASS' if share.get('boss', 0) <= 50 else 'FAIL'})")


def lab_report(data, matrix):
    by = defaultdict(lambda: defaultdict(list))
    for l in data["logs"]:
        for s in l["stages"]:
            lab = s.get("lab")
            if not lab:
                continue
            c = cycle_of(s["stage"])
            for mid, v in lab.items():
                by[mid][c].append(100 * v)
    print("modifier lab, median loss % per cycle (n, share of builds losing >= 80%); * = inside the window")
    fails01, fails02 = [], []
    for mid in sorted(by, key=lambda x: (MODS[x]["minCycle"], x)):
        m = MODS[mid]; cells = []
        for c in range(1, 9):
            vals = by[mid].get(c)
            if not vals:
                cells.append("   -    "); continue
            med = statistics.median(vals); heavy = 100 * sum(1 for v in vals if v >= 80) / len(vals)
            inside = m["minCycle"] <= c <= m["maxCycle"]
            cells.append(f"{med:3.0f}{'*' if inside else ' '}({heavy:2.0f})")
            if inside and c <= 7:
                lo, hi = BANDS[c]
                if not (lo - SLACK <= med <= hi + SLACK):
                    fails01.append(f"{mid} c{c} {med:.0f}% (band {lo}-{hi})")
                if heavy > 10:
                    fails02.append(f"{mid} c{c} {heavy:.0f}% >= 80")
        print(f"  {mid} {m['displayName']:<6} {m['minCycle']}-{m['maxCycle']} " + " ".join(cells))
    finals = {mid: statistics.median(by[mid][8]) for mid in by if MODS[mid]["minCycle"] == 8 and by[mid].get(8)}
    if finals:
        lo, hi = min(finals.values()), max(finals.values())
        out = [f"{k} {v:.0f}%" for k, v in finals.items() if not (40 - SLACK <= v <= 70 + SLACK)]
        print(f"BY-03 final medians {lo:.0f}-{hi:.0f}%, max/min {hi / max(1e-9, lo):.2f} ({'PASS' if not out and hi / max(1e-9, lo) <= 1.9 else 'FAIL'}) " + ("outside: " + ", ".join(out) if out else ""))
    if matrix:
        print(f"BY-01 cells outside the band (+-{SLACK}): {len(fails01)} " + ("; ".join(fails01) if fails01 else "(PASS)"))
        print(f"BY-02 cells with more than 10% of builds losing >= 80%: {len(fails02)} " + ("; ".join(fails02) if fails02 else "(PASS)"))
    else:
        print("BY-01/BY-02 need a --matrix run (every window open); the cells above use the windows of this run only.")


def main():
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    data = load(sys.argv[2])
    if sys.argv[1] == "run":
        run_report(data)
    else:
        lab_report(data, "--matrix" in sys.argv)


if __name__ == "__main__":
    main()
