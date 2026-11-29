"""Write the p1.1.2 game configuration.

Input:  tools/balance_sim/baseline/P0Config.p1.1.1.json (frozen copy of the shipped p1.1.1 config)
Spec:   docs/specs/v112/RULES_DELTA.md (rules), docs/specs/v112/UPDATE_PROPOSAL.md (design source)
Output: DicePrototype/Assets/Game/Data/P0Config.json

    python tools/v112_config.py            # write the game config
    python tools/v112_config.py --check    # fail if the game config differs from what this script produces
    python tools/v112_config.py --out X    # write somewhere else (simulator candidates)

Only the boss modifiers, the version fields and the boss-stage targets change (RULES_DELTA sections 2, 3, 6, 7.2).
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "tools" / "balance_sim" / "baseline" / "P0Config.p1.1.1.json"
TARGET = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"

# RULES_DELTA section 6: stages 1-3 stay; the boss stages 6-21 and stage 24 are calibrated in W6, and so are the normal
# and pressure stages 10-23 that STAGE_TARGETS lists (round t4 of evidence/v112/balance; reasons in
# docs/specs/v112/W6_CALIBRATION.md: easier bosses alone only moved deaths to later bosses while stages 16-23 were
# cleared 97-98% of the time). A pressure stage keeps its challenge at 1.5x the normal target.
TARGETS_PROVISIONAL = False  # final after the 1,500-run confirmation (W6_CALIBRATION, 2026-11-29)
BOSS_TARGETS = {6: 4000, 9: 21000, 12: 80000, 15: 300000, 18: 960000, 21: 3800000, 24: 17200000}
STAGE_TARGETS = {10: 44000, 11: 64000, 13: 160000, 14: 220000, 16: 520000, 17: 700000, 19: 1700000, 20: 2400000,
                 22: 5600000, 23: 7600000}

REMOVED = ["B01", "B03", "B04", "B07", "B08", "B14", "B15", "B18", "B23"]

# id -> (window from, window to, effects, amount, description, shortText, details, hint). None keeps the p1.1.1 value.
# Window 8-8 marks a final modifier. Texts that are None keep the p1.1.1 wording.
K = None
MODIFIERS = {
    "B02": (1, 2, K, K, K, K, K, "把要用的道具在前两关用掉；破咒符仍可用。"),
    "B05": (1, 2, ["SealHighest"], 0,
            "有效点数最大的一颗提交骰被封印（点数贡献为0）。",
            "点数最大的一颗提交骰子被封印（不计分，仍算牌型）。",
            "点数相同时封最左边那颗；只封一颗。",
            "多交几颗同样大的骰子，只会封一颗。"),
    "B06": (3, 7, K, K, K, K, K, "附魔多的构筑留一个破咒符。"),
    "B09": (2, 4, K, K, K, K, K, "增加投掷、再给一次和投掷附魔都能补回来。"),
    "B10": (1, 1, K, K, K, K, K, "扩容符能补回一格；这一关打小牌型。"),
    "B11": (2, 7, K, 160, "本关目标×1.6。", "本关目标×1.6。", K, "这一关多留一手的余量。"),
    "B12": (2, 4, ["TollPerRoll"], 2,
            "每手第2次起，每次投掷前先付2金币；金币不足2时不能再投。",
            "每手第2次起，每次投掷付2金币。",
            "每手第1次投掷免费；再来三次、再给一次、增加投掷、投掷附魔和遥控骰子带来的投掷都要付费。",
            "首领前留够金币，或者这一关少重掷。"),
    "B13": (1, 2, K, K, K, K, K, "多交偶数点；被封的骰子仍算牌型。"),
    "B16": (2, 3, K, K, K, K, K, "小点构筑几乎不受影响。"),
    "B17": (1, 3, K, K, K, K, K, "红骰被封后仍算红组和牌型，只是不计点数。"),
    "B19": (5, 7, K, K, K, K, K, "加成卡和乘法卡不受影响。"),
    "B20": (1, 2, K, K, K, K, K, "用两对、三条得分；顺子不受影响。"),
    "B21": (1, 3, K, K, K, K, K, "准备第二、三种牌型；散点不受影响。"),
    "B22": (2, 4, K, K, K, K, K, "这一关靠牌型与蓝骰得分。"),
    "B24": (3, 5, ["LevelsDown"], 3,
            "本关牌型与颜色都按低3级计算（最低0级）。",
            "牌型、颜色本关按低3级计算。",
            "只影响本关计分，不会真的降级。",
            "等级低的牌型几乎不受影响。"),
    "B25": (2, 5, ["DisableRandomPerHand"], 1,
            "每一手开始时，随机1件卡牌本手失效。",
            "每手随机1件卡牌本手失效。",
            "失效：没有技能和附魔，也不成长，但仍占栏位；下一手重新抽。提交次数和提交栏不受影响。",
            "每手先看哪张卡失效，再决定打什么。"),
    "B26": (1, 3, K, K, K, K, K, "第一手不必拼最大，后两手补。"),
    "B27": (2, 4, K, K, K, K, K, "增加提交能补回来。"),
    "B28": (3, 5, K, K, K, K, K, "卡牌的加成与乘法不受影响。"),
    "B29": (4, 7, ["MultiplierHalf"], 0,
            "卡牌的整手倍率按一半计算：×n变为×(1+(n−1)÷2)。",
            "卡牌的整手倍率按一半计算（×3变×2）。",
            "只影响大于×1的卡牌倍率；加成、基础分和灵光一闪不受影响。",
            "加成卡和基础分卡不受影响。"),
    "B30": (3, 7, K, K, K, K, K, "第一手打出最高分；灵光一闪留给第一手。"),
    "B31": (8, 8, K, 250, "本关目标×2.5。", "本关目标×2.5。", K, "终局前尽量把分数做高。"),
    "B32": (8, 8, K, 2,
            "每手只有2次投掷（道具和再来三次仍可增加）。",
            "每手只有2次投掷（道具和再来三次仍可增加）。",
            K, "增加投掷；锁骰要果断。"),
    "B33": (8, 8, K, K, K, K, K, "增加提交能补回来。"),
    "B34": (8, 8, ["BestHandOnly"], 0,
            "本关得分只算最高的一手：每次提交不再累加，本关得分取单手最高分。",
            "本关只算单手最高分，不累加。",
            "达到目标的那一手过关；绝地反击按本关目前的最高一手判断。",
            "每一手都按能单独过关去打。"),
    "B35": (8, 8, ["GrowthHalf", "LevelsDown"], 3,
            "成长卡长出的部分按一半计算；牌型与颜色按低3级计算。",
            "成长值减半，牌型、颜色按低3级计算。",
            "成长卡的起步值不受影响，成长本身照常累积；不会真的降级。",
            "起步值高的成长卡、等级低的牌型受影响小。"),
    "B36": (8, 8, K, K, K, K, K, "这一关靠牌型与卡牌得分。"),
    "B37": (8, 8, ["EnchantSilence", "SealHighest"], 0,
            "卡牌附魔全部失效；有效点数最大的一颗提交骰被封印（点数贡献为0）。",
            "附魔全部失效，点数最大的一颗提交骰子被封印。",
            "“不占栏位”附魔不受影响；封印同“出头鸟”：点数相同时封最左边那颗，只封一颗，仍算牌型。",
            "附魔多的构筑留破咒符；多交几颗同样大的骰子，只会封一颗。"),
    "B38": (8, 8, K, K, K, K, K, "把小点骰放在奇数格。"),
    "B39": (8, 8, ["BaseAddHalf"], 0,
            "卡牌与附魔给的基础分加值减半。",
            "卡牌与附魔给的基础分减半。",
            "包括每颗骰子的加分、整手基础分卡和基础分附魔，各自向下取整；骰子点数、剩余投掷奖励和逐骰倍数不受影响。",
            "点数大、骰子多的构筑受影响小。"),
}
NEW = {
    "id": "B40", "displayName": "乾坤颠倒", "effects": ["PipFlip"], "amount": 0, "filter": "",
    "description": "本关骰子的有效点数按7减朝上点数计算（1↔6、2↔5、3↔4）。",
    "shortText": "有效点数颠倒：1↔6、2↔5、3↔4。",
    "details": "骰面本身不变；牌型和各种点数条件都按换算后的点数判断；读骰面印刷点数的效果（表里如一、始终如一、大数致胜、小数出奇）不受影响。",
    "hint": "偶数为王与只要奇数互换角色；小点卡和大点卡互换。",
}
NEW_WINDOW = (2, 2)


def tier_of(lo, hi):
    """RULES_DELTA section 2: a display tier from the window start; 4 is final."""
    if lo == 8:
        return 4
    return 1 if lo == 1 else 2 if lo <= 3 else 3


def modifier(base, lo, hi, effects, amount, description, short, details, hint):
    m = dict(base)
    out = {"id": m["id"], "displayName": m["displayName"], "tier": tier_of(lo, hi), "minCycle": lo, "maxCycle": hi,
           "effects": list(effects if effects is not None else m["effects"]),
           "amount": amount if amount is not None else m["amount"], "filter": "",
           "description": description if description is not None else m["description"],
           "shortText": short if short is not None else m["shortText"],
           "details": details if details is not None else m["details"], "hint": hint}
    return out


def build():
    cfg = json.loads(SOURCE.read_text(encoding="utf-8-sig"))
    if cfg["configVersion"] != "p1.1.1":
        raise ValueError("baseline is not p1.1.1")
    old = {m["id"]: m for m in cfg["bossModifiers"]}
    if sorted(set(old) - set(MODIFIERS) - set(REMOVED)) or sorted(set(MODIFIERS) | set(REMOVED)) != sorted(old):
        raise ValueError("modifier lists do not cover p1.1.1")
    mods = [modifier(old[i], *MODIFIERS[i]) for i in sorted(MODIFIERS)]
    mods.append(modifier(dict(NEW, tier=0, minCycle=0, maxCycle=0), *NEW_WINDOW, NEW["effects"], NEW["amount"],
                         NEW["description"], NEW["shortText"], NEW["details"], NEW["hint"]))
    for m in mods:
        if "进关前可以拖动" in m["details"] or "最左" in m["description"]:
            raise ValueError("positional wording left in " + m["id"])

    out = {}
    for key, value in cfg.items():
        out[key] = value
        if key == "removedControllerIds":
            out["removedBossModifierIds"] = list(REMOVED)
    cfg = out
    cfg["configVersion"] = "p1.1.2"
    cfg["saveSchemaVersion"] = 9
    cfg["bossModifiers"] = mods

    # Boss-stage targets: every TargetPercent must give an even integer (RULES_DELTA section 6).
    percents = sorted({m["amount"] for m in mods if "TargetPercent" in m["effects"]})
    for stage in cfg["stages"]:
        index = int(stage["stageId"].split("_")[1])
        if stage["stageKind"] != "boss":
            if index in STAGE_TARGETS:
                value = STAGE_TARGETS[index]
                if stage["stageKind"] == "pressure":
                    if int(stage["riskTarget"]) * 2 != int(stage["normalTarget"]) * 3 or value % 2:
                        raise ValueError(f"stage {index}: the challenge is not 1.5x an even target")
                    stage["riskTarget"] = str(value * 3 // 2)
                stage["normalTarget"] = str(value)
            continue
        if index in BOSS_TARGETS:
            stage["normalTarget"] = str(BOSS_TARGETS[index])
        target = int(stage["normalTarget"])
        for p in percents:
            if target * p % 100 or (target * p // 100) % 2:
                raise ValueError(f"stage {index} target {target} x {p}% is not an even integer")

    regular = [m for m in mods if m["maxCycle"] <= 7]
    for cycle in range(1, 8):
        if sum(1 for m in regular if m["minCycle"] <= cycle <= m["maxCycle"]) < 3:
            raise ValueError(f"cycle {cycle} has fewer than 3 candidates")
    if len(mods) != 31 or len(regular) != 22:
        raise ValueError("modifier count")
    return cfg


def render(cfg):
    return json.dumps(cfg, ensure_ascii=False, indent=2) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--out", help="write to another path instead of the game config")
    args = parser.parse_args()
    text = render(build())
    target = Path(args.out) if args.out else TARGET
    if args.check:
        same = target.exists() and target.read_bytes() == text.encode("utf-8")
        print("config matches generator" if same else "DIFFERS: " + str(target))
        return 0 if same else 1
    target.write_text(text, encoding="utf-8", newline="\n")
    print(f"wrote p1.1.2: {len(text.encode('utf-8'))} bytes" + (" (boss-stage targets are provisional)" if TARGETS_PROVISIONAL else ""))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
