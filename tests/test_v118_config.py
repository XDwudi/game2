"""Contracts of tools/v118_config.py: the active game files, and every player text of V1.1.8 against the texts and rules of
p1.1.7 (docs/specs/v118/TEXT_GUIDE.md).

Since V1.2 (docs/specs/v12/TEST_CHANGES.md T-215) tests/test_v12_config.py binds the active P0Config.json and
CardText114.json and runs the same text checks on them; this file keeps the V1.1.8 generator bound to the two files that
shipped in p1.1.9-rc.1. tests/test_v117_config.py keeps the p1.1.7 generator bound to the files that shipped as p1.1.7.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import v113_config
import v118_config as build
import v118_text

FIELDS = ("faceValue", "faceText", "effect")
# Growth cards whose later copies start higher (GameSession.CatchupFor); the same 15 as in V1.1.7.
LATER_START = {"C51", "C54", "C55", "C56", "C57", "C58", "C59", "C60", "C61", "C62", "C100", "C125", "C129", "C132", "C134"}
# Numbers a new text has and the old one had not, with the reason. "◆" is the diamond. Nothing else may bring a number in.
NEW_NUMBERS = {
    "C53": {"22", "11"}, "C53◆": {"33", "22", "11"},   # two, three and one ninths, in per cent
    "C86": {"1"}, "C86◆": {"1"},                       # "只算 1 种", was "只算一种"
    "C100": {"5", "0.2"}, "C100◆": {"5", "0.3"},       # an example: a card of 5 gold x 0.04 / 0.06
    "C106◆": {"1"},                                    # the example 1-3-3-1
    "C115": {"1"}, "C115◆": {"1"},                     # 精雕 written as 点数 +1
    "C117": {"0.5"}, "C117◆": {"0.5"},                 # what a gold face gives (goldAdd100)
    "I04": {"17", "23"}, "I05": {"17", "23"},          # 1/6 and 1.5/6.5 in per cent
    "I11": {"0.5"}, "O03": {"1"}, "O10": {"5"}, "U01": {"16.7"}, "U02": {"16.7"}, "L5": {"1"},
}
# Numbers the old tag, condition or first sentence had and the new text has not.
GONE_NUMBERS = {
    "C11": {"2"}, "C11◆": {"2"}, "C28": {"2"}, "C28◆": {"2"},   # "各2颗以上" is now "成对"
    "C29◆": {"5"},                                              # the length before the card
    "C150": {"6"}, "C150◆": {"24", "3"},                        # the third submission: "以后每次再 +3"
    "C157": {"1"}, "C157◆": {"1", "1.5"},                       # the step; every value is in the rows
}
BANNED = re.compile(r"触发|结算|到账|判定|计入|认定为|满足后|成长前的数值|固定面序|印刷|可计息|主牌型|等差|整手|逐骰|有效点数|～|≤|≥")
EMPTY_TAGS = {"改骰", "规则", "道具", "卡牌", "骰子", "附魔", "商店", "升级", "首领"}


def numbers(text):
    return set(re.findall(r"\d+(?:\.\d+)?", text))


def lines(row):
    return [row["faceValue"], row["faceText"], row["effect"], *row["tips"], *row["more"]]


def stars(catalog):
    for row in catalog["cards"]:
        yield row["id"], row
        yield row["id"] + "◆", row["diamond"]


class V118ConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old, cls.old_catalog = build.baseline()
        cls.cfg, cls.catalog = build.build()
        cls.groups = ("consumables", "services", "diceUpgrades", "bossModifiers", "lootKinds")

    def test_the_generator_output_is_what_shipped(self):
        self.assertEqual("7d70dbe298dc0f074baf272243b5b3cac21b06643cc57420da4a712709b01952", build.sha(self.cfg))
        self.assertEqual("76a4b229effb66ebfa47e466301a8c4b9472f206f62cd21a1025accbd0f6af9b", build.sha(self.catalog))

    def test_nothing_but_text_differs_from_p117_and_saves_stay_valid(self):
        self.assertEqual(build.without_text(self.old), build.without_text(self.cfg))
        self.assertEqual(build.without_text(self.old_catalog), build.without_text(self.catalog))
        self.assertEqual(("p1.1.7", 13), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))
        names = lambda cfg: [(e["id"], e["displayName"]) for g in ("controllers", *self.groups) for e in cfg[g]]
        self.assertEqual(names(self.old), names(self.cfg))

    def test_no_number_got_lost_or_was_made_up(self):
        old = dict(stars(self.old_catalog))
        seen_new, seen_gone = {}, {}
        for cid, row in stars(self.catalog):
            before, after = numbers("\n".join(lines(old[cid]))), numbers("\n".join(lines(row)))
            seen_new[cid] = after - before
            seen_gone[cid] = numbers("\n".join(old[cid][f] for f in FIELDS)) - after
        for group in self.groups:
            before = {e["id"]: e for e in self.old[group]}
            for e in self.cfg[group]:
                o = before[e["id"]]
                have, now = numbers("\n".join([o["shortText"], o["details"] or "", o["description"]])), numbers("\n".join([e["shortText"], e["details"]]))
                seen_new[e["id"]], seen_gone[e["id"]] = now - have, numbers(o["shortText"]) - now
        self.assertEqual(NEW_NUMBERS, {k: v for k, v in seen_new.items() if v})
        self.assertEqual(GONE_NUMBERS, {k: v for k, v in seen_gone.items() if v})

    def test_the_numbers_written_out_are_the_ones_of_the_rules(self):
        cards = {c["id"]: c["parameters"] for c in self.cfg["controllers"]}
        rows = dict(stars(self.catalog))
        gold = self.cfg["goldAdd100"] / 100
        self.assertEqual(0.5, gold)
        self.assertIn(f"+{gold:g}", " ".join(rows["C117"]["tips"]))
        self.assertAlmostEqual(0.2, 5 * cards["C100"]["growthEvent"] / 100)
        ways = self.cfg_values("C53")
        self.assertEqual({0.5: 1, 1: 2, 1.5: 1, 2: 2, 3: 2, 4: 1}, {v: ways.count(v) for v in set(ways)})
        items = {i["id"]: i for i in self.cfg["consumables"]}
        for iid in ("I04", "I05"):
            self.assertIn("从 17% 升到 23%", items[iid]["details"])
        self.assertEqual((17, 23), (round(100 / 6), round(150 / 6.5)))

    def cfg_values(self, cid):
        card = next(c for c in self.cfg["controllers"] if c["id"] == cid)["parameters"]
        values = next(v for v in card.values() if isinstance(v, list))
        scale = 100 if max(values) > 20 else 2 if max(values) == 8 else 1
        return [v / scale for v in values]

    def test_a_card_has_one_source_for_all_its_texts(self):
        cards = {c["id"]: c for c in self.cfg["controllers"]}
        self.assertEqual(153, len(cards))
        for row in self.catalog["cards"]:
            card = cards[row["id"]]
            with self.subTest(card=row["id"]):
                self.assertEqual((card["shortText"], card["faceValue"], card["faceText"]), (row["effect"], row["faceValue"], row["faceText"]))
                self.assertEqual(card["details"], "；".join(row["tips"] + row["more"]))
        for group in ("controllers", *self.groups):
            for e in self.cfg[group]:
                self.assertEqual(e["shortText"] + "".join(r + "。" for r in e["details"].split("；") if r), e["description"], e["id"])
        self.assertEqual(self.old_catalog["menuOnly"], self.catalog["menuOnly"])
        c48 = cards["C48"]
        self.assertEqual((c48["faceValue"], c48["faceText"]), (self.catalog["menuOnly"]["faceValue"], self.catalog["menuOnly"]["faceText"]))

    def test_length_spacing_and_no_sentence_twice(self):
        for cid, row in stars(self.catalog):
            with self.subTest(card=cid):
                self.assertTrue(0 < len(row["faceValue"]) <= 16 and 0 < len(row["faceText"]) <= 16)
                self.assertTrue(0 < len(row["effect"]) <= 28 and row["effect"].endswith("。"))
                self.assertLessEqual(len(row["tips"]), 3)
                more = row["tips"] + row["more"]
                self.assertEqual(len(more), len(set(more)))
                for line in more:
                    self.assertTrue(0 < len(line) <= 28 and not line.endswith("。"), line)
                    self.assertNotIn(line, row["effect"])
                # A number stands apart from the Chinese beside it wherever a whole sentence is printed.
                for line in [row["effect"], *more]:
                    self.assertNotRegex(line, r"[\u4e00-\u9fff][+\-−×]?\d|\d%?[\u4e00-\u9fff]", line)
        for group in self.groups:
            for e in self.cfg[group]:
                with self.subTest(entry=e["id"]):
                    self.assertTrue(0 < len(e["shortText"]) <= 28 and e["shortText"].endswith("。"))
                    for line in [e["shortText"], e["details"]]:
                        self.assertNotRegex(line, r"[\u4e00-\u9fff][+\-−×]?\d|\d%?[\u4e00-\u9fff]", line)
        for group in ("startingSets", "difficulties"):
            for e in self.cfg[group]:
                self.assertTrue(0 < len(e["shortText"]) <= 28, e["id"])

    def test_no_accounting_words_and_every_tag_says_the_effect(self):
        for where, row in stars(self.catalog):
            for line in lines(row):
                self.assertNotRegex(line, BANNED, where)
            self.assertNotIn(row["faceValue"], EMPTY_TAGS, where)
        for group in (*self.groups, "startingSets", "difficulties"):
            for e in self.cfg[group]:
                for field in ("shortText", "details", "hint"):
                    self.assertNotRegex(e.get(field) or "", BANNED, e["id"])

    def test_the_rules_that_must_be_said_are_said(self):
        rows = dict(stars(self.catalog))
        for cid, row in rows.items():
            says = any("越靠后的章买到" in line and "起步越高" in line for line in row["tips"] + row["more"])
            self.assertEqual(cid.rstrip("◆") in LATER_START, says, cid)
            if "留池骰" in row["effect"] + row["faceText"]:
                self.assertIn("留池骰：这手没提交的骰子", row["tips"], cid)
        for boss in self.cfg["bossModifiers"]:
            if "封印" in boss["shortText"]:
                self.assertRegex(boss["shortText"] + boss["details"], "不计分，仍算牌型", boss["id"])
        # What the session asks for before the item can be used (GameSession.Submission, I04 and I05).
        items = {i["id"]: i for i in self.cfg["consumables"]}
        self.assertIn("不能再掷，或没锁的骰子都没有最大点那一面时，不能用", items["I04"]["details"])
        self.assertIn("不能再掷，或没锁的骰子都没有 1 点那一面时，不能用", items["I05"]["details"])
        # More cells of the bar are not more dice, and the bar ends at eight.
        for cid in ("C21", "C22", "C21◆", "C22◆"):
            self.assertIn("只加格子，骰子不会变多", rows[cid]["tips"], cid)
            self.assertNotIn("能多交", rows[cid]["faceText"], cid)
        boss = {b["id"]: b for b in self.cfg["bossModifiers"]}
        for bid in ("B06", "B37"):   # an enchantment that frees the slot keeps working
            self.assertRegex(boss[bid]["description"], "不占栏位(除外|的附魔仍有效)", bid)
        self.assertIn(f"付 {boss['B12']['amount']} 金币", boss["B12"]["shortText"])
        self.assertIn("付不起就不能重掷", boss["B12"]["details"])
        self.assertIn("涨的部分减半", boss["B35"]["shortText"])
        self.assertIn("“大数致胜”、“小数出奇”的概率也看原来的点数", boss["B40"]["details"])

    def test_a_button_that_a_text_names_is_there(self):
        ui = "".join(p.read_text("utf-8-sig") for p in (ROOT / "DicePrototype/Assets/Game/UI").glob("*.cs"))
        named = set(re.findall("“(查看[^”]+)”", json.dumps([self.cfg, self.catalog], ensure_ascii=False)))
        self.assertTrue(named)
        for name in named | {"查看本组"}:
            self.assertIn(f'"{name}"', ui)
        self.assertNotIn("查看关卡", "\n".join(line.split("//")[0] for line in ui.splitlines()))

    def test_no_row_separator_is_left_in_a_text(self):
        for where, row in stars(self.catalog):
            self.assertNotIn("/", "".join([row["effect"], *row["tips"], *row["more"]]), where)
            for tag in (row["faceValue"], row["faceText"]):   # two amounts of one tag: "金币 +4 / +2"
                self.assertNotRegex(tag, r"^\s*/|/\s*$", where)
        for group in ("controllers", *self.groups, "startingSets", "difficulties"):
            for e in self.cfg[group]:
                for field in ("shortText", "details", "description", "hint"):
                    self.assertNotIn("/", e.get(field) or "", e["id"])
        self.assertEqual(["后半"], v118_text.rows("/ 后半"))
        self.assertEqual([], v118_text.rows("/"))
        self.assertEqual(["一", "二"], v118_text.rows("一 / / 二 /"))

    def test_measures_and_hand_names(self):
        whole = json.dumps([self.cfg[g] for g in ("controllers", *self.groups, "startingSets", "difficulties")] + [self.catalog], ensure_ascii=False)
        self.assertNotRegex(whole, r"葫芦|三对(?!子)|四对(?!子)|白干")
        self.assertNotRegex(whole, r"[0-9一两三四几每各]\s?[件个](随机)?(没附魔的)?(卡牌|卡)(?!牌?栏)|[0-9一两三四几每各]\s?[个张](随机)?道具(?!栏)")

    def test_the_table_refuses_a_text_that_does_not_fit(self):
        row = "C01 | 金币 +{1¦4} | 每次提交后 | 每次提交后，金币 +{1¦4}。 | | 先算分"
        good = lambda text: v118_text.card_text(next(v118_text.lines(text, 6)), True)
        self.assertEqual("每次提交后，金币 +4。", good(row)["effect"])
        for bad in (row.replace("每次提交后，金币 +{1¦4}。", "每次提交后，金币 +{1¦4}"), row.replace("| 每次提交后 |", "| " + "长" * 17 + " |"),
                    row.replace("先算分", "长" * 29), row.replace("先算分", "金币 +4"), row.replace("先算分", "先/后"), row.replace("{1¦4} |", "{1¦4 |"), row.replace(" | 先算分", "")):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                good(bad)


if __name__ == "__main__":
    unittest.main()
