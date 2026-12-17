"""W6 step 3 follow-up 2 for B06 (W6_CALIBRATION.md, "跟进 2"), queues O and P (binE, configs not adopted).

1. Red with all_red starting at level 2 (v116_r2_red2.json), tier D3, seeds 5300-5599 (s_red2_D3_5300), beside the standard
   set on the same seeds (c_D3_5300); pooled with s_red2_D3 (5000-5299) against r2_D3 + c_D3_5300 and the 1,500-run standard.
2. Crowd with a card at the start: 观众席 C147 (D1, D3; v116_r2_crowdC147.json) or 板凳深度 C70 (D3; v116_r2_crowdC70.json),
   seeds 5000-5299, beside the crowd set as configured and the standard set.
   Holding the card a set starts with counts toward "holds a card it points to" by itself, so the other two cards are
   reported separately, with how often the gift is still held at the end.
Writes a JSON summary to argv[1] when given.
"""
import json, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import b05_sets as b  # noqa: E402
import b06_followup as f  # noqa: E402

CROWD = b.POINTS["crowd"][1]


def std1500(tier):
    logs = f.load_any(b.standard_file(tier), tier, b.SEEDS)[0]
    for first in (5300, 5600, 5900, 6200):
        logs += f.load_any(f"c_{tier}_{first}", tier, range(first, first + 300))[0]
    return logs


def crowd_row(logs, gift=None):
    a = f.basic(logs)
    a["holdingAny"] = f.holding(logs, CROWD)
    if gift:
        a["holdingOthers"] = f.holding(logs, CROWD - {gift})
        won = [l for l in logs if l["won"]]
        a["giftHeldAtEndAllPct"] = f.pct(sum(1 for l in logs if gift in b.cards(l)), len(logs))
        a["giftHeldAtEndWonPct"] = f.pct(sum(1 for l in won if gift in b.cards(l)), len(won))
        a["startCards"] = sorted({c for l in logs for c in (l.get("startCards") or [])})
    return a


def main():
    out = {}
    # 1. red2, D3
    std_a = f.load_any("c_D3_5300", "D3", range(5300, 5600))
    red_b = f.load_any("s_red2_D3_5300", "D3", range(5300, 5600))
    red_a = f.load_any("s_red2_D3", "D3", range(5000, 5300))
    std_0 = f.load_any("r2_D3", "D3", range(5000, 5300))
    s1500 = std1500("D3")
    rows = {"std_5300": std_a[0], "red2_5300": red_b[0], "std_600": std_0[0] + std_a[0], "red2_600": red_a[0] + red_b[0], "std_1500": s1500}
    print("== red2 D3")
    for key, logs in rows.items():
        a = f.basic(logs); a["all_red"] = f.colour_measures(logs, "all_red"); a["proRed"] = f.holding(logs, f.PRO_RED)
        out["red2_D3_" + key] = a
        m = a["all_red"]
        print(f"  {key:10s} {a['wins']}/{a['runs']} = {a['winPct']}%  fail<8 {a['failBefore8Pct']}%  all_red line {m['lineStrictPct']}%  gained (won) {m['meanLevelsGainedWon']}"
              f"  runs gaining >=1 {m['runsGainingAtLeast1Pct']}%  pro-red held {a['proRed']['winsHoldingPct']}%")
    for meta in (std_a[1], red_b[1]):
        print("   ", meta)
    r, s = out["red2_D3_red2_600"], out["red2_D3_std_1500"]
    out["red2_D3_600_B05"] = abs(r["winPct"] - 30) <= 7 and r["failBefore8Pct"] <= 12
    out["red2_D3_5300_B05"] = abs(out["red2_D3_red2_5300"]["winPct"] - 30) <= 7
    out["red2_D3_600_vs_1500_winZ"] = f.z2(r["wins"], r["runs"], s["wins"], s["runs"])
    out["red2_D3_600_vs_1500_lineZ"] = f.z2(round(r["all_red"]["lineStrictPct"] * r["wins"] / 100), r["wins"],
                                            round(s["all_red"]["lineStrictPct"] * s["wins"] / 100), s["wins"])
    print(f"  B05 (600) {out['red2_D3_600_B05']}, B05 (5300 only) {out['red2_D3_5300_B05']}, vs 1500 z: win {out['red2_D3_600_vs_1500_winZ']}, all_red line {out['red2_D3_600_vs_1500_lineZ']}")

    # 2. crowd with a starting card
    # s_crowdC70_D1 came from queue Q (12-16 19:31 - 22:26), after the user's decision of 2026-12-17 was conditioned on it.
    for tier, runs in (("D1", (("crowdC147", "C147"), ("crowdC70", "C70"))), ("D3", (("crowdC147", "C147"), ("crowdC70", "C70")))):
        print(f"== crowd {tier}")
        std_logs, _ = f.load_any(b.standard_file(tier), tier, b.SEEDS)
        base_logs, _ = f.load_any(f"s_crowd_{tier}", tier, b.SEEDS)
        s15 = std1500(tier)
        rows = [("std", std_logs, None), ("std_1500", s15, None), ("crowd", base_logs, None)]
        for name, gift in runs:
            logs, meta = f.load_any(f"s_{name}_{tier}", tier, b.SEEDS)
            rows.append((name, logs, gift))
            print("   ", meta)
        for key, logs, gift in rows:
            a = crowd_row(logs, gift)
            if key.startswith("crowd"):
                goal, tol = b.B05[tier]
                a["B05_win"] = abs(a["winPct"] - goal) <= tol
                a["B05_early"] = a["failBefore8Pct"] <= 12
                if tier == "D1":
                    a["B07_cap60"] = a["winPct"] <= 60
                ref = out[f"crowd_{tier}_std_1500"]["holdingAny"]
                a["holdingAnyVs1500Z"] = f.z2(a["holdingAny"]["winsHolding"], a["holdingAny"]["wins"], ref["winsHolding"], ref["wins"])
                if gift:
                    others_ref = f.holding(s15, CROWD - {gift})
                    a["holdingOthersStd1500Pct"] = others_ref["winsHoldingPct"]
                    a["holdingOthersVs1500Z"] = f.z2(a["holdingOthers"]["winsHolding"], a["holdingOthers"]["wins"], others_ref["winsHolding"], others_ref["wins"])
            out[f"crowd_{tier}_{key}"] = a
            line = (f"  {key:10s} {a['wins']}/{a['runs']} = {a['winPct']}%  fail<8 {a['failBefore8Pct']}%  wins holding any {a['holdingAny']['winsHoldingPct']}% "
                    f"{a['holdingAny']['perCardWonPct']}")
            if gift:
                line += (f"\n             start {a['startCards']}; gift held at end {a['giftHeldAtEndAllPct']}% (all) / {a['giftHeldAtEndWonPct']}% (won);"
                         f" wins holding the other two {a['holdingOthers']['winsHoldingPct']}% (std 1500 {a['holdingOthersStd1500Pct']}%, z {a['holdingOthersVs1500Z']})")
            if "holdingAnyVs1500Z" in a:
                line += f"\n             any vs std 1500 z {a['holdingAnyVs1500Z']}; " + " ".join(f"{k}={'ok' if v else 'FAIL'}" for k, v in a.items() if k.startswith("B0") and isinstance(v, bool))
            print(line)
    if len(sys.argv) > 1:
        Path(sys.argv[1]).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
