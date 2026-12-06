"""Source contracts for the approved V1.1.4 rollout, independent of the rendered glyph tests."""
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import v113_config
import v114_config as build
import v114_text_audit as audit


class FullCardCopyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old = build.baseline()
        cls.editorial = (build.SPEC / "TEXT_CHANGES.md").read_text(encoding="utf8")
        cls.cfg, cls.catalog = build.full_text(cls.old,cls.editorial)
        cls.cards = {card["id"]:card for card in cls.catalog["cards"]}

    def test_active_files_and_each_card_match_the_signed_contract(self):
        # Since V1.1.5 the active files are p1.1.5 (tests/test_v115_config.py binds them to tools/v115_config.py).
        # The p1.1.4 contract is checked against the bytes shipped in p1.1.4 (git db5b615b), which
        # tools/v115_config.py also builds on.
        released = {"config": "a8808ca509b9b60da8ce9ce4e2b21f1506f5117d9e66afe885dbb367587ccad8",
                    "catalog": "c84961c7719dc061e44fef6e083e5ec1a6422b55ce155c19f9c03ee743c62903"}
        rendered = {"config": v113_config.render(self.cfg), "catalog": v113_config.render(self.catalog)}
        self.assertEqual(released, {k: hashlib.sha256(v.encode("utf-8")).hexdigest() for k, v in rendered.items()})
        self.assertEqual(len(self.cards),150)
        self.assertEqual({c["id"] for c in self.cfg["controllers"]},self.cards.keys())
        for c in self.cfg["controllers"]:
            copy = self.cards[c["id"]]
            self.assertTrue(0 < len(c["faceText"]) <= 16)
            self.assertEqual((copy["faceText"],copy["faceValue"]), (c["faceText"],c["faceValue"]))
            self.assertEqual("；".join(copy["tips"]+copy["more"]),c["details"])
            self.assertLessEqual(len(copy["tips"]),3)
            self.assertTrue(all(0 < len(s) <= 28 for s in copy["tips"]+copy["more"]))

    def test_first_three_item_detail_entries_are_the_signed_hover_rows(self):
        rows = {r[0].split()[0]:r for r in build.table_rows(self.editorial)
                if len(r)==5 and r[0].startswith("I") and r[0].split()[0][1:].isdigit()}
        for definition in self.cfg["consumables"]:
            if not definition["details"]:
                continue
            row = rows[definition["id"]]
            lines = definition["details"].split("；")
            self.assertEqual(lines[:3],row[2].split("<br>"),definition["id"])
            self.assertEqual(lines[3:],[] if row[3] == "—" else row[3].split("<br>"),definition["id"])

    def test_approved_conditions_keep_the_rule_qualifications(self):
        self.assertEqual(self.cards["C05"]["effect"],"每手1次：投掷次数用完且只剩1～2颗没锁，投掷次数+3")
        self.assertEqual(self.cards["C85"]["effect"],"同一点数至少3颗，牌型倍率+4。四条、豹子也算")
        self.assertIn("每颗永久骰最小的三个面",self.cards["C120"]["effect"])
        self.assertIn("每颗永久骰最大的三个面",self.cards["C121"]["effect"])
        self.assertEqual(self.cards["C123"]["faceText"],"1→2，4、5→3，6→4")
        self.assertIn("只改朝上面",self.cards["C123"]["effect"])

    def test_original_editorial_value_must_match_and_rule_numbers_cannot_be_reworded(self):
        wrong = self.editorial.replace("| 每次有效提交计分后获得1金币。 |","| 每次有效提交计分后获得2金币。 |")
        self.assertNotEqual(wrong,self.editorial)
        with self.assertRaisesRegex(ValueError,"C01.description"):
            build.full_text(self.old,wrong)
        self.assertEqual(list(build.rule_diff(self.old,self.cfg)),[])
        changed = deepcopy(self.cfg)
        changed["controllers"][0]["buyPrice"] += 1
        self.assertEqual(list(build.rule_diff(self.old,changed)),[("controllers",0,"buyPrice")])
        changed["controllers"][0]["parameters"]["description"] = "不属于展示字段"
        self.assertIn(("controllers",0,"parameters","description"),list(build.rule_diff(self.old,changed)))

    def test_source_ledger_preserves_scope_count_whitespace_and_method_bindings(self):
        a = b'public string Title() => "A";'
        b = 'public string Title() => " 提交";'.encode()
        self.assertEqual(audit.release_literal_rows(a,b),{"Title":["—","␠提交"]})
        different_value_source = 'public string Title() => " 提交" + count;'.encode()
        self.assertEqual(audit.release_literal_rows(b,different_value_source),{})
        self.assertIsNotNone(audit.source_drift(different_value_source,b))
