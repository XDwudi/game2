"""W0B 正确性检查。结果写到 selfcheck_results.json。

1. 计分对拍：本目录 opening_sets_dp.Rules.score 与 tools/v115_golden.py 的 score()（独立参考实现）
   a) 随机 5,000 手无卡提交（1–8 颗、每颗随机 6 面表、随机朝上面、剩余投掷 0–2、一半随机牌型 / 颜色等级）；
   b) 随机 2,000 手带开局效果（简单顺子 C29 ×1–3、顺水推舟 C83、精兵简政 C103 及其组合、随机永久骰数）；
   c) results.json 各行 EV 求解器实际计分过的每一手（scored_hands.json）。
2. 动态规划机器复现旧脚本：把旧规则 p111 / p110 的计分函数（opening_dp_orig_copy.score）接到新求解器上，
   5 颗标准骰的期望分与最终手牌分布须与旧脚本 Solver 完全相等（精确分数）。
3. 手算：1 颗标准骰 1 投 / 2 投；全部骰子六面相同（确定值）。
4. 独立暴力枚举（按有序结果、逐颗骰位掩码，不共用无序组合与子集代码）对比 3 颗混合骰的小例子。
"""
import itertools
import json
import random
import sys
import time
from fractions import Fraction
from functools import lru_cache
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import opening_sets_dp as dp  # noqa: E402
import opening_dp_orig_copy as old  # noqa: E402

sys.path.insert(0, str(dp.ROOT / "tools"))
import v115_golden as golden  # noqa: E402

HAND_IDS = ["pair", "two_pair", "trips", "full_house", "three_pair", "quads", "two_trips", "five_kind", "four_pair",
            "six_kind", "seven_kind", "eight_kind", "straight", "scatter"]


def golden_input(cfg, dice_tables, ups, rolls_left, cards=(), permanent=None, hand_levels=None, colour_levels=None):
    dice = []
    for k, (table, up) in enumerate(zip(dice_tables, ups)):
        faces = [{"faceId": f"F0{i + 1}", "pip": p, "color": "red" if r else "blue", "texture": "none", "gold": False}
                 for i, (p, r) in enumerate(table)]
        dice.append({"dieId": f"D{k + 1:03d}", "faceId": f"F0{up + 1}", "pip": table[up][0], "glass": False,
                     "lifetime": golden.LIFETIME_PERMANENT, "faces": faces})
    ctl = [{"instanceId": f"ctl_{k + 1:02d}", "definitionId": d, "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
            "turnoverUnits2": 3, "activeColor": "", "starPip": 0} for k, d in enumerate(cards)]
    n = len(dice)
    return {"dice": dice, "pool": [], "capacity": max(5, n), "rollsRemaining": rolls_left, "rollsUsed": 3 - rolls_left,
            "submissionsRemainingBefore": 3, "permanentDiceCount": n if permanent is None else permanent, "submissionOrdinal": 0,
            "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "", "controllers": ctl,
            "handLevels": [{"handId": h, "level": v} for h, v in (hand_levels or {}).items()],
            "colorLevels": [{"handId": h, "level": v} for h, v in (colour_levels or {}).items()],
            "randomChoices": [], "stageKind": "normal", "modifierId": "", "disabledControllerIds": [], "stageHandsUsed": [],
            "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0, "stageScoreBefore": "0",
            "stageTarget": "160", "bindings": None, "debug": False}


def golden_score(cfg, faces, unused, cards=(), permanent=None, hand_levels=None, colour_levels=None):
    tables = [[f] * 6 for f in faces]
    exp, _ = golden.score(golden_input(cfg, tables, [0] * len(faces), unused, cards, permanent, hand_levels, colour_levels), cfg)
    return int(exp["score"])


def random_crosscheck(cfg, count, with_cards, seed):
    rng = random.Random(seed)
    mismatches, kinds = [], {}
    for i in range(count):
        n = rng.randint(1, 8)
        tables = [[(rng.randint(1, 6), rng.random() < 0.5) for _ in range(6)] for _ in range(n)]
        # Bias some hands toward many equal pips / straights so the rarer hands are exercised.
        mode = rng.random()
        if mode < 0.2:
            p = rng.randint(1, 6)
            tables = [[(p if rng.random() < 0.7 else rng.randint(1, 6), r) for _, r in t] for t in tables]
        elif mode < 0.35:
            start = rng.randint(1, 3)
            tables = [[(min(6, start + (k % 6)), r) for (_, r) in t] for k, t in enumerate(tables)]
        if rng.random() < 0.15:
            col = rng.random() < 0.5
            tables = [[(p, col) for p, _ in t] for t in tables]
        ups = [rng.randrange(6) for _ in range(n)]
        unused = rng.randint(0, 2)
        hl = {h: rng.randint(0, 3) for h in HAND_IDS if rng.random() < 0.5} if rng.random() < 0.5 else {}
        cl = {c: rng.randint(0, 3) for c in ("all_blue", "all_red") if rng.random() < 0.6} if rng.random() < 0.5 else {}
        cards, permanent = [], n
        if with_cards:
            pick = rng.choice(["C29", "C29x2", "C29x3", "C83", "C103", "C29+C83", "C83+C103", "C29+C103"])
            for part in pick.split("+"):
                if part.startswith("C29"):
                    cards += ["C29"] * (int(part[-1]) if "x" in part else 1)
                else:
                    cards.append(part)
            permanent = rng.randint(max(1, n), 8) if "C103" in cards else n
        rules = dp.Rules(cfg, colour_levels=cl, c29=cards.count("C29"), c83="C83" in cards, c103="C103" in cards,
                         permanent=permanent, hand_levels=hl)
        faces = [tables[k][ups[k]] for k in range(n)]
        mine = rules.score(faces, unused)
        exp, _ = golden.score(golden_input(cfg, tables, ups, unused, cards, permanent, hl, cl), cfg)
        ref = int(exp["score"])
        prim = exp["primaryHandId"]
        kinds[prim] = kinds.get(prim, 0) + 1
        if mine != ref:
            mismatches.append({"i": i, "faces": faces, "unused": unused, "cards": cards, "permanent": permanent,
                               "handLevels": hl, "colourLevels": cl, "mine": mine, "golden": ref})
    return {"count": count, "withCards": with_cards, "seed": seed, "mismatches": len(mismatches),
            "firstMismatches": mismatches[:10], "primaryHandsSeen": dict(sorted(kinds.items()))}


def scored_hands_crosscheck(cfg):
    data = json.loads((HERE / "scored_hands.json").read_text(encoding="utf-8"))
    res = json.loads((HERE / "results.json").read_text(encoding="utf-8"))
    out = {}
    for row, hands in data.items():
        eff = res["rows"][row]["effects"]
        cards = ["C29"] * eff["c29Sources"] + (["C83"] if eff["c83"] else []) + (["C103"] if eff["c103"] else [])
        bad = 0
        first = None
        for faces, unused, v in hands:
            faces = [tuple(f) for f in faces]
            ref = golden_score(cfg, faces, unused, cards, eff["permanent"], None, eff["colourLevels"])
            if ref != v:
                bad += 1
                first = first or {"faces": faces, "unused": unused, "mine": v, "golden": ref}
        out[row] = {"hands": len(hands), "mismatches": bad, "first": first}
    return out


def old_rules_regression():
    out = {}
    for name in ("p111", "p110"):
        rules = old.PRESETS[name]
        ref = old.Solver(rules)
        ref_ev = ref.expected_value()
        ref_fin = ref.final_distribution()
        ds = dp.DiceSet("std5", [dp.die(dp.STD)] * 5, 5, 3)
        mine = dp.Solver(ds, lambda locked, unused: old.score(tuple(f[0] for f in locked), unused, rules))
        ev = mine.value()
        fin = {(tuple(f[0] for f in k), u): p for (k, u), p in mine.final_distribution().items()}
        out[name] = {"oldEv": float(ref_ev), "newEv": float(ev), "evEqualExact": ev == ref_ev,
                     "finalDistributionEqualExact": fin == ref_fin}
    return out


def hand_checks(cfg):
    checks = []
    std1 = dp.DiceSet("1 std", [dp.die(dp.STD)], 5, 1)
    r0 = dp.Rules(cfg)
    v = dp.Solver(std1, r0.score).value()
    checks.append({"case": "1 颗标准骰、1 投：(2+4+6+10+10+12)/6 = 22/3", "expected": "22/3", "got": str(v), "ok": v == Fraction(22, 3)})
    std1b = dp.DiceSet("1 std 2 rolls", [dp.die(dp.STD)], 5, 2)
    v = dp.Solver(std1b, r0.score).value()
    checks.append({"case": "1 颗标准骰、2 投：第一投后必交，(10+10+12+17+16+18)/6 = 83/6", "expected": "83/6", "got": str(v),
                   "ok": v == Fraction(83, 6)})
    same_blue = dp.DiceSet("5x all 3 blue", [tuple([(3, False)] * 6)] * 5, 5, 3)
    v = dp.Solver(same_blue, r0.score).value()
    checks.append({"case": "5 颗六面都是蓝 3：第一投后交，(15+6)×(12+1) = 273", "expected": "273", "got": str(v), "ok": v == 273})
    same_red = dp.DiceSet("5x all 4 red", [tuple([(4, True)] * 6)] * 5, 5, 3)
    v = dp.Solver(same_red, r0.score).value()
    checks.append({"case": "5 颗六面都是红 4：(20+6)×(12+1.5)×4.5 = 1579.5 → 1579", "expected": "1579", "got": str(v), "ok": v == 1579})
    k5 = dp.Solver(same_red, dp.kind_terminal(5)).value()
    s5 = dp.Solver(same_red, dp.straight_terminal(5)).value()
    checks.append({"case": "六面相同：五个相同概率 1、顺子概率 0", "expected": "1, 0", "got": f"{k5}, {s5}", "ok": k5 == 1 and s5 == 0})
    # Yahtzee 常识：5 颗标准骰 3 投内凑五个相同的最大概率约 4.60%（文献值 0.04603）。
    y = float(dp.Solver(dp.DiceSet("std5", [dp.die(dp.STD)] * 5, 5, 3), dp.kind_terminal(5)).value())
    checks.append({"case": "5 颗标准骰 3 投五个相同最大概率 ≈ 4.60%（Yahtzee 文献值）", "expected": "≈0.0460", "got": f"{y:.5f}",
                   "ok": abs(y - 0.0460) < 0.0005})
    return checks


def brute_value(dice, cap, rolls, terminal):
    """独立暴力：有序结果、逐颗骰位掩码。dice: 每颗骰的 6 面列表。"""
    @lru_cache(None)
    def roll(locked, unlocked, r):
        total = Fraction(0)
        for outcome in itertools.product(range(6), repeat=len(unlocked)):
            faces = [dice[i][o] for i, o in zip(unlocked, outcome)]
            best = None
            for mask in range(1 << len(unlocked)):
                chosen = [faces[j] for j in range(len(unlocked)) if mask >> j & 1]
                rest = tuple(unlocked[j] for j in range(len(unlocked)) if not mask >> j & 1)
                new = tuple(sorted(locked + tuple(chosen)))
                if len(new) > cap:
                    continue
                if new:
                    v = Fraction(terminal(new, r - 1))
                    best = v if best is None or v > best else best
                if r - 1 > 0 and len(new) < cap and rest:
                    v = roll(new, rest, r - 1)
                    best = v if best is None or v > best else best
            total += best
        return total / 6 ** len(unlocked)
    return roll((), tuple(range(len(dice))), rolls)


def brute_checks(cfg):
    out = []
    cases = [
        ("阶梯 3 颗(1-1-2-2-3-3, 3-3-4-4-5-5, 标准)、提交栏 3、3 投、顺水推舟、简单顺子 ×2(Lreq 3)",
         [dp.die((1, 1, 2, 2, 3, 3)), dp.die((3, 3, 4, 4, 5, 5)), dp.die(dp.STD)], 3, 3,
         dict(c83=True, c29=2, permanent=3)),
        ("3 颗标准骰、提交栏 2（多于栏位）、3 投", [dp.die(dp.STD)] * 3, 2, 3, dict(permanent=3)),
        ("3 颗赤红(1/4/6 红) + 1 颗全蓝、提交栏 4、2 投、全蓝 2 级、精兵简政", [dp.die(dp.STD, (1, 4, 6))] * 3 + [dp.die(dp.STD, all_blue=True)], 4, 2,
         dict(colour_levels={"all_blue": 2}, c103=True, permanent=4)),
    ]
    for name, dice, cap, rolls, kw in cases:
        rules = dp.Rules(cfg, **kw)
        t0 = time.time()
        ref = brute_value([tuple(d) for d in dice], cap, rolls, rules.score)
        got = dp.Solver(dp.DiceSet(name, dice, cap, rolls), rules.score).value()
        s_ref = brute_value([tuple(d) for d in dice], cap, rolls, dp.straight_terminal(3))
        s_got = dp.Solver(dp.DiceSet(name, dice, cap, rolls), dp.straight_terminal(3)).value()
        out.append({"case": name, "bruteEv": str(ref), "dpEv": str(got), "evEqual": ref == got,
                    "bruteStraight3": str(s_ref), "dpStraight3": str(s_got), "straightEqual": s_ref == s_got,
                    "seconds": round(time.time() - t0, 1)})
    return out


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    cfg = dp.load_cfg()
    res = {}
    res["randomCardless"] = random_crosscheck(cfg, 5000, False, 20261212)
    print("random card-less:", res["randomCardless"]["mismatches"], "mismatches", flush=True)
    res["randomWithEffects"] = random_crosscheck(cfg, 2000, True, 20261213)
    print("random with effects:", res["randomWithEffects"]["mismatches"], "mismatches", flush=True)
    res["scoredHands"] = scored_hands_crosscheck(cfg)
    print("scored hands:", {k: (v["hands"], v["mismatches"]) for k, v in res["scoredHands"].items()}, flush=True)
    res["oldRulesRegression"] = old_rules_regression()
    print("old rules:", res["oldRulesRegression"], flush=True)
    res["handChecks"] = hand_checks(cfg)
    print("hand checks:", [c["ok"] for c in res["handChecks"]], flush=True)
    res["bruteForce"] = brute_checks(cfg)
    print("brute:", [(c["evEqual"], c["straightEqual"]) for c in res["bruteForce"]], flush=True)
    ok = (res["randomCardless"]["mismatches"] == 0 and res["randomWithEffects"]["mismatches"] == 0
          and all(v["mismatches"] == 0 for v in res["scoredHands"].values())
          and all(v["evEqualExact"] and v["finalDistributionEqualExact"] for v in res["oldRulesRegression"].values())
          and all(c["ok"] for c in res["handChecks"]) and all(c["evEqual"] and c["straightEqual"] for c in res["bruteForce"]))
    res["allPassed"] = ok
    (HERE / "selfcheck_results.json").write_text(json.dumps(res, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print("ALL PASSED" if ok else "FAILURES", flush=True)


if __name__ == "__main__":
    main()
