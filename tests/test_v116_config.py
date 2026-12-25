"""Contracts of tools/v116_config.py: the p1.1.6 files (docs/specs/v116/RULES_DELTA.md 1, 4, 5, 6, 9, 10, 12).

Since V1.1.7 (docs/specs/v117/TEST_CHANGES.md) tests/test_v117_config.py binds the active P0Config.json and
CardText114.json; this file keeps the p1.1.6 generator bound to the two files that shipped as p1.1.6.
"""
import hashlib
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import v113_config
import v116_config as build
import v117_config


class V116ConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old, _ = build.baseline()
        cls.cfg, cls.catalog = build.build()

    def test_generator_still_reproduces_the_shipped_p116_files(self):
        # V1.1.7 (package S1; docs/specs/v117/TEST_CHANGES.md): the game files moved on to tools/v117_config.py, so the
        # p1.1.6 generator is compared with the SHA-256 of the files that shipped, no longer with the active files.
        # Was: test_active_files_are_the_generator_output.
        sha = lambda data: hashlib.sha256(v113_config.render(data).encode("utf-8")).hexdigest()
        self.assertEqual("c964283a0d4e4fa79f1396bf35549d92f6c3affc796a756d5c2109d2f5971f76", sha(self.cfg))
        self.assertEqual("53034832060e354a0a9999851a920eb172b3a58d65395be5fde3246949e524ad", sha(self.catalog))
        self.assertEqual((sha(self.cfg), sha(self.catalog)), (v117_config.BASE_SHA, v117_config.BASE_CATALOG_SHA))
        self.assertEqual(("p1.1.6", 12), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))

    def test_p116_facts_of_the_rules_text(self):
        cfg, old = self.cfg, self.old
        # 4-a: L7 joins with weight 15 and one pick; the six older kinds keep their weights (100 together).
        self.assertEqual(["L1", "L2", "L3", "L4", "L5", "L6", "L7"], [k["id"] for k in cfg["lootKinds"]])
        self.assertEqual(old["lootKinds"], cfg["lootKinds"][:6])
        self.assertEqual((15, 1), (cfg["lootKinds"][6]["weight"], cfg["lootKinds"][6]["picks"]))
        self.assertEqual({"kindId": "L7", "firstCycle": 3, "maxPerMainRun": 2, "guaranteeFirstCycle": 4, "guaranteeLastCycle": 7}, cfg["diamondLoot"])
        self.assertEqual({"mergeCopies": 3, "priceMultiplier": 3}, cfg["diamondRules"])
        # 5-a: 29 unique cards, the 25 of p1.1.5 followed by the four new ones.
        self.assertEqual(old["shop"]["uniqueControllerIds"] + ["C74", "C82", "C86", "C149"], cfg["shop"]["uniqueControllerIds"])
        cards, before = {c["id"]: c for c in cfg["controllers"]}, {c["id"]: c for c in old["controllers"]}
        self.assertEqual(list(before), list(cards))
        # 6.1, 6.2: the only one-star parameter changes; every card has diamondParameters that differ from one star.
        changed = {cid for cid in cards if cards[cid]["parameters"] != before[cid]["parameters"]}
        self.assertEqual({"C151", "C158"}, changed)
        self.assertEqual({"echoMultiplier100": 112, "maxRepeatedScores": 20}, cards["C158"]["parameters"])
        self.assertEqual({"additivePerEmptyOrdinarySlot100": 150, "multiplierPerEmptyOrdinarySlot100": 150}, cards["C151"]["parameters"])
        for cid, card in cards.items():
            with self.subTest(card=cid):
                self.assertIsInstance(card["diamondParameters"], dict)
                self.assertFalse([k for k, v in card["diamondParameters"].items() if card["parameters"].get(k) == v])
        # 9, 10, 12-b: six starting sets, the standard one equal to diceDefinition x initialDiceCount; the endless numbers.
        self.assertEqual(["std", "red", "blue", "ladder", "elite", "crowd"], [s["id"] for s in cfg["startingSets"]])
        standard = [{"pipValue": f["pipValue"], "colorId": f["colorId"]} for f in cfg["diceDefinition"]["faces"]]
        self.assertEqual([standard] * cfg["initialDiceCount"], cfg["startingSets"][0]["dice"])
        self.assertEqual(["B31"], cfg["endless"]["excludedModifierIds"])


if __name__ == "__main__":
    unittest.main()
