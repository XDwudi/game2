"""W21 font source and generated text contracts."""

import json
import unittest
import tempfile
from pathlib import Path

from fontTools.ttLib import TTFont
from tools.v21_title_chars import FONTS, GAME, ROOT, character_sets, manifest, sha


class TitleFontInputsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.title, cls.bold = character_sets()

    def test_versioned_character_files_match_game_inputs(self):
        for chars, name in ((self.title, "title_chars"), (self.bold, "bold_chars")):
            self.assertEqual(chars, "".join(sorted(set(chars))))
            self.assertEqual(chars + "\n", (FONTS / f"Themes/{name}.txt").read_text(encoding="utf-8"))
        self.assertLessEqual(set(self.title), set(self.bold))

    def test_every_configured_name_is_covered(self):
        config = json.loads((GAME / "Data/P0Config.json").read_text(encoding="utf-8"))
        for category, items in config.items():
            if not isinstance(items, list):
                continue
            for item in items:
                if isinstance(item, dict):
                    for key in ("displayName", "title"):
                        with self.subTest(category=category, name=item.get(key)):
                            self.assertLessEqual(set(item.get(key, "")), set(self.title))

    def test_actual_card_copy_roles_and_unlock_primary_button(self):
        sample = json.loads((GAME.parent / "Resources/Data/CardText114.json").read_bytes())
        config = json.loads((GAME / "Data/P0Config.json").read_bytes())
        self.assertEqual(len(sample["cards"]), 153)  # p1.1.5: 150 + C159-C161
        self.assertEqual({c["id"] for c in sample["cards"]}, {c["id"] for c in config["controllers"]})
        self.assertEqual(sample["menuOnly"]["id"], "C48")
        for card in [*sample["cards"], sample["menuOnly"]]:
            texts = [card["faceValue"], card["faceText"], card.get("effect", ""),
                     *card.get("tips", []), *card.get("more", [])]
            self.assertLessEqual(set("".join(texts)), set(self.bold), card["id"])
        self.assertLessEqual(set("撤回 · 免费钥匙串剩0123456789"), set(self.title))
        self.assertLessEqual(set("自选改造 · 本店还剩次"), set(self.title))
        # V1.1.8: the main buttons that Primary16 draws (去选骰子 was printed with a 去 of another font).
        self.assertLessEqual(set("去选骰子 · 3 金币升级应用 · 15秒确认"), set(self.title))

    def test_sample_only_glyphs_and_future_controller_fields_keep_their_roles(self):
        with tempfile.TemporaryDirectory() as directory:
            assets = Path(directory)
            game = assets / "Game"
            (game / "Data").mkdir(parents=True)
            (game / "Fonts").mkdir()
            (assets / "Resources/Data").mkdir(parents=True)
            (game / "Fonts/DiceChinese.asset").write_text("  m_Unicode: 20164\n")
            config = {"controllers": [{"id": "C01", "displayName": "颀", "faceText": "麴", "faceValue": "⇋"}]}
            (game / "Data/P0Config.json").write_text(json.dumps(config))
            # Non-CJK values and symbols can reach a printed badge without any CJK literal.
            sample = {"cards": [{"id": "氪", "faceText": "蕤", "faceValue": "⁂", "effect": "畲",
                                 "tips": ["䴓"], "more": ["鄠"]}],
                      "menuOnly": {"id": "C48", "faceText": "鸻", "faceValue": "㊀"}}
            (assets / "Resources/Data/CardText114.json").write_text(json.dumps(sample))
            title, bold = character_sets(game)
            self.assertIn("颀", title)
            self.assertIn(chr(20164), bold)
            self.assertNotIn("氪", bold)
            self.assertLessEqual(set("麴⇋蕤⁂畲䴓鄠鸻㊀"), set(bold))
            self.assertTrue(set("麴⇋蕤⁂畲䴓鄠鸻㊀").isdisjoint(title))

    def test_manifest_contains_verified_licenses_and_sources(self):
        current = manifest()
        self.assertEqual(current, json.loads((FONTS / "fonts_manifest.json").read_text(encoding="utf-8")))
        self.assertEqual(6, len(current["fonts"]))
        self.assertEqual(["LiberationSans-OFL.txt"], [f["packageFile"] for f in current["ifIncludedInBuild"]])
        for entry in current["fonts"] + current["ifIncludedInBuild"]:
            with self.subTest(font=entry["name"]):
                self.assertTrue(entry["copyright"] and entry["version"] and entry["source"])
                self.assertEqual(entry["licenseSha256"], sha(ROOT / entry["licenseFile"]))
                self.assertEqual(entry["fontSha256"], sha(ROOT / entry["fontFile"]))

    def test_theme_font_sources_cover_the_current_titles(self):
        entries = manifest()["fonts"][2:]
        fallback = set("²·‹›←↑→↓≈≤≥◆◇●✓")
        expected = {"sancai": fallback, "comic": fallback - {"·"}, "deco": fallback, "glass": set()}
        for entry in entries:
            path = ROOT / entry["fontFile"]
            with self.subTest(theme=path.parent.name), TTFont(path) as font:
                covered = set(map(chr, font.getBestCmap()))
                self.assertEqual(expected[path.parent.name], set(self.title) - covered)


if __name__ == "__main__":
    unittest.main()
