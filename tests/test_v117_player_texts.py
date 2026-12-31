"""The player guide and the release notes of p1.1.7 follow the configuration."""
import copy
import json
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from tools import v117_player_texts as texts

ROOT = texts.ROOT
sys.path.insert(0, str(ROOT / "tools"))
import v113_config
import v118_config

SHIPPED = "fc8c471b0f37635d8a60faafab8164af33099dbf"  # p1.1.6-rc.1


class PlayerTextTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.config = json.loads(v113_config.render(v118_config.build()[0]))   # p1.1.7 as it shipped last (v12 T-217)
        cls.pages = {path: texts.read(ROOT, path) for path in (texts.GUIDE, texts.NOTES)}

    def test_both_texts_are_right_and_write_changes_nothing(self):
        for path, page in self.pages.items():
            self.assertEqual([], texts.problems(path, page, self.config), path)
            self.assertEqual(page, texts.fill(path, page, self.config), path)
            self.assertEqual([], texts.problems(path, texts.fill(path, page, self.config), self.config))

    def test_write_follows_a_changed_configuration_and_check_finds_every_difference(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for path, page in self.pages.items():
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_text(page, "utf-8", newline="\n")
            config = copy.deepcopy(self.config)
            for change, message in (
                    (lambda c: c["startingSets"][6].update(initialControllerSlots=1, maxOrdinaryControllerSlots=9), "八面骰组: card slots 1 个起，最多 9 个"),
                    (lambda c: c["startingSets"][2]["dice"].pop(), "精兵骰组: 2 dice"),
                    (lambda c: c["startingSets"][1].update(traitControllerId="C81"), "赤红骰组: its trait 散兵游勇")):
                self.store(root, config)
                texts.write(root)
                texts.check(root)
                changed = copy.deepcopy(config)
                change(changed)
                self.store(root, changed)
                with self.subTest(message=message), self.assertRaisesRegex(ValueError, re.escape(message)):
                    texts.check(root)
            self.store(root, config)
            guide = root / texts.GUIDE
            guide.write_text(re.sub("(赤红骰组：.*卡牌栏位) .*。", r"\1待定稿。", guide.read_text("utf-8")), "utf-8", newline="\n")
            with self.assertRaisesRegex(ValueError, "no 待定稿"):
                texts.check(root)
            guide.write_text("没有骰组\n", "utf-8")
            with self.assertRaisesRegex(ValueError, "needs one line"):
                texts.write(root)

    def store(self, root, config):
        path = root / texts.CONFIG
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(config, ensure_ascii=False), "utf-8")

    def test_the_stated_effects_are_those_of_the_configuration(self):
        cards = {c["id"]: c for c in self.config["controllers"]}
        # The numbers of each trait as its card gives them, in the order the two texts use.
        for row, numbers in zip(self.config["startingSets"][1:], ([], ["×1.5", "×3", "×5"], ["+20", "+1.5"], ["×2", "×4", "×8"], ["×1.3"], ["+5", "+1"])):
            card = cards[row["traitControllerId"]]
            for number in numbers:
                self.assertIn(number, card["description"].replace(" ", ""), card["displayName"])
            for path, page in self.pages.items():
                line = texts.lines(path, row)[0].search(page)[0]
                self.assertEqual(numbers, re.findall(r"[×+][\d.]+", line), (path, card["displayName"]))
        eight = next(k for k in self.config["dieKinds"] if k["id"] == "d8")
        self.assertEqual((8, 50), (eight["faceCount"], self.config["startingSets"][6]["shopD8Percent"]))
        renamed = {}
        shipped = json.loads(subprocess.check_output(["git", "show", SHIPPED + ":" + texts.CONFIG], cwd=ROOT))
        for group in ("services", "consumables"):
            old = {x["id"]: x["displayName"] for x in shipped[group]}
            renamed.update({old[x["id"]]: x["displayName"] for x in self.config[group] if old.get(x["id"], x["displayName"]) != x["displayName"]})
        table = dict(re.findall(r"^\| ([^|（]+?)(?:（道具）)? \| ([^|]+) \|$", self.pages[texts.NOTES].split("| 原名 | 现名 |")[1].split("##")[0], re.M))
        table.pop("---", None)
        self.assertEqual(renamed, table)

    def test_no_internal_ids_or_measurements(self):
        for path, page in self.pages.items():
            self.assertEqual([], re.findall(r"(?<![A-Za-z0-9])(?:[CBUOI]\d{2,3}|L[1-7]|[EF]0\d|d[68]|TRAIT|std|oct)(?![A-Za-z0-9])", page), path)
            for word in ("通关率", "模拟", "校准", "配置", "口令"):
                self.assertNotIn(word, page, path)


if __name__ == "__main__":
    unittest.main()
