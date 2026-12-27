"""Contracts of tools/v117_rules.py: the sentences of the p1.1.7 files (docs/specs/v117/RULES_DELTA.md 5) and what the
module refuses. tests/test_v117_config.py binds the files to the generator and lists every rule change (dice kinds, sets).
Since V1.1.8 (docs/specs/v118/TEST_CHANGES.md) the active files have new sentences; what is read here is the output of the
p1.1.7 generator, whose bytes tests/test_v117_config.py pins. tests/test_v118_rules.py checks the numbers of the new texts.
"""
import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
import test_v116_diamond_text as diamond_text  # noqa: E402
import v116_config  # noqa: E402
import v117_config  # noqa: E402
import v117_rules as rules  # noqa: E402


def active():
    return v117_config.build()


class V117RulesTextTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg, cls.catalog = active()
        cls.old, cls.old_catalog = v116_config.build()

    def test_the_sentences_of_the_seven_sets(self):
        # RULES_DELTA 4 and 5-c, in the order of 4-a.
        self.assertEqual([
            ("std", "标准骰组", "5颗标准骰。"), ("red", "赤红骰组", "5颗骰子，1、2、4点是红面。"), ("elite", "精兵骰组", "只有3颗标准骰。"),
            ("ladder", "阶梯骰组", "5颗骰子，每颗只有两个相邻点数。"), ("pairs", "成双骰组", "5颗标准骰。"), ("gold", "黄金骰组", "5颗标准骰，6点都是黄金面。"),
            ("oct", "八面骰组", "5颗八面骰，点数1～8；商店里的新骰子有一半是八面骰。")], [(s["id"], s["displayName"], s["shortText"]) for s in self.cfg["startingSets"]])
        for s in self.cfg["startingSets"]:
            self.assertLessEqual(len(s["shortText"]), 28)

    def test_texts_name_what_the_rules_name(self):
        rows = {r["id"]: r for r in self.catalog["cards"]}

        def words(cid, diamond=False):
            r = rows[cid]["diamond"] if diamond else rows[cid]
            return "\n".join([r["faceValue"], r["faceText"], r["effect"], *r["tips"], *r["more"]])

        # 2.2-a: the caps by kind; 2.2-b: C07 between the kinds; 2.3-a: C34 from 4 up; 2.4-b: the star pip of C137.
        for cid in ("C36", "C120", "C126"):
            self.assertIn("八面骰 8 点", words(cid), cid)
        self.assertIn("六面骰和八面骰之间也能复制", words("C07"))
        self.assertIn("4点以上", words("C34"))
        self.assertIn("1～8", words("C137"))
        for diamond in (False, True):   # 2.4: C12 on a seven
            self.assertIn("八面骰的 7 点按 8 点算", words("C12", diamond))
        self.assertIn("八面骰最大 8 点", words("C126", True))
        # 2.2-d: the diamond of C119 rewrites every other face of the die, whatever its kind.
        self.assertIn("其余各面", words("C119", True))
        for cid in rows:
            for diamond in (False, True):
                with self.subTest(card=cid, diamond=diamond):
                    self.assertNotRegex(words(cid, diamond), "六面的|六个面|其余五面")
        boss = next(b for b in self.cfg["bossModifiers"] if b["id"] == "B40")
        self.assertIn("1↔8", boss["details"])

    def test_changed_sentences_keep_the_limits(self):
        # RULES_DELTA 5: a detail row holds at most 28 characters, a card face 16.
        for row in self.catalog["cards"]:
            for r in (row, row["diamond"]):
                with self.subTest(card=row["id"], diamond=r is not row):
                    self.assertLessEqual(max(map(len, (r["faceValue"], r["faceText"]))), 16)
                    self.assertLessEqual(max(map(len, [*r["tips"], *r["more"], ""])), 28)

    def test_the_generator_refuses_a_baseline_without_the_sentences_it_replaces(self):
        data, catalog = copy.deepcopy((self.old, self.old_catalog))
        row = next(r for r in catalog["cards"] if r["id"] == "C07")
        row.update(json.loads(json.dumps(row, ensure_ascii=False).replace("六面的点数、颜色", "别的句子")))
        with self.assertRaises(Exception):
            rules.apply(data, catalog)
        with self.assertRaises(Exception):
            rules.apply(*active())   # applied twice


class DiamondText117Tests(diamond_text.DiamondTextTests):
    """Every check of the p1.1.6 diamond text, run on the p1.1.7 files. What differs is written out here."""

    x_expect = {**diamond_text.X_EXPECT,
                "C118": [("effect", "所有面都染成", "has")],
                # one star: two faces; the diamond: every other face of the die (five or seven), so no number
                "C119": [("faceText", "其余各面变成朝上点数", "has"), ("effect", "其余各面都变成朝上的点数", "has"), ("faceText", "{faces}面变成朝上点数", "gone")],
                # the highest pip of the die's own kind, 6 or 8, so no number
                "C126": [("effect", "永久变最大点", "has"), ("effect", "基础分+{baseAddPerPoolDie}", "has"), ("faceText", "每颗+{baseAddPerPoolDie}", "has")],
                # S2 F2, F4: one first sentence per card, 张 for cards and 件 for items
                "C110": [("faceText", "送{itemsPerStage}件", "both"), ("effect", "获得{itemsPerStage}件", "both")],
                "C111": [("faceText", "道具{giftPicks}件全拿", "has"), ("effect", "附赠{giftChoices}件道具，可以全拿", "has"),
                         ("faceText", "{choices}选{picks}", "gone"), ("effect", "{choices}选{picks}", "gone")],
                "C114": [("faceText", "随机{enchantsPerBoss}张", "both"), ("effect", "随机{enchantsPerBoss}张", "both")],
                "C116": [("faceText", "送{dicePerBoss}颗", "both"), ("effect", "获得{dicePerBoss}颗", "both"), ("effect", "未满{maxPermanentDice}颗", "has")]}
    test_the_generator_refuses_rows_the_catalog_cannot_carry = None   # about tools/v116_diamond_text.py alone
    test_cp1_table_is_current = None                                   # the V1.1.6 CP1 document

    @classmethod
    def files(cls):
        return active()

    def check_source(self):
        # The diamond text of a card the rules table does not name is the p1.1.6 text, unless a later package changed it.
        built = {r["id"]: r["diamond"] for r in v117_config.build()[1]["cards"]}
        for cid, row in self.rows.items():
            self.assertEqual(built[cid], row["diamond"], cid)


if __name__ == "__main__":
    unittest.main()
