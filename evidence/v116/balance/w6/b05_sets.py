"""W6 step 3: starting sets (DEV_PLAN section 10, B05-B07) on the final main-line curve (v116_r2.json = P0Config p1.1.6).

Each set: tiers D1 and D3, seeds 5000-5299 (s_<set>_<tier>.json, binE = 4f23fdb5a). The standard set on the same seeds:
r1_D1.json (binC; v116_r1.json differs from v116_r2.json only in D3) and r2_D3.json (binD). W5B_NOTES section 8 showed the
binE standard set equal to binD run by run, and binC equal to binD.

B05: D1 50 +- 8, D3 30 +- 7; failures before stage 8 at most 12% of runs.
B06: the archetype a set points to is more common among its winning runs than among the standard set's; ladder's
     straight main line at least 15% (report if not).
B07: D1 at most 60% for every set; how often the card a set starts with is still held at the end.
Writes a JSON summary to argv[1] when given.
"""
import collections, json, sys
from pathlib import Path

OUT = Path("artifacts/cache/v116/w6/out")
SEEDS = list(range(5000, 5300))
B05 = {"D1": (50, 8), "D3": (30, 7)}
GROUP = {"straight": "straight", "scatter": "scatter", "full_house": "full_house", "all_red": "all_red", "all_blue": "all_blue",
         "pair": "pairs", "two_pair": "pairs", "three_pair": "pairs", "four_pair": "pairs"}
# DEV_PLAN 5.2, "指向的流派": a main line (by the highest hand level at the end) or cards held at the end of a winning run.
POINTS = {
    "red": ("line", {"all_red"}),
    "blue": ("line", {"all_blue"}),
    "ladder": ("line", {"straight", "scatter"}),
    "elite": ("cards", {"C103", "C149", "C157"}),   # 精兵简政, 单刀赴会, 宁缺毋滥
    "crowd": ("cards", {"C147", "C70", "C71"}),     # 观众席, 板凳深度, 幕后推手
}
BLUE_CARDS = {"C02", "C92"}  # 蓝色疯狂, 纯色主义 (reported beside blue's line)


def standard_file(tier):
    return "r1_D1" if tier == "D1" else "r2_D3"


def load(name, tier, start_set):
    r = json.loads((OUT / (name + ".json")).read_text(encoding="utf-8-sig"))
    assert r["difficulty"] == tier and r["errors"] == 0, (name, r["errors"])
    assert r.get("startSet", "std") in (start_set, None) or start_set == "std", (name, r.get("startSet"))
    logs = [l for l in r["logs"] if l["seed"] in set(SEEDS)]
    assert sorted(l["seed"] for l in logs) == SEEDS, (name, len(logs))
    meta = {"file": name, "config": Path(r["configPath"]).name, "configSha256": r["configSha256"][:12], "startSet": r.get("startSet"),
            "mispredicted": r["plannerSelfCheck"]["mispredicted"], "rejectedOptional": r["rejectedOptionalCommands"],
            "rejectedShop": r["rejectedShopCommands"], "quoteMismatches": r["quoteMismatches"], "rollMismatches": r.get("rollMismatches")}
    return logs, meta


def line(l):
    lv = l.get("finalLevels") or {}
    return "none" if not lv else GROUP.get(max(lv.items(), key=lambda kv: kv[1])[0], "same-pip")


def cards(l):
    return {c["id"] for c in l.get("finalBuild") or []}


def analyse(logs):
    n = len(logs); won = [l for l in logs if l["won"]]; fails = [l for l in logs if not l["won"]]
    lines = collections.Counter(line(l) for l in won)
    early = sum(1 for l in fails if l["failStage"] < 8)
    out = {"runs": n, "wins": len(won), "winPct": 100 * len(won) / n, "failBefore8Pct": 100 * early / n,
           "failKinds": dict(collections.Counter(l["failKind"] for l in fails)),
           "mainLinesPct": {k: round(100 * v / max(1, len(won)), 1) for k, v in lines.most_common()}}
    for key, ids in (("elite", POINTS["elite"][1]), ("crowd", POINTS["crowd"][1]), ("blue", BLUE_CARDS)):
        out["winsHolding_" + key + "Pct"] = round(100 * sum(1 for l in won if cards(l) & ids) / max(1, len(won)), 1)
    starts = collections.Counter(c for l in logs for c in l.get("startCards") or [])
    for cid in starts:
        out["startCard_" + cid] = {"heldAtEndAllPct": round(100 * sum(1 for l in logs if cid in cards(l)) / n, 1),
                                   "heldAtEndWonPct": round(100 * sum(1 for l in won if cid in cards(l)) / max(1, len(won)), 1)}
    return out


def pointed(set_id, a):
    kind, ids = POINTS[set_id]
    if kind == "line":
        return round(sum(a["mainLinesPct"].get(k, 0) for k in ids), 1)
    return a["winsHolding_" + set_id + "Pct"]


def main():
    out = {}
    for tier in ("D1", "D3"):
        std_logs, std_meta = load(standard_file(tier), tier, "std")
        std = analyse(std_logs); std["files"] = std_meta; out["std_" + tier] = std
        print(f"== {tier} std: {std['wins']}/{std['runs']} = {std['winPct']:.1f}%  fail<8 {std['failBefore8Pct']:.1f}%  lines {std['mainLinesPct']}")
        print(f"   wins holding elite cards {std['winsHolding_elitePct']}%, crowd cards {std['winsHolding_crowdPct']}%, blue cards {std['winsHolding_bluePct']}%")
        for set_id in ("red", "blue", "ladder", "elite", "crowd"):
            logs, meta = load(f"s_{set_id}_{tier}", tier, set_id)
            a = analyse(logs); a["files"] = meta
            goal, tol = B05[tier]
            a["B05_win"] = abs(a["winPct"] - goal) <= tol
            a["B05_early"] = a["failBefore8Pct"] <= 12
            a["B06_pointed"] = pointed(set_id, a); a["B06_pointedStd"] = pointed(set_id, std); a["B06"] = a["B06_pointed"] > a["B06_pointedStd"]
            if set_id == "ladder":
                a["B06_straightPct"] = a["mainLinesPct"].get("straight", 0); a["B06_straight15"] = a["B06_straightPct"] >= 15
            if tier == "D1":
                a["B07_cap60"] = a["winPct"] <= 60
            out[f"{set_id}_{tier}"] = a
            flags = " ".join(f"{k}={'ok' if v else 'FAIL'}" for k, v in a.items() if k.startswith("B0") and isinstance(v, bool))
            print(f"   {set_id:6s} {a['wins']}/{a['runs']} = {a['winPct']:.1f}%  fail<8 {a['failBefore8Pct']:.1f}%  pointed {a['B06_pointed']} vs std {a['B06_pointedStd']}  {flags}")
            print(f"          lines {a['mainLinesPct']}  fails {a['failKinds']}  meta {meta}")
            for k, v in a.items():
                if k.startswith("startCard_"):
                    print(f"          {k}: {v}")
            if set_id == "blue":
                print(f"          wins holding 蓝色疯狂/纯色主义 {a['winsHolding_bluePct']}% (std {std['winsHolding_bluePct']}%)")
    if len(sys.argv) > 1:
        Path(sys.argv[1]).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":  # b06_followup.py imports the helpers
    main()
