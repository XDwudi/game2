"""Build the p1.1.5 configuration and card-copy catalog (docs/specs/v115/RULES_DELTA.md, CARD_TEXT.md).

Input:  the p1.1.4 configuration and catalog as tools/v114_config.py reproduces them (checked against the shipped
        SHA-256 below), docs/specs/v115/CARD_TEXT.md (signed card faces, tooltips, difficulty names) and the five
        difficulty curves below.
Output: DicePrototype/Assets/Game/Data/P0Config.json and DicePrototype/Assets/Resources/Data/CardText114.json (the
        catalog keeps its V1.1.4 format name).

    python tools/v115_config.py                 # write both files
    python tools/v115_config.py --check         # fail if either file differs from what this script produces
    python tools/v115_config.py --out X         # write only the configuration to X (simulator candidates)
    python tools/v115_config.py --diff-rules    # list every non-text path that differs from p1.1.4 (review aid)
    python tools/v115_config.py --text-changes  # write docs/specs/v115/TEXT_CHANGES.md (old text, new text, reason)
"""
import argparse
import hashlib
import json
from copy import deepcopy
from fractions import Fraction
from pathlib import Path

import v113_config
import v114_config

ROOT = Path(__file__).resolve().parents[1]
CONFIG = ROOT / "DicePrototype/Assets/Game/Data/P0Config.json"
CATALOG = ROOT / "DicePrototype/Assets/Resources/Data/CardText114.json"
SPEC = ROOT / "docs/specs/v115"
BASE_SHA = "a8808ca509b9b60da8ce9ce4e2b21f1506f5117d9e66afe885dbb367587ccad8"
RARITY = {"common": 6, "uncommon": 4, "rare": 2}

# RULES_DELTA 8.4: the curves calibrated in W6 (docs/specs/v115/W6_CALIBRATION.md): D1, D2, D5 confirmed on 1,500 runs
# with candidates/v115_r2_*.json, D3 and D4 on their round-4 1,500-run tries; all five are in candidates/v115_r6_all.json,
# which build() checks against. (The plan's provisional curves were the sim115r4/tiers/T1-T5_f2 files.)
TARGETS_PROVISIONAL = False
DIFFICULTY_TARGETS = {
    "D1": [120, 240, 400, 1000, 2400, 4000, 10000, 22000, 32000, 56000, 80000, 130000, 270000, 360000, 480000,
           1000000, 1700000, 2100000, 5000000, 8700000, 10000000, 24000000, 40000000, 48000000],
    "D2": [140, 280, 440, 1200, 2800, 4800, 12000, 23000, 33000, 60000, 86000, 140000, 270000, 370000, 480000,
           1100000, 1800000, 2100000, 5400000, 9400000, 11000000, 29000000, 54000000, 65000000],
    "D3": [150, 300, 480, 1300, 3000, 5200, 14000, 24000, 35000, 65000, 94000, 150000, 300000, 420000, 550000,
           1200000, 2100000, 2600000, 6600000, 12000000, 15000000, 39000000, 90000000, 116000000],
    "D4": [160, 320, 500, 1400, 3300, 5500, 14000, 25000, 36000, 69000, 100000, 160000, 370000, 540000, 690000,
           1600000, 2900000, 3500000, 9800000, 20000000, 28000000, 72000000, 140000000, 155000000],
    "D5": [160, 420, 1100, 2800, 6000, 9400, 20000, 28000, 42000, 83000, 120000, 190000, 470000, 690000, 870000,
           2000000, 4400000, 5300000, 14000000, 33000000, 60000000, 160000000, 350000000, 460000000],
}
CALIBRATED = ROOT / "tools/balance_sim/candidates/v115_r6_all.json"

# RULES_DELTA 2.2-2.3 (hundredths).
HANDS = {
    "pair": (250, 100), "two_pair": (400, 200), "trips": (500, 150), "full_house": (600, 350),
    "three_pair": (700, 450), "two_trips": (1000, 600), "straight": (1000, 600), "four_pair": (1400, 900),
}
SCATTER = {"id": "scatter", "displayName": "散点", "baseMult100": 100, "incrementPerLevel100": 200,
           "baseUpgradePrice": 2, "maxLevel": 12, "structuralPriority": 0, "minSubmittedDice": 1,
           "requirePermanentDice": 0}
COLORS = {"all_blue": (100, 100), "all_red": (150, 150)}

# RULES_DELTA 4: id -> (parameters to set, parameter keys to drop, new trigger label or None).
CARDS = {
    # 4.1 hand-multiplier growth
    "C11": ({"minPairKinds": 2, "growthStart": 400, "growthEvent": 100}, ["requiredCounts", "additiveBonus100"], "HandMultiplierAdd"),
    "C83": ({"growthStart": 2000, "growthEvent": 150}, ["additiveBonus100"], "HandMultiplierAdd"),
    "C81": ({"growthStart": 500, "growthEvent": 100}, ["additiveBonus100"], "HandMultiplierAdd"),
    "C84": ({"growthStart": 300, "growthEvent": 50}, ["handMultAdd100"], None),
    "C85": ({"growthStart": 400, "growthEvent": 50}, ["handMultAdd100"], None),
    # 4.2 multipliers
    "C82": ({"scoreMultiplier100": 400}, ["additiveBonus100"], "ScoreMultiply"),
    "C86": ({"minPairKinds": 2, "stepNumerator": 200, "stepDenominator": 100}, ["handIds", "additiveBonus100"], "ScoreMultiply"),
    "C149": ({"scoreMultiplier100": 300}, ["additiveBonus100"], "ScoreMultiply"),
    "C103": ({"looseMaxOwnedPermanentDice": 5, "looseScoreMultiplier100": 150}, [], None),
    "C158": ({"echoMultiplier100": 112}, [], None),
    "C142": ({"scoreMultiplier100": 200}, [], None),
    "C74": ({"scoreMultiplier100": 150}, [], None),
    # 4.3 conditional additive growth
    "C08": ({"growthStart": 200, "growthEvent": 30}, ["additiveBonus100"], None),
    "C14": ({"growthStart": 400, "growthEvent": 20}, ["additiveBonus100"], None),
    "C144": ({"growthStart": 400, "growthEvent": 20}, ["additiveBonus100"], None),
    "C40": ({"growthStart": 450, "growthEvent": 30}, ["additiveBonus100"], None),
    "C28": ({"growthStart": 400, "growthEvent": 30}, ["additiveBonus100"], None),
    "C153": ({"growthStart": 700, "growthEvent": 50}, ["additiveBonus100"], None),
    "C102": ({"growthStart": 900, "growthEvent": 50}, ["additiveBonus100"], None),
    "C156": ({"growthStart": 700, "growthEvent": 30}, ["additiveBonus100"], None),
    "C75": ({"growthStart": 700, "growthEvent": 30}, ["additiveBonus100"], None),
    "C77": ({"growthStart": 400, "growthEvent": 20}, ["additiveBonus100"], None),
    "C18": ({"growthStart": 500, "growthEvent": 50}, ["additiveBonus100"], None),
    "C148": ({"growthStart": 0, "growthEvent": 10}, [], None),
    # 4.4 numbers and riders
    "C150": ({"additivePerPreviousSubmit100": 300}, [], None),
    "C139": ({"additivePerGoldStep100": 100}, [], None),
    "C152": ({"additivePerCommon100": 120}, [], None),
    "C104": ({"additiveBonus100": 700}, [], None),
    "C105": ({"additiveBonus100": 500}, [], None),
    "C06": ({"baseAddPerDistinctPip": 12}, ["minDistinct", "additiveBonus100"], "BaseAdd"),
    "C147": ({"additivePerPoolDie100": 120, "retriggersPerPoolDie": 1, "maxRetriggers": 3}, [], None),
    "C137": ({"additivePerMatch100": 200, "retriggers": 1}, [], None),
    "C106": ({"additiveBonus100": 400, "retriggers": 1}, [], None),
    "C135": ({"baseAddPerItem": 25, "growthStart": 0, "growthEvent": 5}, [], None),
    "C34": ({"probabilityPointsPerSource": 25, "perDieAdd": 5}, [], None),
    "C35": ({"probabilityPointsPerSource": 25, "perDieAdd": 5}, [], None),
    # 4.5 retriggers and straights
    "C92": ({"retriggers": 1}, [], None),
    "C80": ({"retriggers": 1}, [], None),
    "C109": ({"minDice": 1, "evenRetriggers": 1}, [], None),
    "C20": ({"requireFullCapacity": False, "perDieAdd": 30, "retriggers": 1}, [], None),
    "C66": ({"pips": [1, 2, 3]}, [], None),
    "C67": ({"pips": [2, 4, 6]}, [], None),
    "C65": ({"retriggers": 3}, [], None),
    "C68": ({"alsoFirstSubmission": True}, [], None),
    "C03": ({"retriggers": 1}, [], None),
    "C29": ({"minimumStraightLength": 2, "lengthReductionPerSource": 1, "idempotent": False}, [], None),
    # 4.6 others
    "C24": ({"perDieAdd": 10}, [], None),
    "C36": ({"requireEmptySlot": False}, [], None),
    "C37": ({"requireEmptySlot": False}, [], None),
    "C60": ({"cardChangeEvent": 30}, [], None),
    # 2.4 (W4 reading G-04): scatter is upgradable, so C43's descriptive flag follows the rule (no code reads it).
    "C43": ({"scatterCanUpgrade": True}, [], None),
}
# RULES_DELTA 5 (display texts come from CARD_TEXT.md).
NEW_CARDS = {
    "C159": dict(rarity="rare", buyPrice=7, trigger="ScoreMultiply", parameters={"baseMultiplier100": 150, "perExtraPip100": 200}),
    "C160": dict(rarity="uncommon", buyPrice=5, trigger="BaseAdd", parameters={"baseAddPerRetrigger": 25}),
    "C161": dict(rarity="uncommon", buyPrice=5, trigger="GrowthAdditive", parameters={"growthStart": 100, "growthEvent": 25}),
}
NEW_UNIQUE = ["C159"]
BOSS_TEXT = {"B22": "红组倍率固定×1，全红的牌型倍率清零。", "B36": "红组倍率固定×1，颜色的牌型倍率清零。"}
TEXT_FIELDS = {"description", "shortText", "details", "hint", "faceValue", "faceText", "displayName"}


def baseline():
    cfg, catalog = v114_config.full_text(v114_config.baseline())
    if hashlib.sha256(v113_config.render(cfg).encode()).hexdigest() != BASE_SHA:
        raise ValueError("p1.1.4 generator no longer matches the shipped configuration")
    return cfg, catalog


def text_table():
    rows = {}
    doc = (SPEC / "CARD_TEXT.md").read_text(encoding="utf-8")
    cards, _, rest = doc.partition("## 首领与其他文字")
    for f in v114_config.table_rows(cards):
        if not (f[0].startswith("C") and f[0][1:].isdigit()):
            continue
        if len(f) != 8 or f[0] in rows:
            raise ValueError(f"malformed or duplicate text row {f[0]}")
        cid, name, value, face, effect, tips, more, _ = f
        split = (lambda cell: [] if cell == "—" else cell.split("<br>"))
        rows[cid] = dict(name=name, faceValue=value, faceText=face, effect=effect, tips=split(tips), more=split(more))
    difficulties = {}
    for f in v114_config.table_rows(rest.partition("## 难度")[2]):
        if f[0].startswith("D") and f[0][1:].isdigit():
            difficulties[f[0]] = dict(displayName=f[1], shortText=f[2])
    return rows, difficulties


def check_text(cid, t):
    if not t["effect"].endswith("。") or not 0 < len(t["effect"]) <= 28:
        raise ValueError(f"{cid}: first sentence must end with 。 and be at most 28 characters")
    if not 0 < len(t["faceText"]) <= 16 or not t["faceValue"]:
        raise ValueError(f"{cid}: card face must be 1-16 characters with a value")
    if len(t["tips"]) > 3 or any(not 0 < len(x) <= 28 for x in t["tips"] + t["more"]):
        raise ValueError(f"{cid}: at most three detail rows, each 1-28 characters")


def apply_text(card, t):
    rules = t["tips"] + t["more"]
    card["shortText"] = t["effect"]
    card["details"] = "；".join(rules)
    card["description"] = t["effect"] + ("".join(r + "。" for r in rules) if rules else "")
    card["faceValue"], card["faceText"] = t["faceValue"], t["faceText"]


def build():
    cfg, catalog = baseline()
    data = deepcopy(cfg)
    data["configVersion"], data["saveSchemaVersion"] = "p1.1.5", 11
    for h in data["handDefinitions"]:
        if h["id"] in HANDS:
            h["baseMult100"], h["incrementPerLevel100"] = HANDS[h["id"]]
    data["handDefinitions"].append(dict(SCATTER))
    for c in data["colorDefinitions"]:
        c["baseAdd100"], c["addPerLevel100"] = COLORS[c["id"]]
    cards = {c["id"]: c for c in data["controllers"]}
    for cid, (put, drop, trigger) in CARDS.items():
        p = cards[cid]["parameters"]
        missing = [k for k in drop if k not in p]
        if missing:
            raise ValueError(f"{cid}: cannot drop absent parameters {missing}")
        for k in drop:
            del p[k]
        p.update(put)
        if trigger:
            cards[cid]["trigger"] = trigger
    template = cards["C158"]
    for cid, spec in NEW_CARDS.items():
        card = deepcopy(template)
        card.update(id=cid, rarity=spec["rarity"], offerWeight=RARITY[spec["rarity"]], buyPrice=spec["buyPrice"],
                    trigger=spec["trigger"], parameters=dict(spec["parameters"]), isCultivation=False,
                    scoreEnchantEligible=True, baseSellPrice=1, salePriceMode="fixed")
        data["controllers"].append(card)
        cards[cid] = card
    data["shop"]["uniqueControllerIds"] = data["shop"]["uniqueControllerIds"] + NEW_UNIQUE
    data["activeContentCount"] += len(NEW_CARDS)
    data["presentation"]["contentIconCount"] += len(NEW_CARDS)
    if data["activeContentCount"] != 187 or data["presentation"]["contentIconCount"] != 187:
        raise ValueError("content counts differ from RULES_DELTA 5")
    # Text: the signed table (CARD_TEXT.md) for every card it lists, names for the new cards.
    texts, difficulty_text = text_table()
    expected = set(CARDS) | set(NEW_CARDS)
    if set(texts) != expected:
        raise ValueError(f"CARD_TEXT.md rows differ from the changed cards: {sorted(set(texts) ^ expected)}")
    for cid, t in texts.items():
        check_text(cid, t)
        if cid in NEW_CARDS:
            cards[cid]["displayName"] = t["name"]
        elif t["name"] != cards[cid]["displayName"]:
            raise ValueError(f"{cid}: name differs from the configuration")
        apply_text(cards[cid], t)
    for boss in data["bossModifiers"]:
        if boss["id"] in BOSS_TEXT:
            boss["description"] = boss["shortText"] = BOSS_TEXT[boss["id"]]
    # Difficulty (RULES_DELTA 8.2): the only home of the stage targets.
    if CALIBRATED.exists():
        ran = {d["id"]: [int(x) for x in d["normalTargets"]] for d in json.loads(CALIBRATED.read_text(encoding="utf-8"))["difficulties"]}
        if ran != DIFFICULTY_TARGETS:
            raise ValueError(f"difficulty curves differ from the calibrated candidate {CALIBRATED.name}")
    if set(difficulty_text) != set(DIFFICULTY_TARGETS):
        raise ValueError("CARD_TEXT.md must name D1-D5")
    data["difficulties"] = [dict(id=d, displayName=difficulty_text[d]["displayName"], shortText=difficulty_text[d]["shortText"],
                                 normalTargets=[str(t) for t in DIFFICULTY_TARGETS[d]]) for d in sorted(DIFFICULTY_TARGETS)]
    for stage in data["stages"]:
        del stage["normalTarget"], stage["riskTarget"]
    check_difficulties(data)
    # Catalog: same order as the cards, new cards appended.
    records = {r["id"]: r for r in catalog["cards"]}
    out = []
    for card in data["controllers"]:
        cid = card["id"]
        if cid in texts:
            t = texts[cid]
            out.append({"id": cid, "faceValue": t["faceValue"], "faceText": t["faceText"], "effect": t["effect"],
                        "tips": t["tips"], "more": t["more"]})
        else:
            out.append(records[cid])
    return data, {"cards": out, "menuOnly": catalog["menuOnly"]}


def check_difficulties(data):
    stages = data["stages"]
    percents = [m["amount"] for m in data["bossModifiers"] if "TargetPercent" in m["effects"]]
    tiers = data["difficulties"]
    if [d["id"] for d in tiers] != ["D1", "D2", "D3", "D4", "D5"]:
        raise ValueError("difficulties must be D1-D5 in order")
    for d in tiers:
        t = [int(x) for x in d["normalTargets"]]
        if len(t) != len(stages) or any(x <= 0 or x % 2 for x in t):
            raise ValueError(f"{d['id']}: 24 positive even targets")
        for i, s in enumerate(stages):
            if s["riskEnabled"] and Fraction(t[i] * 3, 2).denominator != 1:
                raise ValueError(f"{d['id']} stage {i + 1}: risk target is not whole")
            if s["stageKind"] == "boss" and any((t[i] * p) % 200 for p in percents):
                raise ValueError(f"{d['id']} stage {i + 1}: TargetPercent target is not even")
            if i and not Fraction(110, 100) <= Fraction(t[i], t[i - 1]) <= Fraction(280, 100):
                raise ValueError(f"{d['id']} stage {i + 1}: step {t[i] / t[i - 1]:.2f} outside 1.10-2.80")
    for i in range(len(stages)):
        column = [int(d["normalTargets"][i]) for d in tiers]
        if column != sorted(column):
            raise ValueError(f"stage {i + 1}: targets fall with the tier")


def rule_diff(old, new, path=()):
    if path and path[-1] in TEXT_FIELDS and isinstance(new, str):
        return
    if path in {("configVersion",)}:
        return
    if isinstance(old, dict) and isinstance(new, dict):
        for key in sorted(set(old) | set(new)):
            yield from rule_diff(old.get(key, v114_config.MISSING), new.get(key, v114_config.MISSING), path + (key,))
    elif isinstance(old, list) and isinstance(new, list) and old and new and all(isinstance(x, dict) and "id" in x for x in old + new):
        before, after = {x["id"]: x for x in old}, {x["id"]: x for x in new}
        for key in list(before) + [k for k in after if k not in before]:
            yield from rule_diff(before.get(key, v114_config.MISSING), after.get(key, v114_config.MISSING), path + (key,))
    elif isinstance(old, list) and isinstance(new, list) and len(old) == len(new):
        for i, (a, b) in enumerate(zip(old, new)):
            yield from rule_diff(a, b, path + (i,))
    elif old != new:
        yield path, old, new


def label(cfg, path):
    if len(path) >= 2 and path[0] == "stages" and isinstance(path[1], int):
        return ".".join(["stages", cfg["stages"][path[1]]["stageId"]] + [str(p) for p in path[2:]])
    return ".".join(map(str, path))


def text_changes(old, new):
    lines = ["# V1.1.5 文字改动记录", "",
             "由 `python tools/v115_config.py --text-changes` 从 p1.1.4 与 p1.1.5 配置生成，不要手改。依据列指向 [CARD_TEXT.md](CARD_TEXT.md) 的依据列或 RULES_DELTA 小节。", "",
             "| 条目 | 字段 | p1.1.4 | p1.1.5 | 依据 |", "| --- | --- | --- | --- | --- |"]
    texts, _ = text_table()
    reasons = {}
    doc = (SPEC / "CARD_TEXT.md").read_text(encoding="utf-8")
    for f in v114_config.table_rows(doc):
        if f[0] in texts:
            reasons[f[0]] = f[-1]
        elif f[0].startswith("B") and len(f) == 5:
            reasons[f[0].split()[0]] = f[-1]
    olds = {e["id"]: e for g in v114_config.CONTENT_GROUPS for e in old[g]}
    for group in ["controllers", "bossModifiers"]:
        for entry in new[group]:
            before = olds.get(entry["id"], {})
            for field in ["displayName", "faceValue", "faceText", "shortText", "details", "description"]:
                if field in entry and before.get(field) != entry[field]:
                    cell = lambda s: (s or "（新卡）" if s is not None else "（新卡）").replace("|", "\\|")
                    lines.append(f"| {entry['id']} {entry['displayName']} | {field} | {cell(before.get(field))} | {cell(entry[field])} | {reasons.get(entry['id'], '')} |")
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--check", action="store_true")
    group.add_argument("--out", type=Path)
    group.add_argument("--diff-rules", action="store_true")
    group.add_argument("--text-changes", action="store_true")
    args = parser.parse_args()
    old, _ = baseline()
    data, catalog = build()
    if args.diff_rules:
        for path, a, b in rule_diff(old, data):
            show = lambda v: "（无）" if v is v114_config.MISSING else json.dumps(v, ensure_ascii=False)
            print(f"{label(data if b is not v114_config.MISSING else old, path)}: {show(a)} -> {show(b)}")
        return 0
    if args.text_changes:
        (SPEC / "TEXT_CHANGES.md").write_text(text_changes(old, data), encoding="utf-8", newline="\n")
        return 0
    config_text, catalog_text = v113_config.render(data), v113_config.render(catalog)
    if args.out:
        args.out.write_text(config_text, encoding="utf-8", newline="\n")
        return 0
    pairs = [(CONFIG, config_text), (CATALOG, catalog_text)]
    if args.check:
        bad = [str(p) for p, text in pairs if not p.exists() or p.read_bytes() != text.encode("utf-8")]
        print("\n".join("DIFFERS: " + b for b in bad) or "configuration and catalog match the generator")
        return int(bool(bad))
    for path, text in pairs:
        path.write_text(text, encoding="utf-8", newline="\n")
    print(f"wrote p1.1.5 ({len(config_text.encode('utf-8'))} bytes)" + (" - difficulty targets are provisional" if TARGETS_PROVISIONAL else ""))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
