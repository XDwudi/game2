"""Build the p1.1.6 configuration and card-copy catalog (docs/specs/v116/RULES_DELTA.md, DIAMOND_PARAMS.md).

Input:  the p1.1.5 configuration and catalog as tools/v115_config.py reproduces them (checked against the shipped
        SHA-256 below), the diamond parameters of tools/v116_diamond.py and the diamond card text of
        tools/v116_diamond_text.py (the catalog's "diamond" objects, W2T).
Output: a CANDIDATE configuration. The game files (DicePrototype/Assets/Game/Data/P0Config.json and the catalog) are
        only written with --activate, which belongs to the work package that teaches the rules core to read p1.1.6
        (the configuration contract of p1.1.5 refuses the new fields).

    python tools/v116_config.py --out X [--catalog-out Y]   # write the candidate configuration (and catalog)
    python tools/v116_config.py --diff-rules                # every non-text path that differs from p1.1.5
    python tools/v116_config.py --activate                  # write the game files
    python tools/v116_config.py --check                     # fail if the game files differ from this script

Numbers are the CP0 initial values (DEV_PLAN 2.5); the calibration work package (W6) changes them here. W6 has set the
main-line curves (CURVES); the starting-set and endless numbers are still the CP0 initial values.
"""
import argparse
import hashlib
import json
from copy import deepcopy
from pathlib import Path

import v113_config
import v114_config
import v115_config
import v116_diamond
import v116_diamond_text

ROOT = Path(__file__).resolve().parents[1]
CONFIG = v115_config.CONFIG
CATALOG = v115_config.CATALOG
BASE_SHA = "3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650"

# RULES_DELTA 4: the loot kind "diamond upgrade" and its main-line schedule.
L7 = {"id": "L7", "displayName": "钻石升级", "weight": 15, "picks": 1,
      "description": "选1张一星卡牌升为钻石卡。唯一卡也可以选；没有一星卡牌时只能折现。",
      "shortText": "选1张一星卡牌升为钻石卡。", "details": "唯一卡也可以选；没有一星卡牌时只能折现"}
DIAMOND_LOOT = {"kindId": "L7", "firstCycle": 3, "maxPerMainRun": 2, "guaranteeFirstCycle": 4, "guaranteeLastCycle": 7}
# RULES_DELTA 2.6, 3: three copies merge; a diamond's list price is 3 x the base price.
DIAMOND_RULES = {"mergeCopies": 3, "priceMultiplier": 3}

# RULES_DELTA 6: the two one-star changes of this version, with their card text (same rows as CardText114.json).
ONE_STAR_TEXT = {
    "C151": dict(faceValue="加成 +1.5 得分 ×1.5", faceText="每个空卡牌栏位", effect="每个空的卡牌栏位：加成+1.5，得分×1.5。",
                 tips=["不占栏位的卡不影响空位数", "空 2 格得分 ×2.25，空 4 格约 ×5.06"], more=[]),
    "C158": dict(faceValue="得分 ×1.12", faceText="每重复计分1次", effect="每重复计分1次，得分×1.12。",
                 tips=["同一颗再计 2 次就算 2 次", "各次相乘，8 次约 ×2.48", "最多按 20 次计，约 ×9.6"],
                 more=["每张表里如一给每颗提交骰多算 1 次", "封印的骰子不算"]),
}

# RULES_DELTA 9.2: the six starting sets (names provisional until CP1). Faces are written F01..F06.
STD = [1, 2, 3, 4, 5, 6]
RED_STD = {1, 4}


def die(pips, red):
    return [{"pipValue": p, "colorId": "red" if (red == "all" or (red != "none" and p in red)) else "blue"} for p in pips]


def starting_sets(cfg):
    slots, cap = cfg["initialControllerSlots"], cfg["maxOrdinaryControllerSlots"]
    base = dict(startControllerIds=[], colorLevels={}, rollsPerHandDelta=0, initialControllerSlots=slots, maxOrdinaryControllerSlots=cap)

    def one(sid, name, text, dice, **over):
        d = dict(id=sid, displayName=name, shortText=text, dice=dice, **deepcopy(base))
        d.update(over)
        return d

    return [
        one("std", "标准骰组", "5颗标准骰。", [die(STD, RED_STD) for _ in range(5)]),
        # all_red from level 2: the user's decision of 2026-12-17 (DEV_PLAN 2.5 P14, W6_CALIBRATION step 3 follow-ups).
        one("red", "赤红骰组", "5颗骰子，1、2、4点是红面；全红从2级起步。", [die(STD, {1, 2, 4}) for _ in range(5)], colorLevels={"all_red": 2}),
        one("blue", "深蓝骰组", "5颗全蓝骰子；全蓝从2级起步。", [die(STD, "none") for _ in range(5)], colorLevels={"all_blue": 2}),
        one("ladder", "阶梯骰组", "点数错开的阶梯骰；开局带顺水推舟。",
            [die(p, RED_STD) for p in ([1, 1, 2, 2, 3, 3], [2, 2, 3, 3, 4, 4], [3, 3, 4, 4, 5, 5], [4, 4, 5, 5, 6, 6], STD)],
            startControllerIds=["C83"]),
        one("elite", "精兵骰组", "只有4颗骰子；每手多投1次。", [die(STD, RED_STD) for _ in range(4)], rollsPerHandDelta=1),
        # 板凳深度 C70 at the start: the user's decision of 2026-12-17 (DEV_PLAN 2.5 P14), applied after its D1 run met B05/B07.
        one("crowd", "人海骰组", "6颗骰子；卡牌栏位最多6个；开局带板凳深度。", [die(STD, RED_STD) for _ in range(6)],
            startControllerIds=["C70"], maxOrdinaryControllerSlots=6),
    ]


# W6 (docs/specs/v116/W6_CALIBRATION.md): the main-line targets of the five tiers. Stages 1-7 keep the p1.1.5 values; from
# stage 8 on the cumulative factor over p1.1.5 grows geometrically to f at stage 24 (f = 1.8 / 2.2 / 2.2 / 2.8 / 4.0), two
# significant digits, steps capped at x2.8 (artifacts/cache/v116/w6/make_ramp.py). Confirmed with 1,500 runs per tier on
# 2026-12-14 (B01): 48.1 / 41.2 / 29.8 / 17.7 / 3.7%.
CURVES = {
    "D1": [120, 240, 400, 1000, 2400, 4000, 10000, 23000, 34000, 62000, 92000, 150000, 330000, 460000, 630000, 1400000,
           2400000, 3100000, 7600000, 14000000, 16000000, 40000000, 70000000, 86000000],
    "D2": [140, 280, 440, 1200, 2800, 4800, 12000, 24000, 36000, 69000, 100000, 180000, 360000, 510000, 700000, 1700000,
           2900000, 3500000, 9400000, 17000000, 21000000, 58000000, 110000000, 140000000],
    "D3": [150, 300, 480, 1300, 3000, 5200, 14000, 25000, 38000, 75000, 110000, 190000, 400000, 580000, 800000, 1800000,
           3300000, 4300000, 12000000, 22000000, 29000000, 78000000, 190000000, 260000000],
    "D4": [160, 320, 500, 1400, 3300, 5500, 14000, 27000, 41000, 83000, 130000, 220000, 530000, 830000, 1100000, 2800000,
           5300000, 6800000, 19000000, 44000000, 65000000, 180000000, 370000000, 430000000],
    "D5": [160, 420, 1100, 2800, 6000, 9400, 20000, 30000, 49000, 110000, 170000, 290000, 770000, 1200000, 1700000, 4200000,
           9900000, 13000000, 36000000, 95000000, 190000000, 530000000, 1300000000, 1800000000],
}
UNCHANGED_STAGES = 7


def apply_curves(data):
    tiers = {d["id"]: d for d in data["difficulties"]}
    if set(tiers) != set(CURVES):
        raise ValueError("difficulty ids changed")
    for tid, curve in CURVES.items():
        old = [int(x) for x in tiers[tid]["normalTargets"]]
        if len(curve) != len(old) or curve[:UNCHANGED_STAGES] != old[:UNCHANGED_STAGES]:
            raise ValueError(f"{tid}: stages 1-{UNCHANGED_STAGES} must keep the p1.1.5 targets")
        if any(b < a for a, b in zip(curve, curve[1:])) or any(new < was for new, was in zip(curve, old)):
            raise ValueError(f"{tid}: the curve must rise and may not fall below p1.1.5")
        tiers[tid]["normalTargets"] = [str(x) for x in curve]


# RULES_DELTA 10: endless. B(c) = B(0) x g^c x q^(c(c-1)/2); stage targets = B(c) x ratio, two significant digits.
# g = 4, q = 1 (x4 a group): W6 calibration step 4 (2026-12-18), the only full-run candidate inside B10 in both tiers
# (the CP0 initial value was g = 2, q = 1.1).
ENDLESS = {"growth100": 400, "growthStep100": 100, "normalRatio100": 40, "pressureRatio100": 75,
           "excludedModifierIds": ["B31"], "diamondLootGuaranteeEvery": 3, "allEnchantmentsPerController": True}


def baseline():
    cfg, catalog = v115_config.build()
    if hashlib.sha256(v113_config.render(cfg).encode()).hexdigest() != BASE_SHA:
        raise ValueError("p1.1.5 generator no longer matches the shipped configuration")
    return cfg, catalog


def build():
    cfg, catalog = baseline()
    data = deepcopy(cfg)
    data["configVersion"], data["saveSchemaVersion"] = "p1.1.6", 12
    diamond = v116_diamond.build(cfg)
    cards = {c["id"]: c for c in data["controllers"]}
    if set(diamond["cards"]) != set(cards):
        raise ValueError("diamond parameters and the card list differ")
    for cid, rec in diamond["cards"].items():
        card, p = cards[cid], cards[cid]["parameters"]
        p.update(rec.get("oneStarChange", {}))
        d = dict(rec["set"])
        d.update(rec.get("new", {}))
        if rec.get("growth") == "unique":
            d["growthExcessMultiplier100"] = 150          # RULES_DELTA 2.3-d
        elif "growth" in rec:
            d["growthReadingMultiplier100"] = rec["growth"] * 100   # RULES_DELTA 2.3-b
        same = [k for k, v in d.items() if k in p and p[k] == v]
        if same:
            raise ValueError(f"{cid}: diamond parameters equal to the one-star values: {same}")
        card["diamondParameters"] = d
    for cid, t in ONE_STAR_TEXT.items():
        v115_config.check_text(cid, t)
        v115_config.apply_text(cards[cid], t)
    data["shop"]["uniqueControllerIds"] = list(diamond["uniqueControllerIds"])
    if len(data["shop"]["uniqueControllerIds"]) != 29:
        raise ValueError("unique list must hold 29 cards")
    if [k["id"] for k in data["lootKinds"]] != ["L1", "L2", "L3", "L4", "L5", "L6"] or sum(k["weight"] for k in data["lootKinds"]) != 100:
        raise ValueError("p1.1.5 loot kinds changed")
    data["lootKinds"].append(dict(L7))
    data["diamondLoot"], data["diamondRules"] = dict(DIAMOND_LOOT), dict(DIAMOND_RULES)
    sets = starting_sets(data)
    std = [dict(pipValue=f["pipValue"], colorId=f["colorId"]) for f in data["diceDefinition"]["faces"]]
    if sets[0]["dice"] != [std] * data["initialDiceCount"]:
        raise ValueError("the standard set must equal diceDefinition x initialDiceCount (RULES_DELTA 12-b)")
    for s in sets:
        if any(c not in cards for c in s["startControllerIds"]) or len(s["shortText"]) > 28:
            raise ValueError(f"starting set {s['id']}")
    data["startingSets"] = sets
    if any(m not in {b["id"] for b in data["bossModifiers"]} for m in ENDLESS["excludedModifierIds"]):
        raise ValueError("endless excludes an unknown modifier")
    data["endless"] = deepcopy(ENDLESS)
    apply_curves(data)
    out = []
    for r in catalog["cards"]:
        if r["id"] in ONE_STAR_TEXT:
            t = ONE_STAR_TEXT[r["id"]]
            row = {"id": r["id"], "faceValue": t["faceValue"], "faceText": t["faceText"], "effect": t["effect"],
                   "tips": t["tips"], "more": t["more"]}
        else:
            row = dict(r)
        # W2T: each card's diamond text (tools/v116_diamond_text.py) beside the unchanged one-star fields. menuOnly (the
        # main-menu cover, always a one-star face) has none.
        diamond = v116_diamond_text.DIAMOND.get(r["id"])
        if diamond is None:
            raise ValueError(f"{r['id']}: no diamond text")
        v116_diamond_text.check(r["id"], row, diamond)
        row["diamond"] = deepcopy(diamond)
        out.append(row)
    if len(v116_diamond_text.DIAMOND) != len(out):
        raise ValueError("diamond text for cards that are not in the catalog")
    return data, {"cards": out, "menuOnly": catalog["menuOnly"]}


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path)
    parser.add_argument("--catalog-out", type=Path)
    parser.add_argument("--diff-rules", action="store_true")
    parser.add_argument("--activate", action="store_true")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    old, _ = baseline()
    data, catalog = build()
    config_text, catalog_text = v113_config.render(data), v113_config.render(catalog)
    if args.diff_rules:
        for path, a, b in v115_config.rule_diff(old, data):
            show = lambda v: "（无）" if v is v114_config.MISSING else json.dumps(v, ensure_ascii=False)
            print(f"{v115_config.label(data if b is not v114_config.MISSING else old, path)}: {show(a)} -> {show(b)}")
        return 0
    pairs = [(CONFIG, config_text), (CATALOG, catalog_text)]
    if args.check:
        bad = [str(p) for p, text in pairs if not p.exists() or p.read_bytes() != text.encode("utf-8")]
        print("\n".join("DIFFERS: " + b for b in bad) or "configuration and catalog match the generator")
        return int(bool(bad))
    if args.activate:
        for path, text in pairs:
            path.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote p1.1.6 ({len(config_text.encode('utf-8'))} bytes)")
        return 0
    if not args.out:
        parser.error("give --out (candidate), --diff-rules, --check or --activate")
    args.out.write_text(config_text, encoding="utf-8", newline="\n")
    if args.catalog_out:
        args.catalog_out.write_text(catalog_text, encoding="utf-8", newline="\n")
    print(f"wrote candidate p1.1.6 to {args.out} ({len(config_text.encode('utf-8'))} bytes, sha256 {hashlib.sha256(config_text.encode('utf-8')).hexdigest()})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
