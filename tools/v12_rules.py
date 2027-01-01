"""The rules half of the p1.2.0 configuration (docs/specs/v12/RULES_DELTA.md 2, 3, 4, 7).

apply(data) edits a p1.1.7 configuration in place: version and save schema, the starting sets with their two new fields,
and the new parameters of the changed cards. tools/v12_config.py calls it between the p1.1.7 baseline and the texts of
tools/v12_text.py; this module writes no files.

A number that calibration pulls back is written in TUNED with the value the plan had, so the difference stays visible.
"""
from copy import deepcopy

import v117_rules

VERSION, SAVE_SCHEMA = "p1.2.0", 14
BASE = ("p1.1.7", 13)

# RULES_DELTA 4-e: what the shop leans to, per starting set. The standard set has no list.
SHOP_FOCUS = {
    "std": [],
    "red": ["C69", "C57", "C146", "C73", "C24", "C105", "C15"],
    "elite": ["C81", "C75", "C08", "C74"],
    "ladder": ["C142", "C159", "C29", "C40", "C80", "C88", "C06"],
    "pairs": ["C82", "C11", "C28", "C143", "C106"],
    "gold": ["C117", "C124", "C31", "C34", "C127", "C60", "C113"],
    "oct": ["C88", "C06", "C74", "C149", "C72", "C126"],
}
MIN_FOCUS = 4
# The names the plan uses, so that a wrong id cannot slip in.
FOCUS_NAMES = {
    "red": "红色共鸣 红火 锦上添红 场外红人 我是状元 泾渭分明 红色扩散",
    "elite": "散兵游勇 一锤定音 少数派 空城计",
    "ladder": "一条龙 步步高升 简单顺子 不断增加 天生一对 杂牌军 数字多多",
    "pairs": "满堂彩 2233 对对穿肠 好事成双 对称美学",
    "gold": "点金手 灌铅 四平八稳 大数致胜 移花接木 千锤百炼 铁匠铺",
    "oct": "杂牌军 数字多多 空城计 单刀赴会 厚积薄发 养精蓄锐",
}
# Card slots, start and at most, that calibration changed: set -> (the values of p1.1.7, new values). CALIBRATION.md has the runs.
TUNED_SLOTS = {"elite": ((3, 5), (2, 4)), "pairs": ((4, 6), (3, 5)), "gold": ((3, 5), (2, 5)), "oct": ((3, 4), (2, 4))}
# 4-d: the ladder set. Pips per die, slots at the start and at most, cells added to the submit bar.
LADDER_DICE = [(1, 6), (2, 3), (2, 3), (4, 5), (4, 5)]
LADDER_SLOTS, LADDER_CAPACITY = (2, 5), 1

# 7-c: new keys of the one-star parameters, and of the diamond parameters where the diamond differs.
ADDED = {
    "C142": dict(retriggersPerExtraPip=2),
    "C69": dict(groupMultiplierFrom=5, groupMultiplierStep100=100, groupMultiplierCap=8),
    "C146": dict(minRedGroup=6, scoreMultiplier100=150),
    "C57": dict(growthEventPerExtraRed=40, groupMultiplierCap=8),
    "C49": dict(retriggers=1), "C91": dict(retriggers=1), "C105": dict(retriggers=1), "C148": dict(retriggers=1), "C153": dict(retriggers=1),
    "C19": dict(retriggers=1, maxRetriggerDice=2),
    "C102": dict(alsoFirstSubmission=True),
    "C104": dict(alsoEvenColors=True),
    "C46": dict(rightGrowthMultiplier=2),
}
ADDED_DIAMOND = {cid: dict(retriggers=4) for cid in ("C49", "C91", "C105", "C148", "C153", "C19")}

# Numbers calibration changed: (card, "parameters" or "diamondParameters", key) -> (the value of the plan, new value).
# Reasons and results: docs/specs/v12/CALIBRATION.md.
TUNED = {
    ("C108", "parameters", "baseAddPerPip"): (6, 2), ("C108", "diamondParameters", "baseAddPerPip"): (24, 8),
    ("C70", "parameters", "baseAddPerPoolDie"): (9, 3), ("C70", "diamondParameters", "baseAddPerPoolDie"): (36, 12),
    ("C50", "parameters", "baseAdd"): (30, 10), ("C50", "diamondParameters", "baseAdd"): (120, 40),
    ("C76", "parameters", "baseAddPerExtraRoll"): (15, 5), ("C76", "diamondParameters", "baseAddPerExtraRoll"): (60, 20),
    ("C06", "parameters", "baseAddPerDistinctPip"): (12, 6), ("C06", "diamondParameters", "baseAddPerDistinctPip"): (48, 24),
    ("C27", "parameters", "baseAddPerDistinctPairedPip"): (20, 8), ("C27", "diamondParameters", "baseAddPerDistinctPairedPip"): (80, 32),
    ("C137", "parameters", "additivePerMatch100"): (200, 100), ("C137", "diamondParameters", "additivePerMatch100"): (800, 400),
    ("C146", "parameters", "scoreMultiplier100"): (150, 130),
    ("C57", "parameters", "growthEventPerExtraRed"): (40, 20),
}


def starting_sets(old):
    sets = deepcopy(old)
    for s in sets:
        if s["id"] == "ladder":
            s["dice"] = [v117_rules.die([a] * 3 + [b] * 3, v117_rules.D6["redPips"]) for a, b in LADDER_DICE]
            s["initialControllerSlots"], s["maxOrdinaryControllerSlots"] = LADDER_SLOTS
        if s["id"] in TUNED_SLOTS:
            slots, new = TUNED_SLOTS[s["id"]]
            if (s["initialControllerSlots"], s["maxOrdinaryControllerSlots"]) != slots:
                raise ValueError(f"{s['id']}: expected {slots} card slots")
            s["initialControllerSlots"], s["maxOrdinaryControllerSlots"] = new
        s["submitCapacityDelta"] = LADDER_CAPACITY if s["id"] == "ladder" else 0
        s["shopFocusIds"] = list(SHOP_FOCUS[s["id"]])
    return sets


def check_focus(sets, cards):
    for s in sets:
        ids = s["shopFocusIds"]
        if s["id"] == "std":
            if ids:
                raise ValueError("the standard set has no shop list")
            continue
        if [cards[i]["displayName"] for i in ids] != FOCUS_NAMES[s["id"]].split():
            raise ValueError(f"{s['id']}: the shop list does not match the names of the plan")
        if len(set(ids)) != len(ids) or len(ids) < MIN_FOCUS or s["traitControllerId"] in ids or any(cards[i]["rarity"] == "common" for i in ids):
            raise ValueError(f"{s['id']}: shop list")


def apply(data):
    if (data["configVersion"], data["saveSchemaVersion"]) != BASE:
        raise ValueError("the rules of p1.2.0 build on the p1.1.7 configuration")
    data["configVersion"], data["saveSchemaVersion"] = VERSION, SAVE_SCHEMA
    cards = {c["id"]: c for c in data["controllers"]}
    data["startingSets"] = starting_sets(data["startingSets"])
    check_focus(data["startingSets"], cards)
    for field, table in (("parameters", ADDED), ("diamondParameters", ADDED_DIAMOND)):
        for cid, keys in table.items():
            clash = set(keys) & set(cards[cid][field])
            if clash:
                raise ValueError(f"{cid}.{field} already has {sorted(clash)}")
            cards[cid][field].update(keys)
    for (cid, field, key), (old, new) in TUNED.items():
        if cards[cid][field][key] != old:
            raise ValueError(f"{cid}.{field}.{key}: expected {old}")
        cards[cid][field][key] = new
    return data
