"""W6 step 3 follow-up for B06 (W6_CALIBRATION.md, "第 3 步"), queues M and N.

1. Red set with all_red starting at level 2 (s_red2_<tier>, config v116_r2_red2.json, experiment only) beside the red set as
   configured (s_red_<tier>) and the standard set, seeds 5000-5299, tiers D1 and D3.
2. Crowd set, tier D3, pooled over seeds 5000-5599 (s_crowd_D3 + s_crowd_D3_5300) against the standard set on the same seeds
   (r2_D3 + c_D3_5300).

The main line of b05_sets.py takes the highest final level and breaks ties by dictionary order, so a colour that starts at
level 2 can become the "main line" of a run that never raised it. This script adds measures that do not depend on the
starting level: a strict main line (the colour's level above every other hand's) and levels gained during the run
(final minus start). Blue (all_blue starts at 2 in the configured set) is re-measured the same way.
Writes a JSON summary to argv[1] when given.
"""
import json, math, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import b05_sets as b  # noqa: E402

CFG = Path("artifacts/cache/v116/w6/v116_r2.json")
# Cards whose effect rewards red dice (description read 2026-12-16). The 16-card list of the first round (name or short
# text containing 红) also holds anti-red and mixed cards (C02, C56, C18, C45, C104, C105, C153); it is reported for continuity.
PRO_RED = {"C03", "C15", "C24", "C25", "C26", "C57", "C69", "C73", "C146"}
PRO_BLUE_LINE = "all_blue"


def red16():
    cs = json.loads(CFG.read_text(encoding="utf-8-sig"))["controllers"]
    ids = {x["id"] for x in cs if "红" in (x.get("displayName") or "") + (x.get("shortText") or "")}
    assert len(ids) == 16, sorted(ids)
    return ids


def load_any(name, tier, seeds):
    r = json.loads((b.OUT / (name + ".json")).read_text(encoding="utf-8-sig"))
    assert r["difficulty"] == tier and r["errors"] == 0, (name, r["errors"])
    logs = [l for l in r["logs"] if l["seed"] in set(seeds)]
    assert sorted(l["seed"] for l in logs) == list(seeds), (name, len(logs))
    meta = {"file": name, "config": Path(r["configPath"]).name, "configSha256": r["configSha256"][:12], "startSet": r.get("startSet"),
            "mispredicted": r["plannerSelfCheck"]["mispredicted"], "rejectedOptional": r["rejectedOptionalCommands"],
            "rejectedShop": r["rejectedShopCommands"], "quoteMismatches": r["quoteMismatches"], "rollMismatches": r.get("rollMismatches")}
    return logs, meta


def pct(k, n):
    return round(100 * k / max(1, n), 1)


def z2(k1, n1, k2, n2):
    """Two-proportion z statistic (pooled); |z| >= 1.96 is the usual 5% two-sided line."""
    p = (k1 + k2) / (n1 + n2)
    se = math.sqrt(p * (1 - p) * (1 / n1 + 1 / n2)) if 0 < p < 1 else 0
    return round((k1 / n1 - k2 / n2) / se, 2) if se else 0.0


def colour_measures(logs, colour):
    won = [l for l in logs if l["won"]]

    def strict(l):
        lv = l.get("finalLevels") or {}
        c = lv.get(colour, 0)
        return c > 0 and all(c > v for k, v in lv.items() if k != colour)

    def raw_gain(l):  # a hand or colour missing from the levels is at level 1
        start = (l.get("startColorLevels") or {}).get(colour, 1)
        return (l.get("finalLevels") or {}).get(colour, 1) - start

    return {
        "lineTiesByOrderPct": pct(sum(1 for l in won if b.line(l) == colour), len(won)),
        "lineStrictPct": pct(sum(1 for l in won if strict(l)), len(won)),
        "meanFinalLevelWon": round(sum((l.get("finalLevels") or {}).get(colour, 1) for l in won) / max(1, len(won)), 2),
        "meanLevelsGainedWon": round(sum(raw_gain(l) for l in won) / max(1, len(won)), 2),
        "meanLevelsGainedAll": round(sum(raw_gain(l) for l in logs) / max(1, len(logs)), 2),
        "runsGainingAtLeast1Pct": pct(sum(1 for l in logs if raw_gain(l) >= 1), len(logs)),
        "wonRunsGainingAtLeast2Pct": pct(sum(1 for l in won if raw_gain(l) >= 2), len(won)),
    }


def basic(logs):
    won = [l for l in logs if l["won"]]
    early = sum(1 for l in logs if not l["won"] and l["failStage"] < 8)
    return {"runs": len(logs), "wins": len(won), "winPct": pct(len(won), len(logs)), "failBefore8Pct": pct(early, len(logs))}


def holding(logs, ids):
    won = [l for l in logs if l["won"]]
    k = sum(1 for l in won if b.cards(l) & ids)
    per = {c: pct(sum(1 for l in won if c in b.cards(l)), len(won)) for c in sorted(ids)}
    return {"wins": len(won), "winsHolding": k, "winsHoldingPct": pct(k, len(won)), "perCardWonPct": per}


def main():
    out = {"proRed": sorted(PRO_RED), "red16": sorted(red16())}
    r16 = set(out["red16"])
    print("pro-red cards", out["proRed"])
    for tier in ("D1", "D3"):
        seeds = b.SEEDS
        runs = {"std": load_any(b.standard_file(tier), tier, seeds), "red": load_any(f"s_red_{tier}", tier, seeds),
                "red2": load_any(f"s_red2_{tier}", tier, seeds), "blue": load_any(f"s_blue_{tier}", tier, seeds)}
        goal, tol = b.B05[tier]
        print(f"== {tier}")
        for key in ("std", "red", "red2", "blue"):
            logs, meta = runs[key]
            a = basic(logs)
            a["files"] = meta
            a["all_red"] = colour_measures(logs, "all_red")
            a["all_blue"] = colour_measures(logs, "all_blue")
            a["proRed"] = holding(logs, PRO_RED)
            a["red16"] = holding(logs, r16)
            a["startColorLevels"] = sorted({json.dumps(l.get("startColorLevels") or {}, sort_keys=True) for l in logs})
            if key != "std":
                a["B05_win"] = abs(a["winPct"] - goal) <= tol
                a["B05_early"] = a["failBefore8Pct"] <= 12
                if tier == "D1":
                    a["B07_cap60"] = a["winPct"] <= 60
            out[f"{key}_{tier}"] = a
            col = "all_blue" if key == "blue" else "all_red"
            m = a[col]
            print(f"  {key:5s} {a['wins']}/{a['runs']} = {a['winPct']}%  fail<8 {a['failBefore8Pct']}%  start {a['startColorLevels']}  {meta['config']} {meta['configSha256']}")
            print(f"        {col}: line(ties by order) {m['lineTiesByOrderPct']}%  strict {m['lineStrictPct']}%  final lv (won) {m['meanFinalLevelWon']}"
                  f"  gained (won/all) {m['meanLevelsGainedWon']}/{m['meanLevelsGainedAll']}  runs gaining >=1 {m['runsGainingAtLeast1Pct']}%  won gaining >=2 {m['wonRunsGainingAtLeast2Pct']}%")
            if key != "blue":
                print(f"        wins holding pro-red {a['proRed']['winsHoldingPct']}%  red16 {a['red16']['winsHoldingPct']}%  per card {a['proRed']['perCardWonPct']}")
            flags = " ".join(f"{k}={'ok' if v else 'FAIL'}" for k, v in a.items() if k.startswith("B0") and isinstance(v, bool))
            if flags:
                print(f"        {flags}")
        s, r1, r2 = out[f"std_{tier}"], out[f"red_{tier}"], out[f"red2_{tier}"]
        out[f"red2_vs_red_{tier}_winZ"] = z2(r2["wins"], 300, r1["wins"], 300)
        out[f"red2_vs_std_{tier}_winZ"] = z2(r2["wins"], 300, s["wins"], 300)
        out[f"red2_vs_std_{tier}_proRedZ"] = z2(r2["proRed"]["winsHolding"], r2["wins"], s["proRed"]["winsHolding"], s["wins"])
        print(f"  z: red2-red win {out[f'red2_vs_red_{tier}_winZ']}, red2-std win {out[f'red2_vs_std_{tier}_winZ']}, red2-std pro-red holding {out[f'red2_vs_std_{tier}_proRedZ']}")

    # Crowd, D3, 600 seeds.
    s1, ms1 = load_any("r2_D3", "D3", range(5000, 5300))
    s2, ms2 = load_any("c_D3_5300", "D3", range(5300, 5600))
    c1, mc1 = load_any("s_crowd_D3", "D3", range(5000, 5300))
    c2, mc2 = load_any("s_crowd_D3_5300", "D3", range(5300, 5600))
    ids = b.POINTS["crowd"][1]
    res = {}
    for key, logs, metas in (("std", s1 + s2, [ms1, ms2]), ("crowd", c1 + c2, [mc1, mc2]),
                             ("std_5300", s2, [ms2]), ("crowd_5300", c2, [mc2])):
        a = basic(logs); a.update(holding(logs, ids)); a["files"] = metas
        res[key] = a
        print(f"== crowd D3 {key}: {a['wins']}/{a['runs']} = {a['winPct']}%  fail<8 {a['failBefore8Pct']}%  wins holding {a['winsHolding']} = {a['winsHoldingPct']}%  per card {a['perCardWonPct']}  "
              + "; ".join(f"{m['file']} {m['config']} {m['configSha256']}" for m in metas))
    res["holdingZ"] = z2(res["crowd"]["winsHolding"], res["crowd"]["wins"], res["std"]["winsHolding"], res["std"]["wins"])
    res["winZ"] = z2(res["crowd"]["wins"], 600, res["std"]["wins"], 600)
    res["B05_win"] = abs(res["crowd"]["winPct"] - 30) <= 7
    res["B05_early"] = res["crowd"]["failBefore8Pct"] <= 12
    res["B06"] = res["crowd"]["winsHoldingPct"] > res["std"]["winsHoldingPct"]
    print(f"   holding z {res['holdingZ']}, win z {res['winZ']}, B05 win {res['B05_win']}, early {res['B05_early']}, B06 {res['B06']}")
    out["crowd_D3_600"] = res

    # The standard set over the 1,500 seeds of the B01 confirmation (5000-6499; W6 round 2), as a steadier reference.
    for tier in ("D1", "D3"):
        logs = load_any(b.standard_file(tier), tier, b.SEEDS)[0]
        for first in (5300, 5600, 5900, 6200):
            logs += load_any(f"c_{tier}_{first}", tier, range(first, first + 300))[0]
        a = basic(logs)
        a["all_red"] = colour_measures(logs, "all_red")
        a["proRed"] = holding(logs, PRO_RED)
        a["crowdCards"] = holding(logs, ids)
        a["eliteCards"] = holding(logs, b.POINTS["elite"][1])
        a["blueCards"] = holding(logs, b.BLUE_CARDS)
        a["mainLinesPct"] = b.analyse(logs)["mainLinesPct"]
        out[f"std1500_{tier}"] = a
        print(f"   std 1500 {tier} for the round-1 sets: elite cards held {a['eliteCards']['winsHoldingPct']}%, blue cards held {a['blueCards']['winsHoldingPct']}%, lines {a['mainLinesPct']}")
        m = a["all_red"]
        print(f"== std 1500 {tier}: {a['wins']}/{a['runs']} = {a['winPct']}%  fail<8 {a['failBefore8Pct']}%  all_red line {m['lineStrictPct']}%  gained (won) {m['meanLevelsGainedWon']}"
              f"  runs gaining >=1 {m['runsGainingAtLeast1Pct']}%  pro-red held {a['proRed']['winsHoldingPct']}%  crowd cards held {a['crowdCards']['winsHoldingPct']}% {a['crowdCards']['perCardWonPct']}")
        r2 = out[f"red2_{tier}"]
        print(f"   red2 vs std1500 z: win {z2(r2['wins'], 300, a['wins'], a['runs'])}, all_red line "
              f"{z2(round(r2['all_red']['lineStrictPct'] * r2['wins'] / 100), r2['wins'], round(m['lineStrictPct'] * a['wins'] / 100), a['wins'])}")
        if tier == "D3":
            print(f"   crowd(600) vs std1500 z: holding {z2(res['crowd']['winsHolding'], res['crowd']['wins'], a['crowdCards']['winsHolding'], a['wins'])}")
    if len(sys.argv) > 1:
        Path(sys.argv[1]).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
