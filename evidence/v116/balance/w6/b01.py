"""W6 B01 confirmation: five tiers x 1,500 runs (seeds 5000-6499) on the round-2 curves (v116_r2.json).

Seeds 5000-5299: r1_D1/D2/D4/D5 (binC, v116_r1.json, which differs from v116_r2.json only in D3) and r2_D3 (binD);
seeds 5300-6499: c_<tier>_<first>.json (binD, v116_r2.json). Prints B01-B04, B12 and the diamond-upgrade picks.
Writes a JSON summary to argv[1] when given.
"""
import collections, json, statistics, sys
from pathlib import Path

OUT = Path("artifacts/cache/v116/w6/out")
TARGET = {"D1": 50, "D2": 40, "D3": 30, "D4": 20, "D5": 5}
TOL = {"D1": 3, "D2": 3, "D3": 3, "D4": 3, "D5": 2}
GROUP = {"straight": "straight", "scatter": "scatter", "full_house": "full_house", "all_red": "colour", "all_blue": "colour",
         "pair": "pairs", "two_pair": "pairs", "three_pair": "pairs", "four_pair": "pairs"}
# Cards whose value is gold (income, sale value, prices): the "economy" class of the granted-diamond check.
ECONOMY = {"C01", "C52", "C95", "C96", "C97", "C98", "C99", "C133", "C140"}


def files(tier):
    base = "r2_D3" if tier == "D3" else f"r1_{tier}"
    return [base] + [f"c_{tier}_{s}" for s in (5300, 5600, 5900, 6200)]


def slim(l):
    return {"seed": l["seed"], "won": l["won"], "failKind": l["failKind"], "failStage": l["failStage"],
            "stages": [(s["stage"], s["cleared"], s["kind"]) for s in l["stages"]],
            "finalLevels": l.get("finalLevels") or {}, "picks": [(d["cycle"], d.get("pick")) for d in l.get("diamondLoot", [])],
            "diamondsFinal": [(d["id"], d["origin"]) for d in l.get("diamondsFinal", [])], "merges": len(l.get("merges", []))}


def load(tier):
    logs, meta = [], []
    for name in files(tier):
        r = json.loads((OUT / (name + ".json")).read_text(encoding="utf-8-sig"))
        assert r["difficulty"] == tier and r["errors"] == 0, (name, r["difficulty"], r["errors"])
        meta.append((name, Path(r["configPath"]).name, r["configSha256"][:12], r["firstSeed"], r["seeds"], r["wins"],
                     r["plannerSelfCheck"]["mispredicted"], r["rejectedOptionalCommands"], r["rejectedShopCommands"], r["quoteMismatches"]))
        logs += [slim(l) for l in r["logs"]]
    seeds = sorted(l["seed"] for l in logs)
    assert seeds == list(range(5000, 6500)), (tier, len(seeds), seeds[:3], seeds[-3:])
    return logs, meta


def analyse(tier, logs):
    n = len(logs); wins = sum(l["won"] for l in logs); fails = [l for l in logs if not l["won"]]
    kinds = collections.Counter(l["failKind"] for l in fails)
    early = sum(1 for l in fails if l["failStage"] < 8)
    reach, clear = collections.Counter(), collections.Counter()
    for l in logs:
        for st, ok, _ in l["stages"]:
            reach[st] += 1; clear[st] += ok
    rates = {st: clear[st] / reach[st] for st in sorted(reach)}
    low = min(rates.items(), key=lambda kv: kv[1])
    lines = collections.Counter()
    for l in logs:
        if l["won"]:
            lv = l["finalLevels"]
            lines["none" if not lv else GROUP.get(max(lv.items(), key=lambda kv: kv[1])[0], "same-pip")] += 1
    # p = proportion; Wilson 95% interval for the win rate
    p = wins / n; z = 1.96; den = 1 + z * z / n; ctr = (p + z * z / (2 * n)) / den; half = z * ((p * (1 - p) / n + z * z / (4 * n * n)) ** 0.5) / den
    picks = [(c, k) for l in logs for c, k in l["picks"] if k]
    first = collections.defaultdict(list)
    for l in logs:
        ks = [k for _, k in l["picks"] if k]
        cls = "none" if not ks else ("economy" if ks[0] in ECONOMY else "other")
        first[cls].append(l["won"])
    return {
        "runs": n, "wins": wins, "winPct": 100 * p, "wilson95": [100 * (ctr - half), 100 * (ctr + half)],
        "target": TARGET[tier], "inTolerance": abs(100 * p - TARGET[tier]) <= TOL[tier],
        "failKinds": dict(kinds), "bossShareOfFailsPct": 100 * kinds["boss"] / max(1, len(fails)),
        "failBefore8Pct": 100 * early / n, "lowestStage": [low[0], 100 * low[1]],
        "clearPctByStage": {st: round(100 * r, 1) for st, r in rates.items()},
        "mainLines": dict(lines.most_common()), "samePipPct": 100 * lines["same-pip"] / max(1, wins),
        "diamondPicks": len(picks), "economyPicks": sum(1 for _, k in picks if k in ECONOMY),
        "economyPicksByCycle": {c: f"{sum(1 for cc, k in picks if cc == c and k in ECONOMY)}/{sum(1 for cc, _ in picks if cc == c)}" for c in sorted({c for c, _ in picks})},
        "topPicks": collections.Counter(k for _, k in picks).most_common(12),
        "winPctByFirstPick": {k: [len(v), round(100 * sum(v) / len(v), 1)] for k, v in sorted(first.items())},
        "mergedRunsPct": 100 * sum(1 for l in logs if l["merges"]) / n,
        "wonWithMergePct": 100 * sum(1 for l in logs if l["won"] and l["merges"]) / max(1, wins),
    }


def main():
    out = {}
    for tier in ("D1", "D2", "D3", "D4", "D5"):
        logs, meta = load(tier)
        a = analyse(tier, logs); a["files"] = meta; out[tier] = a
        print(f"== {tier}: {a['wins']}/{a['runs']} = {a['winPct']:.1f}% (95% {a['wilson95'][0]:.1f}-{a['wilson95'][1]:.1f}) target {a['target']} -> {'in' if a['inTolerance'] else 'OUT OF'} tolerance")
        for m in meta:
            print("   ", m)
        print(f"   fails {a['failKinds']} boss share {a['bossShareOfFailsPct']:.1f}%  fail before stage 8 {a['failBefore8Pct']:.1f}%  lowest stage {a['lowestStage'][0]} {a['lowestStage'][1]:.1f}%")
        print(f"   main lines of winning runs {a['mainLines']} same-pip {a['samePipPct']:.1f}%")
        print(f"   diamond picks {a['diamondPicks']} economy {a['economyPicks']} by cycle {a['economyPicksByCycle']}")
        print(f"   top picks {a['topPicks']}")
        print(f"   win% by first diamond pick {a['winPctByFirstPick']}  runs with a merge {a['mergedRunsPct']:.1f}%  wins with a merge {a['wonWithMergePct']:.1f}%")
    if len(sys.argv) > 1:
        Path(sys.argv[1]).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


main()
