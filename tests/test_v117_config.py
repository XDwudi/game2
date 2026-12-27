"""Contracts of tools/v117_config.py: the active game files, the list of every difference from p1.1.6 that is not text, and
the five new names (docs/specs/v117/RULES_DELTA.md 1, 2, 4, 5, 6; docs/specs/v117/DEV_PLAN.md 3;
docs/specs/v117/briefs/S1_SHOP_LAYOUT.md S1-5, S1-6).

Since V1.1.8 (docs/specs/v118/TEST_CHANGES.md) tests/test_v118_config.py binds the active P0Config.json and
CardText114.json; this file keeps the p1.1.7 generator bound to the two files that shipped as p1.1.7.
"""
import hashlib
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import v113_config
import v117_config as build
import v117_text
import v118_config

ASSETS = ROOT / "DicePrototype/Assets"
# Records of earlier versions, which keep the names of their time: golden score samples and the v0.5 art production map.
RECORDS = {"asset_map.json"}
# The four names nothing else uses. 增加提交 is also the card C21, so it has a test of its own.
RETIRED = ["道具增加", "扩充栏位", "增加道具", "增加控制"]
# Whose sentences changed, and where it is asked for: RULES_DELTA 5 (the rules) and the five shop names (S1).
RULES_TEXT = {"C07", "C12", "C26", "C34", "C35", "C36", "C38", "C80", "C92", "C93", "C120", "C123", "C126", "C127", "C137",
              "I03", "I04", "I05", "U01", "U02", "U08", "B16", "B40", "L5"}
SHOP_TEXT = {"O01", "O05", "O06", "O08", "I06", "B27", "B33"}
# The catalog also has the diamond text of C118 and C119; the configuration has none.
CATALOG_TEXT = {c for c in RULES_TEXT if c[0] == "C"} | {"C118", "C119"}
D6 = {"id": "d6", "faceIdPrefix": "F", "faceCount": 6, "maxPip": 6, "redPips": [1, 4], "pipRange": [1, 6], "lowRange": [1, 3], "highRange": [4, 6],
      "highSumThreshold": 24, "smallSumThreshold": 13, "maxRepeatThreshold": 3, "sameColorThreshold": 5}
D8 = {"id": "d8", "faceIdPrefix": "E", "faceCount": 8, "maxPip": 8, "redPips": [1, 4, 7], "pipRange": [1, 8], "lowRange": [1, 4], "highRange": [5, 8],
      "highSumThreshold": 40, "smallSumThreshold": 22, "maxRepeatThreshold": 3, "sameColorThreshold": 6}


def set_facts(s):
    """One starting set without its texts; a die is written as pip + colour letter per face, a gold face with a g."""
    facts = {k: v for k, v in s.items() if k not in ("id", "displayName", "shortText", "dice")}
    assert all(set(f) <= {"pipValue", "colorId", "isGold"} for d in s["dice"] for f in d)
    return {**facts, "dice": [" ".join(f"{f['pipValue']}{f['colorId'][0]}{'g' if f.get('isGold') else ''}" for f in d) for d in s["dice"]]}


def one_set(dice, trait=None, slots=5, cap=7, d8=0, cards=(), colors=None, rolls=0):
    """trait=None is a p1.1.6 set, which had neither a trait nor a d8 share."""
    facts = dict(dice=dice, startControllerIds=list(cards), colorLevels=colors or {}, rollsPerHandDelta=rolls, initialControllerSlots=slots, maxOrdinaryControllerSlots=cap)
    return facts if trait is None else dict(facts, traitControllerId=trait, shopD8Percent=d8)


PLAIN, RED = "1r 2b 3b 4r 5b 6b", "1r 2r 3b 4r 5b 6b"
SETS_116 = {
    "std": one_set([PLAIN] * 5), "red": one_set([RED] * 5, colors={"all_red": 2}), "blue": one_set(["1b 2b 3b 4b 5b 6b"] * 5, colors={"all_blue": 2}),
    "ladder": one_set(["1r 1r 2b 2b 3b 3b", "2b 2b 3b 3b 4r 4r", "3b 3b 4r 4r 5b 5b", "4r 4r 5b 5b 6b 6b", PLAIN], cards=["C83"]),
    "elite": one_set([PLAIN] * 4, rolls=1), "crowd": one_set([PLAIN] * 6, cap=6, cards=["C70"])}
SETS_117 = {  # RULES_DELTA 4
    "std": one_set([PLAIN] * 5, ""), "red": one_set([RED] * 5, "C25", 3, 5), "elite": one_set([PLAIN] * 3, "C103", 3, 5),
    "ladder": one_set(["1r 1r 1r 2b 2b 2b", "2b 2b 2b 3b 3b 3b", "3b 3b 3b 4r 4r 4r", "4r 4r 4r 5b 5b 5b", "5b 5b 5b 6b 6b 6b"], "C83", 4, 6),
    "pairs": one_set([PLAIN] * 5, "C86", 4, 6), "gold": one_set(["1r 2b 3b 4r 5b 6bg"] * 5, "C89", 3, 5),
    "oct": one_set(["1r 2b 3b 4r 5b 6b 7r 8b"] * 5, "C81", 3, 4, 50)}
# S2 (docs/specs/v117/briefs/S2_FIXES.md F2, F4): the entries of the configuration whose text changed, and the cards.
LATER_START = {"C51", "C54", "C55", "C56", "C57", "C58", "C59", "C60", "C61", "C62", "C100", "C125", "C129", "C132", "C134"}
START_IN_A_ROW = {"C54", "C100", "C125"}   # the row 得分倍率从 ×… 起 is there already
S2_CARDS = LATER_START | {"C11", "C12", "C47", "C84", "C85", "C99", "C110", "C114", "C133", "C135"}
S2_ENTRIES = S2_CARDS | {"B12", "B25", "B35", "B37", "L6", "O11"}
# Cards whose first sentence in the catalog was another wording than the one the card prints (text proposal 2.4 #5).
TWO_WORDINGS = {"C05", "C07", "C73", "C97", "C110", "C111", "C116", "C138", "C146"}


def live_files():
    for pattern in ("*.cs", "*.json", "*.txt", "*.asset", "*.unity", "*.prefab"):
        for path in ASSETS.rglob(pattern):
            if path.name in RECORDS or path.name.startswith("GoldenScores") or path.stat().st_size > 4_000_000:
                continue
            yield path


def texts(cfg, catalog):
    """Every text of the configuration and the catalog, with where it stands."""
    def walk(value, where):
        if isinstance(value, dict):
            for key, inner in value.items():
                yield from walk(inner, f"{where}.{value.get('id', '')}.{key}")
        elif isinstance(value, list):
            for inner in value:
                yield from walk(inner, where)
        elif isinstance(value, str):
            yield where, value
    yield from walk(cfg, "config")
    yield from walk(catalog, "catalog")


class V117ConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old, cls.old_catalog = build.baseline()
        cls.cfg, cls.catalog = build.build()

    def test_generator_still_reproduces_the_shipped_p117_files(self):
        # Was: test_active_files_are_the_generator_output. V1.1.8 rewrote the texts (tools/v118_config.py), so the p1.1.7
        # generator is compared with the SHA-256 of the files that shipped, no longer with the active files.
        sha = lambda data: hashlib.sha256(v113_config.render(data).encode("utf-8")).hexdigest()
        self.assertEqual("1e5a2c9693a3e3bbe3ca81853de1ceca1cde788ac3b5cbbb1c5baea22225b809", sha(self.cfg))
        self.assertEqual("3085467b1c0118cd25d606079888e5011f8aee621c88db06755368f8d100b890", sha(self.catalog))
        self.assertEqual((sha(self.cfg), sha(self.catalog)), (v118_config.BASE_SHA, v118_config.BASE_CATALOG_SHA))

    def test_every_difference_from_the_shipped_p116_configuration_that_is_not_text(self):
        # Was: test_only_text_differs_from_the_shipped_p116_configuration (package S1). Package R1 brings the rules of
        # RULES_DELTA; here is each of them, and nothing else may differ. Anything new has to be added by hand.
        changes = {path: (a, b) for path, a, b in build.rule_changes(self.old, self.cfg)}
        missing = build.v114_config.MISSING
        self.assertEqual({
            ("configVersion",): ("p1.1.6", "p1.1.7"),                                          # 1-a
            ("saveSchemaVersion",): (12, 13),                                                  # 1-a
            ("dieKinds",): (missing, [D6, D8]),                                                # 2.1, 2.5-c, 2.5-d, 6-a
            ("controllers", "C34", "parameters", "targetPips"): ([4, 5, 6], [4, 5, 6, 7, 8]),  # 2.3-e
            # S2 F3: the titles of three and four red fours change places; rule_diff counts a title as data, the factors stay.
            ("redRewards", 3, "title"): ("榜眼", "探花"),
            ("redRewards", 4, "title"): ("探花", "榜眼"),
            # The words of a price rule count as data too; the price itself stays. The eight-sided set sells one slot (calibration).
            ("services", "O08", "priceRule"): ("8+6×此前购买次数，最多2次", "8+6×此前购买次数，到骰组的上限为止"),
        }, {path: change for path, change in changes.items() if path[0] != "startingSets"})
        # 4, 6-c: the starting sets, whole and in order, before and after.
        for cfg, expected in ((self.old, SETS_116), (self.cfg, SETS_117)):
            self.assertEqual(list(expected), [s["id"] for s in cfg["startingSets"]])
            for s in cfg["startingSets"]:
                with self.subTest(version=cfg["configVersion"], set=s["id"]):
                    self.assertEqual(expected[s["id"]], set_facts(s))
        self.assertTrue(all("isGold" in f for s in self.cfg["startingSets"] for d in s["dice"] for f in d))
        # The numbers p1.1.6 already had for a six-sided die are the ones of d6 (6-a).
        for key in ("pipRange", "lowRange", "highRange", "highSumThreshold", "smallSumThreshold", "maxRepeatThreshold", "sameColorThreshold"):
            self.assertEqual(self.old["generation"][key], D6[key], key)

    def test_only_the_named_cards_changed_in_the_catalog(self):
        old, new = ({r["id"]: r for r in c["cards"]} for c in (self.old_catalog, self.catalog))
        self.assertEqual(list(old), list(new))
        self.assertEqual(CATALOG_TEXT | S2_CARDS | TWO_WORDINGS, {k for k in new if new[k] != old[k]})
        self.assertEqual({k: v for k, v in self.old_catalog.items() if k != "cards"}, {k: v for k, v in self.catalog.items() if k != "cards"})
        # Sentences only: the same fields everywhere, except the detail rows RULES_DELTA 5 adds, the row S2 F2 adds to the cards
        # that start higher in a later chapter (three of them name the start in a row they already have) and the one it takes from C133.
        longer = {k for k in new if any(len(new[k][f]) != len(old[k][f]) or len(new[k]["diamond"][f]) != len(old[k]["diamond"][f]) for f in ("tips", "more"))}
        self.assertEqual({"C07", "C12", "C80", "C126", "C127"} | {"C133"} | LATER_START - START_IN_A_ROW, longer)

    def test_the_five_new_names_and_nothing_else_changed(self):
        expected = {"O01": ("扩充道具栏", "道具栏多 1 格（最多 5 格）。"), "O08": ("扩充卡牌栏", "卡牌栏位多 1 个（上限看骰组）。"),
                    "O06": ("道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。"), "O05": ("卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。"),
                    "I06": ("加赛一手", "本关多提交 1 次。")}
        entries = lambda cfg: {e["id"]: e for g in ("controllers", "consumables", "services", "diceUpgrades", "lootKinds", "bossModifiers") for e in cfg[g]}
        old, new = entries(self.old), entries(self.cfg)
        self.assertEqual(set(expected) | {"B27", "B33"}, SHOP_TEXT)
        self.assertEqual(SHOP_TEXT | RULES_TEXT | S2_ENTRIES, {k for k in new if new[k] != old[k]})   # RULES_TEXT: package R1
        for cid, (name, first) in expected.items():
            with self.subTest(entry=cid):
                self.assertEqual((name, first), (new[cid]["displayName"], new[cid]["shortText"]))
                self.assertLessEqual(len(first), 28)
                self.assertEqual(first + "".join(r + "。" for r in new[cid]["details"].split("；")), new[cid]["description"])
        self.assertEqual("增加提交", new["C21"]["displayName"])
        self.assertEqual({"用加赛一手补次数"}, {new["B27"]["hint"], new["B33"]["hint"]})
        # O08 names no slot count and no number of purchases, because the sets start with and stop at different ones.
        self.assertEqual({"std": 2, "red": 2, "elite": 2, "ladder": 2, "pairs": 2, "gold": 2, "oct": 1},
                         {x["id"]: x["maxOrdinaryControllerSlots"] - x["initialControllerSlots"] for x in self.cfg["startingSets"]})
        self.assertFalse([field for field in ("shortText", "details", "description", "priceRule") if "2 次" in new["O08"][field] or "2次" in new["O08"][field]])

    # ---- S2 F2-F4: text that did not match the rules, one wording per card, 张 and 件 ----

    def test_a_card_has_one_first_sentence_and_one_set_of_details(self):
        cards = {c["id"]: c for c in self.cfg["controllers"]}
        old = {r["id"]: r for r in self.old_catalog["cards"]}
        changed = set()
        for row in self.catalog["cards"]:
            card = cards[row["id"]]
            with self.subTest(card=row["id"]):
                self.assertEqual((card["shortText"], card["faceValue"], card["faceText"]), (row["effect"], row["faceValue"], row["faceText"]))
                self.assertEqual(card["details"], "；".join(row["tips"] + row["more"]))
                for text in (row, row["diamond"]):
                    self.assertLessEqual(len(text["tips"]), 3)
                    for line in text["tips"] + text["more"]:
                        self.assertTrue(0 < len(line) <= 28, line)
                        # The same sentence is not said twice.
                        self.assertNotIn(line, text["effect"])
            if row != old[row["id"]]:
                changed.add(row["id"])
        self.assertEqual(S2_CARDS | TWO_WORDINGS | CATALOG_TEXT, changed)

    def test_the_first_sentences_that_changed_fit_the_limit(self):
        entries = lambda cfg: {e["id"]: e for g in ("controllers", "consumables", "services", "lootKinds", "bossModifiers") for e in cfg[g]}
        old, new = entries(self.old), entries(self.cfg)
        for cid in new:
            if new[cid]["shortText"] != old[cid]["shortText"]:
                self.assertTrue(0 < len(new[cid]["shortText"]) <= 28, cid)

    def test_boss_text_says_what_the_rules_do(self):
        boss = {b["id"]: b for b in self.cfg["bossModifiers"]}
        # The same effect is worded the same way: the slot enchantment is the exception of B06 and B37.
        for bid in ("B06", "B37"):
            self.assertIn("EnchantSilence", boss[bid]["effects"])
            for field in ("shortText", "description"):
                self.assertIn("（不占栏位除外）", boss[bid][field], (bid, field))
        self.assertIn("长出的部分减半", boss["B35"]["shortText"])
        self.assertIn(f"每次付{boss['B12']['amount']}金币，不够就不能重掷", boss["B12"]["shortText"])
        # B40 belongs to the rules package (RULES_DELTA 5): the chances of C34 and C35 look at the printed pips, their points do not.
        self.assertIn("大数致胜、小数出奇的掷骰机会看原点数", boss["B40"]["details"])

    def test_growth_cards_with_a_catch_up_say_that_a_later_copy_starts_higher(self):
        source = (ASSETS / "Game/Core/Rules/ControllerRules.cs").read_text(encoding="utf-8")
        ids = set()
        for name in ("GrowthAdditives", "GrowthMultipliers", "GrowthBases"):
            ids |= set(re.findall(r'"(C\d+)"', re.search(rf"HashSet<string> {name} = .*", source).group(0)))
        self.assertEqual(LATER_START, ids)
        for row in self.catalog["cards"]:
            for text in (row, row["diamond"]):
                says = any("越靠后的章买到" in line and "起步越高" in line for line in text["tips"] + text["more"])
                self.assertEqual(row["id"] in ids, says, row["id"])

    def test_hands_have_the_names_of_the_hand_table_and_no_removed_boss_is_named(self):
        names = {h["displayName"] for h in self.cfg["handDefinitions"]}
        self.assertTrue({"三条带一对", "三对子", "四对子"} <= names)
        for where, text in texts(self.cfg, self.catalog):
            self.assertNotRegex(text, r"葫芦|三对(?!子)|四对(?!子)|白干", where)

    def test_cards_are_counted_in_zhang_and_items_in_jian(self):
        for where, text in texts(self.cfg, self.catalog):
            self.assertNotRegex(text, r"[0-9一两三四几每各]\s?[件个](随机)?(无附魔的)?(卡牌|卡)(?!牌?栏)|[0-9一两三四几每各]\s?[个张](随机)?道具(?!栏)", where)

    def test_red_group_titles(self):
        old, new = self.old["redRewards"], self.cfg["redRewards"]
        self.assertEqual(["探花", "榜眼", "状元"], [r["title"] for r in new if r["count"] in (3, 4, 5)])
        self.assertEqual([(r["count"], r["factor100"]) for r in old], [(r["count"], r["factor100"]) for r in new])

    # ---- S1-5: no live file uses an old name for one of the five ----

    def test_four_retired_names_are_gone_from_the_project(self):
        found = []
        for path in live_files():
            text = path.read_text(encoding="utf-8", errors="ignore")
            found += [f"{path.relative_to(ROOT)}: {name}" for name in RETIRED if name in text]
        self.assertEqual([], found)

    def test_the_old_item_name_is_left_to_the_card_only(self):
        # 增加提交 stays the card C21, and 不增加提交栏 is an ordinary sentence. Everywhere else it would mean the item I06.
        cfg = json.loads(build.CONFIG.read_text(encoding="utf-8"))
        owners = {e["id"] for v in cfg.values() if isinstance(v, list) for e in v
                  if isinstance(e, dict) and "id" in e and "增加提交" in json.dumps(e, ensure_ascii=False).replace("不增加提交栏", "")}
        self.assertEqual({"C21", "C22"}, owners)
        rows = json.loads(build.CATALOG.read_text(encoding="utf-8"))["cards"]
        self.assertEqual({"C22"}, {r["id"] for r in rows if "增加提交" in json.dumps(r, ensure_ascii=False)})
        # In code the word stands only where the card is meant; today no source file says it.
        code = [str(p.relative_to(ROOT)) for p in live_files() if p.suffix == ".cs" and "增加提交" in p.read_text(encoding="utf-8", errors="ignore")]
        self.assertEqual([], code)

    def test_generator_text_table_matches_the_names(self):
        self.assertEqual({"O01", "O05", "O06", "O08", "I06"}, set(v117_text.NAMES))


if __name__ == "__main__":
    unittest.main()
