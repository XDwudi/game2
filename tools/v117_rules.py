"""The rules half of the p1.1.7 configuration (docs/specs/v117/RULES_DELTA.md 2, 4, 5, 6; work package R1).

apply(data, catalog) edits a p1.1.6 configuration and card catalog in place: version and save schema, the two kinds of
dice, the seven starting sets, the target pips of C34 and the wording of section 5. tools/v117_config.py calls it between
the p1.1.6 baseline and the shop's own texts; this module writes no files.

Every text edit names the sentence it replaces. A baseline that no longer holds that sentence is an error, never a
silent no-op, and the same table is what docs/specs/v117/R1_NOTES.md prints as "before / after".
"""
from copy import deepcopy

import v115_config
import v116_diamond_text

VERSION, SAVE_SCHEMA = "p1.1.7", 13
SENTENCE_LIMIT = 28

# RULES_DELTA 2.1, 2.5-c, 2.5-d, 6-a. The numbers of d6 must be the ones the configuration already holds.
D6 = dict(id="d6", faceIdPrefix="F", faceCount=6, maxPip=6, redPips=[1, 4], pipRange=[1, 6], lowRange=[1, 3], highRange=[4, 6],
          highSumThreshold=24, smallSumThreshold=13, maxRepeatThreshold=3, sameColorThreshold=5)
D8 = dict(id="d8", faceIdPrefix="E", faceCount=8, maxPip=8, redPips=[1, 4, 7], pipRange=[1, 8], lowRange=[1, 4], highRange=[5, 8],
          highSumThreshold=40, smallSumThreshold=22, maxRepeatThreshold=3, sameColorThreshold=6)

SET_ORDER = ("std", "red", "elite", "ladder", "pairs", "gold", "oct")


def die(pips, red, gold=()):
    """One die of a starting set, faces in id order (F01.. or E01..; the number of faces decides the kind)."""
    return [{"pipValue": p, "colorId": "red" if p in red else "blue", "isGold": p in gold} for p in pips]


def starting_sets():
    """RULES_DELTA 4 and 5-c. The slot numbers are those of the calibration (docs/specs/v117/CALIBRATION.md)."""
    six, eight = range(1, 7), range(1, 9)

    def one(sid, name, text, dice, trait, slots, cap, d8=0):
        return dict(id=sid, displayName=name, shortText=text, dice=dice, startControllerIds=[], colorLevels={}, rollsPerHandDelta=0,
                    initialControllerSlots=slots, maxOrdinaryControllerSlots=cap, traitControllerId=trait, shopD8Percent=d8)

    return [
        one("std", "标准骰组", "5颗标准骰。", [die(six, D6["redPips"]) for _ in range(5)], "", 5, 7),
        one("red", "赤红骰组", "5颗骰子，1、2、4点是红面。", [die(six, (1, 2, 4)) for _ in range(5)], "C25", 3, 5),
        one("elite", "精兵骰组", "只有3颗标准骰。", [die(six, D6["redPips"]) for _ in range(3)], "C103", 3, 5),
        one("ladder", "阶梯骰组", "5颗骰子，每颗只有两个相邻点数。", [die([k] * 3 + [k + 1] * 3, D6["redPips"]) for k in range(1, 6)], "C83", 4, 6),
        one("pairs", "成双骰组", "5颗标准骰。", [die(six, D6["redPips"]) for _ in range(5)], "C86", 4, 6),
        one("gold", "黄金骰组", "5颗标准骰，6点都是黄金面。", [die(six, D6["redPips"], gold=(6,)) for _ in range(5)], "C89", 3, 5),
        one("oct", "八面骰组", "5颗八面骰，点数1～8；商店里的新骰子有一半是八面骰。", [die(eight, D8["redPips"]) for _ in range(5)], "C81", 3, 4, 50),
    ]


# RULES_DELTA 5: per card the replaced phrases of the one-star text and of the diamond text. A pair (old, new) edits every
# field that holds the phrase, "+tips" / "+more" add a detail row. "description" is the long sentence of the configuration;
# it is only listed for cards whose description is not simply the short sentence plus the detail rows.
SIX_OR_EIGHT = "最高 6 点（八面骰 8 点）"
UP_TO = ("最高升到 6 点", "最高升到 6 点（八面骰 8 点）")
OTHERS = ("其余五面", "其余各面")
CARD_EDITS = {
    "C07": dict(one=[("六面的点数、颜色", "所有面的点数、颜色")], one_more=["六面骰和八面骰之间也能复制"],
                diamond=[("六面的点数、颜色", "所有面的点数、颜色")], diamond_more=["六面骰和八面骰之间也能复制"]),
    "C12": dict(one=[], one_tips=["八面骰的 7 点按 8 点算"], diamond=[], diamond_more=["八面骰的 7 点按 8 点算"]),
    "C26": dict(one=[("六面全染红", "所有面染红"), ("六个面永久染红", "所有面永久染红")],
                diamond=[("六面全染红", "所有面染红"), ("六个面永久染红", "所有面永久染红")]),
    "C34": dict(one=[("掷出4~6点", "掷出4点以上"), ("交出的4~6点", "交出的4点以上")],
                diamond=[("掷出4~6点", "掷出4点以上"), ("交出的4~6点", "交出的4点以上")]),
    "C35": dict(one=[("从 4～6 点各面", "从 4 点以上各面")], diamond=[("从 4～6 点各面", "从 4 点以上各面")]),
    "C36": dict(one=[UP_TO], diamond=[UP_TO]),
    "C38": dict(one=[OTHERS], diamond=[OTHERS]),
    "C80": dict(one=[], one_tips=["7、8 点没有配对"], diamond=[], diamond_tips=["7、8 点没有配对"]),
    "C92": dict(one=[("六面同色", "所有面同色"), ("六个面同色", "所有面同色")], diamond=[("六面同色", "所有面同色"), ("六个面同色", "所有面同色")]),
    "C93": dict(one=[("六面同点", "所有面同点"), ("六个面点数相同", "所有面点数相同")],
                diamond=[("六面同点", "所有面同点"), ("六个面点数相同", "所有面点数相同")]),
    "C118": dict(one=None, diamond=[("六面都染成", "所有面都染成"), ("六个面都染成", "所有面都染成"), OTHERS]),
    "C119": dict(one=None, diamond=[OTHERS]),
    "C120": dict(one=[("最高 6 点", SIX_OR_EIGHT)], diamond=[("最高 6 点", SIX_OR_EIGHT)],
                 description=("各+1，上限6。", "各+1，六面骰上限6，八面骰上限8。")),
    "C123": dict(one=[("4→3、5→3、6→4", "4→3、5→3、6→4，八面骰 7→5、8→6")], diamond=[("4→3、5→3、6→4", "4→3、5→3、6→4，八面骰 7→5、8→6")],
                 description=("5→3，6→4，其余不变。", "5→3，6→4，八面骰 7→5，8→6，其余不变。")),
    "C126": dict(one=[UP_TO], diamond=[("朝上面变6点，每颗+10", "朝上面变最大点，每颗+10"), ("朝上面永久变6点；", "朝上面永久变最大点；")], diamond_tips=["六面骰最大 6 点，八面骰最大 8 点"],
                 description=("最高 6 点。", SIX_OR_EIGHT + "。")),
    "C127": dict(one=[], one_tips=["写到六面骰上最高 6 点"], diamond=[], diamond_tips=["写到六面骰上最高 6 点"],
                 description=("复制给最后一颗朝上的面。", "复制给最后一颗朝上的面；写到六面骰上最高 6 点。")),
    "C137": dict(one=[("随机抽一个点数，", "随机抽一个点数（有八面骰时是1～8），")], diamond=[("随机抽一个点数，", "随机抽一个点数（有八面骰时是1～8），")]),
}
# Cards whose own long description does not mention what changed.
KEEPS_DESCRIPTION = {"C07", "C12", "C38"}

# A roll never breaks a glass die (only a submission does), so the old last clause is gone.
I03_DETAILS = "选 2 颗，各指定 1～6 点（八面骰 1～8 点）；消耗 1 次投掷，所有未锁骰都要掷；颜色等取实际掷出的面"
I04_SHORT = "本手接下来掷骰时，更容易掷出最大点数的面。"
I04_DETAILS = "六面骰看 6 点面，八面骰看 8 点面，机会 ×1.5；须有未锁骰带这样的面，且还可重掷；每手限 1 次，可与小数多来同用；标准六面骰约 23.1%"
B40_DETAILS = ("只在本关计分时把点数颠倒；八面骰 1↔8、2↔7、3↔6、4↔5；牌型、卡牌点数条件也看颠倒后的点数；"
               "表里如一、始终如一仍看原点数；大数致胜、小数出奇的掷骰机会看原点数")
# (group, id, field, old, new): a whole field or one phrase of it.
CONTENT_EDITS = [
    ("consumables", "I03", "description", "任意1至6点", "任意1至6点（八面骰1至8点）"),
    ("consumables", "I03", "details", "选 2 颗，各指定 1～6 点，消耗 1 次投掷；所有未锁骰都要掷，颜色等取实际掷出的面；玻璃骰仍可能碎，碎了不退", I03_DETAILS),
    ("consumables", "I04", "shortText", "本手接下来掷骰时，更容易掷出6点面。", I04_SHORT),
    ("consumables", "I04", "details", "须有未锁骰带 6 点面，且还可重掷；6 点面的机会 ×1.5，标准骰约 23.1%；每手限 1 次，可与小数多来同用", I04_DETAILS),
    ("consumables", "I04", "description", "本手接下来掷骰时，更容易掷出6点面。须有未锁骰带 6 点面，且还可重掷；6 点面的机会 ×1.5，标准骰约 23.1%；每手限 1 次，可与小数多来同用。",
     I04_SHORT + I04_DETAILS + "。"),
    *[("consumables", "I05", field, "标准骰约 23.1%", "标准六面骰约 23.1%") for field in ("description", "details")],
    *[(group, uid, field, old, new) for group, uid in (("diceUpgrades", "U01"), ("diceUpgrades", "U02")) for field in ("description", "details")
      for old, new in (("其余五面各", "其余各面"), ("标准骰对面", "标准六面骰对面"))],
    ("diceUpgrades", "U08", "shortText", "这一面点数+1，上限6。", "这一面点数+1，六面骰上限6，八面骰上限8。"),
    ("diceUpgrades", "U08", "description", "这一面点数+1，上限6。", "这一面点数+1，六面骰上限6，八面骰上限8。"),
    ("bossModifiers", "B16", "shortText", "4~6点的提交骰子", "4点以上的提交骰子"),
    ("bossModifiers", "B16", "description", "4~6点的提交骰子", "4点以上的提交骰子"),
    # The sentence that always stands on the boss card named the six-sided pairs only (review Q2-2).
    ("bossModifiers", "B40", "shortText", "1↔6、2↔5、3↔4。", "六面骰 1↔6，八面骰 1↔8，依此类推。"),
    ("bossModifiers", "B40", "details", "只在本关计分时把点数颠倒；牌型、卡牌点数条件也看颠倒后的点数；表里如一、始终如一、大数致胜、小数出奇看原点数", B40_DETAILS),
    ("bossModifiers", "B40", "description", "本关骰子的有效点数按7减朝上点数计算（1↔6、2↔5、3↔4）。",
     "本关六面骰的有效点数按7减朝上点数计算（1↔6、2↔5、3↔4），八面骰按9减（1↔8、2↔7、3↔6、4↔5）。"),
    ("lootKinds", "L5", "details", "种类不够就沿用最后一名。", "种类不够就沿用最后一名。点数是 7、8 时做成八面骰。"),
]

FIELDS = ("faceValue", "faceText", "effect", "tips", "more")


def edit_phrases(where, text, edits):
    """Replace each phrase wherever it stands in the five fields; a phrase that stands nowhere is an error."""
    for old, new in edits:
        hits = 0
        for f in FIELDS:
            rows = text[f] if isinstance(text[f], list) else [text[f]]
            hits += sum(old in r for r in rows)
            rows = [r.replace(old, new) for r in rows]
            text[f] = rows if isinstance(text[f], list) else rows[0]
        if not hits:
            raise ValueError(f"{where}: the p1.1.6 text no longer holds {old!r}")


def replace_once(where, text, old, new):
    if text.count(old) != 1:
        raise ValueError(f"{where}: expected {old!r} exactly once")
    return text.replace(old, new)


def apply_card_texts(data, catalog):
    cards, rows = {c["id"]: c for c in data["controllers"]}, {r["id"]: r for r in catalog["cards"]}
    for cid, e in CARD_EDITS.items():
        card, row = cards[cid], rows[cid]
        if e["one"] is not None:
            t = {f: deepcopy(row[f]) for f in FIELDS}
            rules, joined = t["tips"] + t["more"], card["shortText"]
            joined += "".join(r + "。" for r in rules)
            own = card["description"] != joined
            edit_phrases(cid, t, e["one"])
            t["tips"] += e.get("one_tips", [])
            t["more"] += e.get("one_more", [])
            # A sentence nobody edits stays as the configuration has it: C07's differs from its catalog row, and a few have no full stop.
            short, was, edited = card["shortText"], card["description"], t["effect"] != row["effect"]
            v115_config.check_text(cid, t if edited else dict(t, effect="。"))
            v115_config.apply_text(card, t)
            if not edited:
                card["shortText"], card["description"] = short, short + "".join(r + "。" for r in t["tips"] + t["more"])
            if own:
                if ("description" in e) == (cid in KEEPS_DESCRIPTION):
                    raise ValueError(f"{cid}: say what happens to its own description")
                card["description"] = replace_once(cid + ".description", was, *e["description"]) if "description" in e else was
            elif "description" in e:
                raise ValueError(f"{cid}: its description is generated, not edited")
            row.update(t)
        d = deepcopy(row["diamond"])
        edit_phrases(cid + ".diamond", d, e["diamond"])
        for f in ("tips", "more"):
            d[f] += e.get("diamond_" + f, [])
        v116_diamond_text.check(cid, row, d)
        row["diamond"] = d


def apply_content_texts(data):
    index = {(g, x["id"]): x for g in ("consumables", "diceUpgrades", "bossModifiers", "lootKinds") for x in data[g]}
    for group, eid, field, old, new in CONTENT_EDITS:
        entry = index[(group, eid)]
        entry[field] = replace_once(f"{eid}.{field}", entry[field], old, new)
        if field == "shortText" and len(entry[field]) > SENTENCE_LIMIT:
            raise ValueError(f"{eid}: short sentence longer than {SENTENCE_LIMIT} characters")
        if field == "details" and eid != "L5" and any(not 0 < len(r) <= SENTENCE_LIMIT for r in entry[field].split("；")):
            raise ValueError(f"{eid}: detail rows are 1-{SENTENCE_LIMIT} characters")


def check_d6(data):
    """RULES_DELTA 6-a: the six-sided kind repeats numbers the configuration already holds."""
    faces, g = data["diceDefinition"]["faces"], data["generation"]
    held = dict(id="d6", faceIdPrefix="F", faceCount=len(faces), maxPip=data["maxPipValue"], redPips=[f["pipValue"] for f in faces if f["colorId"] == "red"],
                pipRange=g["pipRange"], lowRange=g["lowRange"], highRange=g["highRange"], highSumThreshold=g["highSumThreshold"],
                smallSumThreshold=g["smallSumThreshold"], maxRepeatThreshold=g["maxRepeatThreshold"], sameColorThreshold=g["sameColorThreshold"])
    if held != D6:
        raise ValueError(f"d6 differs from diceDefinition, maxPipValue or generation: {held}")
    for k in (D6, D8):
        if k["faceCount"] != k["maxPip"] or k["pipRange"] != [1, k["maxPip"]]:
            raise ValueError(f"{k['id']}: a standard die shows 1..faceCount")


def apply(data, catalog):
    if (data["configVersion"], data["saveSchemaVersion"]) != ("p1.1.6", 12):
        raise ValueError("the rules of p1.1.7 build on the p1.1.6 configuration")
    data["configVersion"], data["saveSchemaVersion"] = VERSION, SAVE_SCHEMA
    check_d6(data)
    data["dieKinds"] = [deepcopy(D6), deepcopy(D8)]
    sets, cards = starting_sets(), {c["id"]: c for c in data["controllers"]}
    if tuple(s["id"] for s in sets) != SET_ORDER:
        raise ValueError("starting sets out of order")
    std = [dict(pipValue=f["pipValue"], colorId=f["colorId"], isGold=f["isGold"]) for f in data["diceDefinition"]["faces"]]
    if sets[0]["dice"] != [std] * data["initialDiceCount"] or sets[0]["traitControllerId"] or sets[0]["shopD8Percent"]:
        raise ValueError("the standard set must equal diceDefinition x initialDiceCount and has no trait (RULES_DELTA 6-d)")
    for s in sets:
        if s["traitControllerId"] and s["traitControllerId"] not in cards or len(s["shortText"]) > SENTENCE_LIMIT:
            raise ValueError(f"starting set {s['id']}")
    data["startingSets"] = sets
    big = cards["C34"]
    if big["parameters"]["targetPips"] != [4, 5, 6] or "targetPips" in big["diamondParameters"]:
        raise ValueError("C34: target pips changed")
    big["parameters"]["targetPips"] = [4, 5, 6, 7, 8]          # RULES_DELTA 2.3-e
    apply_card_texts(data, catalog)
    apply_content_texts(data)
    return data, catalog


def text_changes(old, new):
    """(where, before, after) of every player-facing sentence that differs; old and new are (data, catalog) pairs."""
    def strings(node, path=()):
        if isinstance(node, dict):
            for k, v in node.items():
                yield from strings(v, path + (k,))
        elif isinstance(node, list):
            for i, v in enumerate(node):
                yield from strings(v, path + (v["id"] if isinstance(v, dict) and "id" in v else i,))
        elif isinstance(node, str):
            yield path, node
    skip = {"startingSets", "dieKinds", "configVersion"}
    for name, a, b in (("P0Config.json", old[0], new[0]), ("CardText114.json", old[1], new[1])):
        before, after = dict(strings(a)), dict(strings(b))
        for path in list(before) + [p for p in after if p not in before]:
            if path[0] not in skip and before.get(path) != after.get(path):
                yield name, ".".join(map(str, path)), before.get(path, "（无）"), after.get(path, "（无）")
