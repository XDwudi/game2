"""Contracts of tools/v117_config.py: the active game files, text-only changes in package S1, and the five new names
(docs/specs/v117/DEV_PLAN.md 3; docs/specs/v117/briefs/S1_SHOP_LAYOUT.md S1-5, S1-6).

Since V1.1.7 this file binds the active P0Config.json and CardText114.json; tests/test_v116_config.py keeps the p1.1.6
generator bound to the files that shipped as p1.1.6.
"""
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

ASSETS = ROOT / "DicePrototype/Assets"
# Records of earlier versions, which keep the names of their time: golden score samples and the v0.5 art production map.
RECORDS = {"asset_map.json"}
# The four names nothing else uses. 增加提交 is also the card C21, so it has a test of its own.
RETIRED = ["道具增加", "扩充栏位", "增加道具", "增加控制"]
# S2 (docs/specs/v117/briefs/S2_FIXES.md F2, F4): the entries of the configuration whose text changed, and the cards.
LATER_START = {"C51", "C54", "C55", "C56", "C57", "C58", "C59", "C60", "C61", "C62", "C100", "C125", "C129", "C132", "C134"}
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

    def test_active_files_are_the_generator_output(self):
        self.assertEqual(v113_config.render(self.cfg).encode("utf-8"), build.CONFIG.read_bytes())
        self.assertEqual(v113_config.render(self.catalog).encode("utf-8"), build.CATALOG.read_bytes())

    def test_only_text_differs_from_the_shipped_p116_configuration(self):
        # S2 F3: the titles of three and four red fours change places; rule_diff counts a title as data, the factors stay.
        # The rules package adds its own list of rule changes here.
        self.assertEqual([(("redRewards", 3, "title"), "榜眼", "探花"), (("redRewards", 4, "title"), "探花", "榜眼")],
                         [(tuple(p), a, b) for p, a, b in build.rule_changes(self.old, self.cfg)])
        self.assertEqual(("p1.1.6", 12), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))

    def test_the_five_new_names_and_nothing_else_changed(self):
        expected = {"O01": ("扩充道具栏", "道具栏多 1 格（最多 5 格）。"), "O08": ("扩充卡牌栏", "卡牌栏位多 1 个（最多 7 个）。"),
                    "O06": ("道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。"), "O05": ("卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。"),
                    "I06": ("加赛一手", "本关多提交 1 次。")}
        entries = lambda cfg: {e["id"]: e for g in ("controllers", "consumables", "services", "diceUpgrades", "lootKinds", "bossModifiers") for e in cfg[g]}
        old, new = entries(self.old), entries(self.cfg)
        self.assertEqual(set(expected) | {"B27", "B33"} | S2_ENTRIES, {k for k in new if new[k] != old[k]})
        for cid, (name, first) in expected.items():
            with self.subTest(entry=cid):
                self.assertEqual((name, first), (new[cid]["displayName"], new[cid]["shortText"]))
                self.assertLessEqual(len(first), 28)
                self.assertEqual(first + "".join(r + "。" for r in new[cid]["details"].split("；")), new[cid]["description"])
        self.assertEqual("增加提交", new["C21"]["displayName"])
        self.assertEqual({"用加赛一手补次数"}, {new["B27"]["hint"], new["B33"]["hint"]})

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
        self.assertEqual(S2_CARDS | TWO_WORDINGS, changed)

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
        # B40 belongs to the rules package.
        self.assertEqual({b["id"]: b for b in self.old["bossModifiers"]}["B40"], boss["B40"])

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
