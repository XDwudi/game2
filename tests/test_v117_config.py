"""Contracts of tools/v117_config.py: the active game files, text-only changes in package S1, and the five new names
(docs/specs/v117/DEV_PLAN.md 3; docs/specs/v117/briefs/S1_SHOP_LAYOUT.md S1-5, S1-6).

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

    def test_only_text_differs_from_the_shipped_p116_configuration(self):
        # The rules package replaces this test by its own list of rule changes.
        self.assertEqual([], list(build.rule_changes(self.old, self.cfg)))
        self.assertEqual(("p1.1.6", 12), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))
        self.assertEqual(self.old_catalog, self.catalog)

    def test_the_five_new_names_and_nothing_else_changed(self):
        expected = {"O01": ("扩充道具栏", "道具栏多 1 格（最多 5 格）。"), "O08": ("扩充卡牌栏", "卡牌栏位多 1 个（最多 7 个）。"),
                    "O06": ("道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。"), "O05": ("卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。"),
                    "I06": ("加赛一手", "本关多提交 1 次。")}
        entries = lambda cfg: {e["id"]: e for g in ("controllers", "consumables", "services", "diceUpgrades", "lootKinds", "bossModifiers") for e in cfg[g]}
        old, new = entries(self.old), entries(self.cfg)
        self.assertEqual(set(expected) | {"B27", "B33"}, {k for k in new if new[k] != old[k]})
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
