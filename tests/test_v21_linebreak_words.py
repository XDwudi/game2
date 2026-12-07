"""Checks the reviewed W21 lexicon against the live configuration and the face-panel test corpus."""
import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

tool = Path(__file__).resolve().parents[1] / "tools" / "v21_linebreak_words.py"
spec = importlib.util.spec_from_file_location("v21_words", tool)
words = importlib.util.module_from_spec(spec)
spec.loader.exec_module(words)


class LineBreakWordsTests(unittest.TestCase):
    def test_every_protected_word_is_used_in_the_target_text(self):
        count, texts = words.check()
        self.assertGreater(count, 0)
        self.assertGreater(texts, 184 + 39 + 6)

    def test_all_legacy_entries_and_all_sample_fields_are_in_the_corpus(self):
        from collections import Counter
        config = json.loads(words.CONFIG.read_bytes())
        catalog = json.loads(words.SAMPLE.read_bytes())
        legacy = [row["shortText"] for key in words.CATEGORIES for row in config[key]]
        # p1.1.5: the five difficulty descriptions are wrapped with the lexicon too.
        self.assertEqual(len(config["difficulties"]), 5)
        legacy += [row["shortText"] for row in config["difficulties"]]
        samples = []
        for row in catalog["cards"]:
            samples.extend([row["faceValue"], row["faceText"], row["effect"], *row["tips"], *row["more"]])
        samples.extend([catalog["menuOnly"]["faceValue"], catalog["menuOnly"]["faceText"]])
        entries = words.corpus()
        self.assertFalse(Counter(legacy + samples) - Counter(entries))
        self.assertIn("这一面的权重已到上限 5，换一个面", entries)
        self.assertEqual(catalog["menuOnly"]["id"], "C48")
        with tempfile.TemporaryDirectory() as directory:
            future = Path(directory) / "config.json"
            config["controllers"][0].update(faceValue="7⁂", faceText="未来正式卡面")
            future.write_text(json.dumps(config))
            actual = words.corpus(config_path=future)
            self.assertIn("7⁂", actual)
            self.assertIn("未来正式卡面", actual)
            # Badges may contain only digits or just a symbol; preserve both as display text.
            future_catalog = Path(directory) / "cards.json"
            catalog["cards"][0]["faceValue"] = "0007"
            catalog["menuOnly"]["faceValue"] = "▲"
            future_catalog.write_text(json.dumps(catalog))
            actual = words.corpus(sample_path=future_catalog)
            self.assertIn("0007", actual)
            self.assertIn("▲", actual)

    def test_review_report_preserves_non_punctuation_break_contexts(self):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "layouts.tsv"
            target = Path(directory) / "review.tsv"
            source.write_text("theme\tscenario\tid\twidth\tfont\tcap\tlines\n"
                              "swiss\tshop100\tC01\t184\t20\t4\t每次提交后 / 获得1金币。\n"
                              "comic\tshop100\tC02\t186\t20\t4\t获得， / 才能使用。\n", encoding="utf-8")
            self.assertEqual((2, 1), words.report_candidates(source, target))
            self.assertIn("后|获\t次提交后|获得1金\tC01\tswiss", target.read_text(encoding="utf-8"))
