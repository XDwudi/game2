"""The numbers in the card texts of V1.1.8, computed from the rules: one star and diamond (docs/specs/v118/TEXT_GUIDE.md).

tests/test_v116_diamond_text.py recomputes every signed number of the cards of the classes A, B and U from the parameters the
rules core reads. The same checks run here on the files V1.1.8 made (since V1.2, docs/specs/v12/TEST_CHANGES.md T-215, from the
generator whose bytes tests/test_v118_config.py pins; tests/test_v12_config.py runs them on the active files); the tables below say where a number of the new sentences has no
sign in front of it. The cards of class X (a wider scope instead of a bigger number) and the lengths are checked in
tests/test_v118_config.py, against the texts of p1.1.7 that tests/test_v117_rules.py checks against the rules.
"""
import json
import sys
import unittest
from fractions import Fraction as F
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
import test_v116_diamond_text as diamond_text  # noqa: E402
import v118_config as build  # noqa: E402

# Value positions without a sign in front: (card, field) -> indexes of the numbers in that string.
UNSIGNED = {
    ("C20", "more[0]"): [0],                          # 也会放大这 30 分
    ("C72", "effect"): [0], ("C108", "effect"): [0],  # 点数之和的 3 倍, 点数的 6 倍
    ("C96", "tips[1]"): [1],                          # 上限从 5 变成 10
}
# Fields whose words differ between the stars, with the reason.
EXCEPTIONS = {
    "C34": (("more[1]",), "a diamond counts as four one-star cards"),
    "C35": (("more[1]",), "as C34"),
    "C41": (("faceText", "effect", "more"), "copies by the star of its target, no number of its own"),
    "C53": (("tips",), "the diamond's table has other values, so other shares"),
    "C71": (("tips[1]",), "1.65 x 1.65 is rounded: 约"),
    "C86": (("effect", "tips"), "the example moved to a row of its own"),
    "C87": (("tips[0]",), "rounded: 约"),
    "C89": (("tips[0]",), "rounded: 约"),
    "C151": (("faceValue", "tips[0]"), "one word less to stay within 16 characters; rounded: 约"),
    "C158": (("more[0]",), "a diamond 表里如一 counts each die four times"),
}
# The example of C100: a card of 5 gold.
DERIVED = {**diamond_text.DERIVED,
           "C100": lambda q: [5 * diamond_text.h(q["growthEvent"]) * diamond_text.h(q.get("growthExcessMultiplier100", 100))]}


class V118NumbersTests(diamond_text.DiamondTextTests):
    test_the_generator_refuses_rows_the_catalog_cannot_carry = None   # about tools/v116_diamond_text.py alone
    test_cp1_table_is_current = None                                   # the V1.1.6 CP1 document
    test_lengths = None                                                # tests/test_v118_config.py
    test_class_x_numbers_and_scopes = None                             # tests/test_v118_config.py, see above

    @classmethod
    def files(cls):
        return tuple(json.loads(build.v113_config.render(data)) for data in build.build())

    def setUp(self):
        self.enterContext(patch.object(diamond_text, "UNSIGNED_VALUES", UNSIGNED))
        self.enterContext(patch.object(diamond_text, "DERIVED", DERIVED))
        self.enterContext(patch.object(diamond_text.text, "PATTERN_EXCEPTIONS", EXCEPTIONS))

    def check_source(self):
        built = {r["id"]: r["diamond"] for r in build.build()[1]["cards"]}
        for cid, row in self.rows.items():
            self.assertEqual(built[cid], row["diamond"], cid)

    def test_rewritten_a_b_u_details_hold_the_configured_numbers(self):
        # C53: the chance of every value of both tables, in per cent.
        for star, key in ((self.rows["C53"], "parameters"), (self.rows["C53"]["diamond"], "diamondParameters")):
            units = self.cards["C53"][key]["factorUnits2"]
            told = {}
            for part in "，".join(star["tips"]).replace("、", " ").split("，"):
                words = part.replace("各", "").split(" 约 ")
                for value in words[0].split():
                    told[F(value.removeprefix("×"))] = int(words[1].rstrip("%"))
            self.assertEqual({F(v, 2): round(100 * units.count(v) / len(units)) for v in set(units)}, told)
        # C34 / C35: a diamond counts as diamond / one-star probability points copies.
        for cid in ("C34", "C35"):
            c = self.cards[cid]
            copies = F(c["diamondParameters"]["probabilityPointsPerSource"], c["parameters"]["probabilityPointsPerSource"])
            self.assertIn(f"钻石按 {copies} 张算", self.rows[cid]["diamond"]["more"][1])
        # C158: how often 表里如一 counts each die once more.
        c94 = self.cards["C94"]
        self.assertIn(f"多算 {c94['parameters'].get('oppositePipMultiplier', 1)} 次", self.rows["C158"]["more"][0])
        self.assertIn(f"钻石 {c94['diamondParameters']['oppositePipMultiplier']} 次", self.rows["C158"]["diamond"]["more"][0])


if __name__ == "__main__":
    unittest.main()
