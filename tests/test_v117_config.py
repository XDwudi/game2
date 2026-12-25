"""Contracts of tools/v117_config.py: the active game files, the list of every difference from p1.1.6 that is not text, and
the five new names (docs/specs/v117/RULES_DELTA.md 1, 2, 4, 5, 6; docs/specs/v117/DEV_PLAN.md 3;
docs/specs/v117/briefs/S1_SHOP_LAYOUT.md S1-5, S1-6).

Since V1.1.7 this file binds the active P0Config.json and CardText114.json; tests/test_v116_config.py keeps the p1.1.6
generator bound to the files that shipped as p1.1.6.
"""
import json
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
# Whose sentences changed, and where it is asked for: RULES_DELTA 5 (the rules) and the five shop names (S1).
RULES_TEXT = {"C07", "C26", "C34", "C35", "C36", "C38", "C80", "C92", "C93", "C120", "C123", "C126", "C127", "C137",
              "I03", "I04", "U01", "U02", "U08", "B16", "B40", "L5"}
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
    "std": one_set([PLAIN] * 5, ""), "red": one_set([RED] * 5, "C25", 4, 6), "elite": one_set([PLAIN] * 3, "C103", 4, 6),
    "ladder": one_set(["1r 1r 1r 2b 2b 2b", "2b 2b 2b 3b 3b 3b", "3b 3b 3b 4r 4r 4r", "4r 4r 4r 5b 5b 5b", "5b 5b 5b 6b 6b 6b"], "C83"),
    "pairs": one_set([PLAIN] * 5, "C86"), "gold": one_set(["1r 2b 3b 4r 5b 6bg"] * 5, "C89", 4, 6),
    "oct": one_set(["1r 2b 3b 4r 5b 6b 7r 8b"] * 5, "C81", 4, 6, 50)}


def live_files():
    for pattern in ("*.cs", "*.json", "*.txt", "*.asset", "*.unity", "*.prefab"):
        for path in ASSETS.rglob(pattern):
            if path.name in RECORDS or path.name.startswith("GoldenScores") or path.stat().st_size > 4_000_000:
                continue
            yield path


class V117ConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old, cls.old_catalog = build.baseline()
        cls.cfg, cls.catalog = build.build()

    def test_active_files_are_the_generator_output(self):
        self.assertEqual(v113_config.render(self.cfg).encode("utf-8"), build.CONFIG.read_bytes())
        self.assertEqual(v113_config.render(self.catalog).encode("utf-8"), build.CATALOG.read_bytes())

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
        self.assertEqual(CATALOG_TEXT, {k for k in new if new[k] != old[k]})
        self.assertEqual({k: v for k, v in self.old_catalog.items() if k != "cards"}, {k: v for k, v in self.catalog.items() if k != "cards"})
        # Sentences only: the same fields everywhere, except the detail rows RULES_DELTA 5 adds.
        longer = {k for k in new if any(len(new[k][f]) != len(old[k][f]) or len(new[k]["diamond"][f]) != len(old[k]["diamond"][f]) for f in ("tips", "more"))}
        self.assertEqual({"C07", "C80", "C127"}, longer)

    def test_the_five_new_names_and_nothing_else_changed(self):
        expected = {"O01": ("扩充道具栏", "道具栏多 1 格（最多 5 格）。"), "O08": ("扩充卡牌栏", "卡牌栏位多 1 个（最多 7 个）。"),
                    "O06": ("道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。"), "O05": ("卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。"),
                    "I06": ("加赛一手", "本关多提交 1 次。")}
        entries = lambda cfg: {e["id"]: e for g in ("controllers", "consumables", "services", "diceUpgrades", "lootKinds", "bossModifiers") for e in cfg[g]}
        old, new = entries(self.old), entries(self.cfg)
        self.assertEqual(set(expected) | {"B27", "B33"}, SHOP_TEXT)
        self.assertEqual(SHOP_TEXT | RULES_TEXT, {k for k in new if new[k] != old[k]})   # RULES_TEXT: package R1
        for cid, (name, first) in expected.items():
            with self.subTest(entry=cid):
                self.assertEqual((name, first), (new[cid]["displayName"], new[cid]["shortText"]))
                self.assertLessEqual(len(first), 28)
                self.assertEqual(first + "".join(r + "。" for r in new[cid]["details"].split("；")), new[cid]["description"])
        self.assertEqual("增加提交", new["C21"]["displayName"])
        self.assertEqual({"用加赛一手补次数"}, {new["B27"]["hint"], new["B33"]["hint"]})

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
