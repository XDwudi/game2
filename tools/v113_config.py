"""Write the p1.1.3 game configuration.

Input:  tools/balance_sim/baseline/P0Config.p1.1.2.json (frozen copy of the shipped p1.1.2 config, SHA-256 879f1cac...)
Spec:   docs/specs/v113/RULES_DELTA.md (rules), docs/specs/v113/UPDATE_PROPOSAL.md (design source and user decisions)
Output: DicePrototype/Assets/Game/Data/P0Config.json

    python tools/v113_config.py            # write the game config
    python tools/v113_config.py --check    # fail if the game config differs from what this script produces
    python tools/v113_config.py --out X    # write somewhere else (simulator candidates)

Changes (RULES_DELTA sections 5-9): two new cards replace C78 and C79, four cards change mechanics, five change numbers,
five rare cards become uncommon, the unique list grows, the special-dice loot gives two dice, U07 is removed, texts that
name removed content are rewritten, and the version fields move to p1.1.3 / schema 10. Stage targets are W6's.
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "tools" / "balance_sim" / "baseline" / "P0Config.p1.1.2.json"
TARGET = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"

RARITY = {"普通": ("common", 6), "罕见": ("uncommon", 4), "稀有": ("rare", 2)}
REMOVED_CARDS = ["C78", "C79"]
REMOVED_UPGRADES = ["U07"]
NEW_UNIQUE = ["C47", "C142", "C151", "C157", "C158"]

# RULES_DELTA section 8: W6 calibration (docs/specs/v113/W6_CALIBRATION.md, round t3, confirmed on this config: 1,500
# runs 32.3%, seeds 5000-5299 29.0%, boss share of deaths 41.5%); stage index -> normal target (a pressure stage's
# risk target is 1.5x). Stages 1-3 unchanged.
TARGETS_PROVISIONAL = False
STAGE_TARGETS = {i + 1: t for i, t in enumerate([
    160, 320, 500, 1400, 3300, 5500, 12000, 14000, 22000, 42000, 54000, 76000,
    160000, 220000, 300000, 660000, 1050000, 1200000, 3200000, 4700000, 5900000, 15000000, 28000000, 32000000])}

# id -> patch. price/rarity/trigger/set/drop/d (description)/s (shortText)/x (details).
PATCH = {
    # W9: the altar no longer destroys cards (6.2), so 人员流动's note stops naming it.
    "C51": dict(x="同一家店再卖不再增加；卡牌自毁不算；被百变模仿复制时共用同一个数值。"),
    # 6.2 mechanics
    "C151": dict(set={"multiplierPerEmptyOrdinarySlot100": 125},
                 d="每个空着的普通卡牌栏位，加成+1.25，并且整手得分×1.25。",
                 s="每个空的卡牌栏位：加成+1.25，得分×1.25。",
                 x="不占栏位的卡不影响空位数；空2格时得分×1.56，空4格时×2.44。"),
    "C47": dict(set={"multiplierPerController100": 105},
                d="每持有1件卡牌，加成+0.6，并且整手得分×1.05；包括自身、不占栏位的卡和本手失效的卡，百变模仿只算1件。",
                s="每持有1件卡牌：加成+0.6，得分×1.05。",
                x="包括这张卡自己和不占栏位的卡；百变模仿只算1件；本手失效的卡也计入。7件时得分×1.41，10件时×1.63。"),
    "C100": dict(set={"growthEvent": 4},
                 d="整手得分×n，n从1.25起。每家商店第一次卖出卡牌时，n增加被卖卡的基础买入价×0.04。",
                 s="每家店第一次卖出卡牌，倍率+被卖卡基础价×0.04。",
                 x="得分倍率从×1.25起；按被卖卡的基础价，不含附魔加价；同一家店之后再卖不再增加；卡牌自毁、被摧毁或卖掉祭坛本身都不算。"),
    "C142": dict(rarity="稀有", price=6, trigger="ScoreMultiply", drop=["handMultAdd100"],
                 set={"scoreMultiplier100": 300, "retriggers": 1},
                 d="顺子成立时，整手得分×3，组成顺子的每颗提交骰点数贡献再计1次。",
                 s="顺子成立时得分×3，顺子里的骰子各再计1次。",
                 x="每个点数只算最左边一颗；简单顺子放宽后的顺子也算。"),
    # 6.3 numbers
    "C64": dict(set={"retriggers": 2}, d="第一颗提交骰的点数贡献再计2次。", s="第一颗提交的骰子再计2次。"),
    "C65": dict(set={"requireFullCapacity": False}, d="最后一颗提交骰的点数贡献再计2次。", s="最后一颗提交的骰子再计2次。"),
    "C69": dict(set={"retriggers": 2, "minRedGroup": 3},
                d="红组达到3颗及以上时，最大红组里的每颗提交骰，点数贡献再计2次。",
                s="红组3颗及以上时，最大红组的骰子各再计2次。",
                x="红组颗数包括场外红人、锦上添红加上的。"),
    "C103": dict(set={"scoreMultiplier100": 300, "strictScoreMultiplier100": 500},
                 d="永久骰不超过4颗时整手得分×3，不超过3颗时×5。", s="永久骰≤4颗时得分×3，≤3颗时×5。"),
    "C124": dict(price=6),
    # 6.4 rarity (U4)
    "C05": dict(rarity="罕见", price=4),
    "C12": dict(rarity="罕见", price=4),
    "C73": dict(rarity="罕见", price=5),
    "C114": dict(rarity="罕见", price=4),
    "C155": dict(rarity="罕见", price=5),
}

# 6.1 new cards; placed after C156 in id order.
NEW_CARDS = [
    dict(id="C157", name="宁缺毋滥", rarity="稀有", price=7, trigger="ScoreMultiply", eligible=True,
         params={"scoreMultiplier100": 200, "perMissingDie100": 100, "maxScoreMultiplier100": 500},
         d="整手得分×2；永久骰比初始的5颗每少1颗，倍数+1，最多×5。",
         s="得分×2；永久骰每比5颗少1颗，再+1倍（最多×5）。",
         x="只算永久骰，临时骰不算：5颗及以上×2，4颗×3，3颗×4，2颗及以下×5。"),
    dict(id="C158", name="回旋镖", rarity="稀有", price=6, trigger="ScoreMultiply", eligible=True,
         params={"echoMultiplier100": 110},
         d="每有一颗骰子的分数被重复计算1次（再计、表里如一），整手得分×1.1。",
         s="每重复计分1次，得分×1.1。",
         x="一颗骰子再计2次算2次；表里如一每张对每颗提交骰算1次；被封印的骰子不算。多次相乘，例如8次约×2.14。"),
]

# Section 7: the special-dice loot.
LOOT_L5 = dict(picks=2,
               description="3颗强力骰子，免费选至多2颗；永久骰满了可以替换。",
               shortText="3颗强力骰子，免费选至多2颗。",
               # W9: shortened so it fits the loot page's info panel at 150% text (PlayMode V15 SE01-SE07).
               details="精铸：同点、2面金；朱红：同点、全红；鎏金：全金面；琉璃：同点玻璃。点数取你骰面最多的点数；满8颗时换掉一颗。")

# Section 9: texts that named removed content, and the per-hand submission bar of 缴械.
MODIFIER_TEXT = {
    "B09": dict(hint="增加投掷道具和投掷附魔都能补回来。"),
    "B12": dict(details="每手第1次投掷免费；再来三次、增加投掷、投掷附魔和遥控骰子带来的投掷都要付费。"),
    "B25": dict(details="失效：没有技能和附魔，也不成长，但仍占栏位；下一手重新抽。抽到加减提交栏的卡时，本手提交栏跟着变；提交次数不受影响。"),
    "B32": dict(details="投掷附魔不再增加；能增加的道具是“增加投掷”。"),
}

# Section 4: buying a die no longer stops at eight permanent dice; a full set replaces one.
SERVICE_TEXT = {
    "O03": dict(description="每店预生成2颗候选；永久骰未满时加入，满8颗时选一颗永久骰替换（不退钱）；不增加K。",
                shortText="买下一颗新骰子；永久骰满8颗时换掉一颗。",
                details="每家商店提供2颗候选；不增加提交栏格数。满了也能买：先选一颗要换掉的骰子，它不退金币。"),
}

FORBIDDEN_WORDS = ["多交一手", "再给一次", "随机变形"]


def patch_controller(card, spec):
    if "price" in spec:
        card["buyPrice"] = spec["price"]
    if "rarity" in spec:
        card["rarity"], card["offerWeight"] = RARITY[spec["rarity"]]
    if "trigger" in spec:
        card["trigger"] = spec["trigger"]
    for key in spec.get("drop", []):
        del card["parameters"][key]
    card["parameters"].update(spec.get("set", {}))
    if "d" in spec:
        card["description"] = spec["d"]
    if "s" in spec:
        card["shortText"] = spec["s"]
    if "x" in spec:
        card["details"] = spec["x"]


def build():
    cfg = json.loads(SOURCE.read_text(encoding="utf-8-sig"))
    if cfg["configVersion"] != "p1.1.2" or cfg["saveSchemaVersion"] != 9:
        raise ValueError("baseline is not p1.1.2")
    cfg["configVersion"] = "p1.1.3"
    cfg["saveSchemaVersion"] = 10
    cfg["removedControllerIds"] = cfg["removedControllerIds"] + REMOVED_CARDS
    out = {}
    for key, value in cfg.items():
        out[key] = value
        if key == "removedBossModifierIds":
            out["removedUpgradeIds"] = list(REMOVED_UPGRADES)
    cfg = out

    # controllers
    controllers = [c for c in cfg["controllers"] if c["id"] not in REMOVED_CARDS]
    by_id = {c["id"]: c for c in controllers}
    for cid, spec in PATCH.items():
        patch_controller(by_id[cid], spec)
    for new in NEW_CARDS:
        rarity, weight = RARITY[new["rarity"]]
        controllers.append({
            "id": new["id"], "displayName": new["name"], "buyPrice": new["price"], "baseSellPrice": 1, "salePriceMode": "fixed",
            "rarity": rarity, "offerWeight": weight, "trigger": new["trigger"], "scoreEnchantEligible": new["eligible"],
            "isCultivation": False, "parameters": new["params"], "description": new["d"], "shortText": new["s"], "details": new["x"],
        })
    cfg["controllers"] = controllers
    if recount(cfg) != cfg["activeContentCount"]:
        raise ValueError("activeContentCount of the baseline does not match its content")

    rules = cfg["enchantRules"]
    rules["nonSubmitControllerIds"] = [i for i in rules["nonSubmitControllerIds"] if i not in REMOVED_CARDS]
    shop = cfg["shop"]
    shop["uniqueControllerIds"] = sorted(set(shop["uniqueControllerIds"]) | set(NEW_UNIQUE), key=lambda i: int(i[1:]))

    # upgrades
    cfg["diceUpgrades"] = [u for u in cfg["diceUpgrades"] if u["id"] not in REMOVED_UPGRADES]
    if cfg["presentation"]["contentIconCount"] != cfg["activeContentCount"]:
        raise ValueError("contentIconCount of the baseline differs from activeContentCount")
    cfg["activeContentCount"] = cfg["presentation"]["contentIconCount"] = recount(cfg)

    # services
    for service in cfg["services"]:
        service.update(SERVICE_TEXT.get(service["id"], {}))

    # loot
    for loot in cfg["lootKinds"]:
        if loot["id"] == "L5":
            loot.update(LOOT_L5)

    # modifiers
    for m in cfg["bossModifiers"]:
        m.update(MODIFIER_TEXT.get(m["id"], {}))

    # stage targets (W6)
    for stage in cfg["stages"]:
        index = int(stage["stageId"].split("_")[1])
        if index in STAGE_TARGETS:
            value = STAGE_TARGETS[index]
            if stage["stageKind"] == "pressure":
                stage["riskTarget"] = str(value * 3 // 2)
            stage["normalTarget"] = str(value)

    check(cfg)
    return cfg


def recount(cfg):
    """activeContentCount = cards + items + services + die upgrades (185 in p1.1.2 = 150 + 13 + 11 + 11)."""
    return len(cfg["controllers"]) + len(cfg["consumables"]) + len(cfg["services"]) + len(cfg["diceUpgrades"])


def check(cfg):
    ids = [c["id"] for c in cfg["controllers"]]
    if len(ids) != len(set(ids)) or set(ids) & set(cfg["removedControllerIds"]):
        raise ValueError("controller ids collide with the removed list")
    if len(ids) != 150:
        raise ValueError(f"expected 150 cards, got {len(ids)}")
    rare = [c for c in cfg["controllers"] if c["rarity"] == "rare"]
    if len(rare) != 31:
        raise ValueError(f"expected 31 rare cards (34 - 5 demoted - C79 + C157 + C158 + C142), got {len(rare)}")
    if any(u["id"] in REMOVED_UPGRADES for u in cfg["diceUpgrades"]):
        raise ValueError("removed upgrade still offered")
    for card in cfg["controllers"]:
        if card["id"] == "C115" and set(card["parameters"].get("upgradeIds", [])) & set(REMOVED_UPGRADES):
            raise ValueError("C115 draws a removed upgrade")
    text = json.dumps(cfg, ensure_ascii=False)
    for word in FORBIDDEN_WORDS:
        if word in text:
            raise ValueError("removed content still named: " + word)
    for cid in REMOVED_CARDS + REMOVED_UPGRADES:
        if f'"{cid}"' in text.replace(f'"removedControllerIds": {json.dumps(cfg["removedControllerIds"])}', "") \
                .replace(f'"removedUpgradeIds": {json.dumps(cfg["removedUpgradeIds"])}', ""):
            raise ValueError("removed id still referenced: " + cid)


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
    print(f"wrote p1.1.3: {len(text.encode('utf-8'))} bytes" + (" (stage targets are provisional)" if TARGETS_PROVISIONAL else ""))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
