import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import v114_text_audit as audit


class TextAuditTests(unittest.TestCase):
    def test_comments_and_escaped_strings_are_lexed(self):
        source = 'class A {\n public string Say() {\n // "不是界面文字"\n return "甲\\n乙"; }\n}'
        self.assertEqual(audit.tokens(source), {("Say", "甲\n乙"):1})

    def test_same_literal_different_price_requires_review(self):
        old = 'public string Label() => "价格 " + quote;'
        new = 'public string Label() => "价格 " + (quote + 1);'
        self.assertEqual(audit.delta(old, new), [])
        evidence = audit.source_drift(new.encode(), old.encode())
        self.assertEqual(evidence["literalChanges"], 0)
        self.assertIn("quote + 1", evidence["firstChangedLines"][1])

    def test_changed_key_or_label_is_visible(self):
        src = 'public string Hotkey() => "提交 [" + Binding("Submit") + "]";'
        changed = src.replace("Submit", "Lock").replace("提交", "锁定")
        self.assertEqual(len(audit.delta(src, changed)), 4)

    def test_editorial_before_after_and_reason_all_match(self):
        row = "| 范围 | 原文 | 实装 | 理由 |"
        approved = audit.tables(row)
        for text in ["", row + "\n" + row, row.replace("原文","旧"), row.replace("实装","新"), row.replace("理由","另")]:
            self.assertEqual(audit.verify_rows(["范围"], approved, audit.tables(text)), ["范围"])

    def test_only_reviewed_bold_font_bytes_and_glyph_changes_are_accepted(self):
        path = audit.BOLD_CHARS
        record = json.loads(Path(audit.__file__).with_name("v114_text_review.json").read_bytes())["boldCharacterInput"]
        old = audit.contents("cd0dd745", [path])[path]
        new = audit.contents("82e54581", [path])[path]
        self.assertIsNone(audit.serialized_issue(path, old, new, old, record))
        for name, left, right, index in (
                (path, old, new + b" ", record), (path, old + b" ", new, record),
                (path, old, old, record), (path, old, None, record),
                (path.replace("bold_chars", "title_chars"), old, new, record),
                (path, old, new, {**record, "added": record["added"][1:]})):
            with self.subTest(name=name, index=index):
                self.assertIsNotNone(audit.serialized_issue(name, left, right, old, index))

    def test_empty_arrays_and_duplicate_ids_are_distinct(self):
        self.assertEqual(list(audit.empty_containers({"cards": [{"id":"C02", "tips":[]}]})),
                         [("cards[C02].tips", "list")])
        with self.assertRaisesRegex(ValueError, "Duplicate item"):
            dict(audit.leaves([{"id":"C02"}, {"id":"C02"}]))

    def test_reviewed_serialized_changes_require_exact_fields_and_bytes(self):
        review = json.loads(Path(audit.__file__).with_name("v114_text_review.json").read_bytes())
        records = review["serializedReviews"]
        old, new = (audit.contents(review[rev], records) for rev in ("base", "head"))
        for path, entry in records.items():
            with self.subTest(path=path):
                a, b = old[path], new[path]
                self.assertIsNone(audit.reviewed_asset_issue(a, b, entry))
                self.assertIsNotNone(audit.reviewed_asset_issue(a, b + b"  m_Text: BAD\n", entry))
                if entry["kind"] == "replacement":
                    self.assertIsNotNone(audit.reviewed_asset_issue(a, b, {**entry, "occurrences":0}))
                elif entry["kind"] == "bold-atlas":
                    self.assertIsNotNone(audit.reviewed_asset_issue(a, b, {**entry, "added":"x"}))
                    self.assertIsNotNone(audit.reviewed_asset_issue(a, b, {**entry, "atlasPixelSha256":["", ""]}))
                else:
                    self.assertIsNone(a)
                    self.assertIsNotNone(audit.reviewed_asset_issue(b, b, entry))
                    prop = b"  m_Shader:" if entry["kind"] == "new-material" else b"  chipCompact:"
                    self.assertIsNotNone(audit.reviewed_asset_issue(a, b.replace(prop, b"  m_Text:"), entry))
        path = next(iter(records))
        self.assertIsNotNone(audit.serialized_issue("unknown.asset", old[path], new[path], new[path],
                                                    review["boldCharacterInput"], records))

    def test_real_catalog_checks_rule_wording_and_tip_count(self):
        review = json.loads(Path(audit.__file__).with_name("v114_text_review.json").read_bytes())
        base = audit.contents(review["base"], [audit.CONFIG])[audit.CONFIG]
        blobs = audit.contents(review["head"], [audit.CARDS, audit.FACE, audit.TEXT])
        sample = json.loads(blobs[audit.CARDS])
        expected = audit.config_contract(blobs, base, review["sampleIds"])
        self.assertEqual(expected[audit.CARDS, "cards[C29].faceText"], "顺子只要4连")
        for change in ["numeric", "missing-tip", "scope"]:
            with self.subTest(change=change):
                candidate = json.loads(json.dumps(sample))
                card = next(c for c in candidate["cards"] if c["id"] == "C29")
                if change == "numeric":
                    card["faceText"] = "顺子只要3连"
                elif change == "missing-tip":
                    card["tips"].pop()
                else:
                    candidate["menuOnly"]["id"] = "C47"
                altered = {**blobs, audit.CARDS:json.dumps(candidate).encode()}
                with self.assertRaises(ValueError):
                    audit.config_contract(altered, base, review["sampleIds"])
