"""Contracts of tools/v117_rules.py: the rules half of the active p1.1.7 files (docs/specs/v117/RULES_DELTA.md 2, 4, 5, 6).

The expected values are written out from the rules text, not taken from the generator. The game files must be exactly what
the generator writes: tools/v117_config.py when it is there (it adds the shop's texts), else the p1.1.6 baseline plus the
rules (work package R1 before the merge).
"""
import copy
import importlib.util
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
import test_v116_diamond_text as diamond_text  # noqa: E402
import v113_config  # noqa: E402
import v116_config  # noqa: E402
import v117_rules as rules  # noqa: E402


def generated():
    """(configuration, catalog) as the generator of the checkout builds them."""
    if importlib.util.find_spec("v117_config"):
        import v117_config
        return v117_config.build()[:2]
    data, catalog = copy.deepcopy(v116_config.build())
    result = rules.apply(data, catalog)
    return result if result else (data, catalog)


def active():
    return tuple(json.loads(p.read_text(encoding="utf-8")) for p in (v116_config.CONFIG, v116_config.CATALOG))


def faces(die):
    return " ".join(f"{f['pipValue']}{f['colorId'][0]}{'g' if f['isGold'] else ''}" for f in die)


class V117RulesConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg, cls.catalog = active()
        cls.old, cls.old_catalog = v116_config.build()

    def test_active_files_are_the_generator_output(self):
        cfg, catalog = generated()
        self.assertEqual(v113_config.render(cfg).encode("utf-8"), v116_config.CONFIG.read_bytes())
        self.assertEqual(v113_config.render(catalog).encode("utf-8"), v116_config.CATALOG.read_bytes())
        self.assertEqual(("p1.1.7", 13), (cfg["configVersion"], cfg["saveSchemaVersion"]))

    def test_the_two_kinds_of_dice(self):
        # 2.1, 2.5-c, 2.5-d. The six-sided numbers are the ones p1.1.6 has in diceDefinition and generation.
        six, eight = self.cfg["dieKinds"]
        self.assertEqual(("d6", "F", 6, 6, [1, 4]), tuple(six[k] for k in ("id", "faceIdPrefix", "faceCount", "maxPip", "redPips")))
        self.assertEqual(("d8", "E", 8, 8, [1, 4, 7]), tuple(eight[k] for k in ("id", "faceIdPrefix", "faceCount", "maxPip", "redPips")))
        self.assertEqual(([1, 8], [1, 4], [5, 8], 40, 22, 3, 6), tuple(eight[k] for k in ("pipRange", "lowRange", "highRange", "highSumThreshold", "smallSumThreshold", "maxRepeatThreshold", "sameColorThreshold")))
        g = self.old["generation"]
        for key in ("pipRange", "lowRange", "highRange", "highSumThreshold", "smallSumThreshold", "maxRepeatThreshold", "sameColorThreshold"):
            self.assertEqual(g[key], six[key], key)
            self.assertEqual(g[key], self.cfg["generation"][key], key)

    def test_the_seven_starting_sets(self):
        # RULES_DELTA 4: id, trait, slots at the start and at most, dice, percentage of eight-sided dice in the shop.
        plain, eight = "1r 2b 3b 4r 5b 6b", "1r 2b 3b 4r 5b 6b 7r 8b"
        expected = [
            ("std", "", 5, 7, [plain] * 5, 0), ("red", "C25", 4, 6, ["1r 2r 3b 4r 5b 6b"] * 5, 0), ("elite", "C103", 4, 6, [plain] * 3, 0),
            ("ladder", "C83", 5, 7, ["1r 1r 1r 2b 2b 2b", "2b 2b 2b 3b 3b 3b", "3b 3b 3b 4r 4r 4r", "4r 4r 4r 5b 5b 5b", "5b 5b 5b 6b 6b 6b"], 0),
            ("pairs", "C86", 5, 7, [plain] * 5, 0), ("gold", "C89", 4, 6, ["1r 2b 3b 4r 5b 6bg"] * 5, 0), ("oct", "C81", 4, 6, [eight] * 5, 50)]
        got = [(s["id"], s["traitControllerId"], s["initialControllerSlots"], s["maxOrdinaryControllerSlots"], [faces(d) for d in s["dice"]], s["shopD8Percent"]) for s in self.cfg["startingSets"]]
        self.assertEqual(expected, got)
        for s in self.cfg["startingSets"]:
            with self.subTest(set=s["id"]):
                self.assertEqual(([], {}, 0), (s["startControllerIds"], s["colorLevels"], s["rollsPerHandDelta"]))
                self.assertLessEqual(len(s["shortText"]), 28)

    def test_every_rule_number_outside_the_delta_is_p116s(self):
        # Everything but the version, the kinds of dice, the sets, C34's target pips and player text stays what it was.
        new, old = copy.deepcopy(self.cfg), copy.deepcopy(self.old)
        cards = {c["id"]: c for c in new["controllers"]}
        self.assertEqual([4, 5, 6, 7, 8], cards["C34"]["parameters"]["targetPips"])
        self.assertEqual([1, 2, 3], cards["C35"]["parameters"]["targetPips"])
        cards["C34"]["parameters"]["targetPips"] = [4, 5, 6]
        text_keys = {"faceText", "faceValue", "shortText", "details", "description", "displayName", "summary"}

        def strip(value):
            if isinstance(value, dict):
                return {k: strip(v) for k, v in value.items() if k not in text_keys}
            return [strip(v) for v in value] if isinstance(value, list) else value

        for data in (new, old):
            for key in ("configVersion", "saveSchemaVersion", "startingSets", "dieKinds"):
                data.pop(key, None)
        self.assertEqual(strip(old), strip(new))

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
    """Every check of the p1.1.6 diamond text, run on the active p1.1.7 files. What differs is written out here."""

    x_expect = {**diamond_text.X_EXPECT,
                "C118": [("effect", "所有面都染成", "has")],
                # one star: two faces; the diamond: every other face of the die (five or seven), so no number
                "C119": [("faceText", "其余各面变成朝上点数", "has"), ("effect", "其余各面都变成朝上的点数", "has"), ("faceText", "{faces}面变成朝上点数", "gone")]}
    # C126's diamond sentence names both highest pips (RULES_DELTA 5); the alternative is the length p1.1.6 allowed.
    long_effect = {**diamond_text.text.LONG_EFFECT, "C126": "每次提交后，留池骰朝上面永久变最大点；每颗基础分+10。"}
    test_the_generator_refuses_rows_the_catalog_cannot_carry = None   # about tools/v116_diamond_text.py alone
    test_cp1_table_is_current = None                                   # the V1.1.6 CP1 document

    @classmethod
    def files(cls):
        return active()

    def check_source(self):
        # The diamond text of a card the rules table does not name is the p1.1.6 text, unless a later package changed it.
        built = {r["id"]: r["diamond"] for r in generated()[1]["cards"]}
        for cid, row in self.rows.items():
            self.assertEqual(built[cid], row["diamond"], cid)


if __name__ == "__main__":
    unittest.main()
