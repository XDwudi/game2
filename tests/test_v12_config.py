"""Contracts of tools/v12_config.py: the active game files, every rule difference from p1.1.7 written out by hand, and the new
texts against the parameters the rules core reads (docs/specs/v12/RULES_DELTA.md 2-4, 6, 7; acceptance A6).

Since V1.2 this file binds the active P0Config.json and CardText114.json. The text checks of V1.1.8 (lengths, spacing, banned
words, rules that must be said) and its number checks run here on the active files; tests/test_v118_config.py and
tests/test_v118_rules.py keep them on the files that shipped in p1.1.9-rc.1.
"""
import copy
import json
import sys
import unittest
from fractions import Fraction as F
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
import test_v117_config as v117  # noqa: E402
import test_v118_config as v118  # noqa: E402
import test_v118_rules as numbers118  # noqa: E402
import v113_config  # noqa: E402
import v12_config as build  # noqa: E402
import v12_rules as rules  # noqa: E402
import v12_text  # noqa: E402

CHANGED = {"C142", "C69", "C146", "C57", "C108", "C70", "C50", "C76", "C06", "C27", "C49", "C153", "C102", "C91", "C104", "C46", "C137", "C135", "C161", "C19", "C105",
           "C63", "C148"}
ONCE, FOUR = {"retriggers": 1}, {"retriggers": 4}
NEW_KEYS = {   # RULES_DELTA 7-c: (one star, diamond), only keys the card did not have
    "C142": ({"retriggersPerExtraPip": 2}, {}), "C69": ({"groupMultiplierFrom": 5, "groupMultiplierStep100": 100, "groupMultiplierCap": 8}, {}),
    "C146": ({"minRedGroup": 6, "scoreMultiplier100": 150}, {}), "C57": ({"growthEventPerExtraRed": 40, "groupMultiplierCap": 8}, {}),
    "C49": (ONCE, FOUR), "C91": (ONCE, FOUR), "C105": (ONCE, FOUR), "C148": (ONCE, FOUR), "C153": (ONCE, FOUR), "C19": ({"retriggers": 1, "maxRetriggerDice": 2}, FOUR),
    "C102": ({"alsoFirstSubmission": True}, {}), "C104": ({"alsoEvenColors": True}, {}), "C46": ({"rightGrowthMultiplier": 2}, {})}
LISTS = {
    "std": [], "red": ["C69", "C57", "C146", "C73", "C24", "C105", "C15"], "elite": ["C81", "C75", "C08", "C74"],
    "ladder": ["C142", "C159", "C29", "C40", "C80", "C88", "C06"], "pairs": ["C82", "C11", "C28", "C143", "C106"],
    "gold": ["C117", "C124", "C31", "C34", "C127", "C60", "C113"], "oct": ["C88", "C06", "C74", "C149", "C72", "C126"]}
LADDER = dict(dice=["1r 1r 1r 6b 6b 6b", "2b 2b 2b 3b 3b 3b", "2b 2b 2b 3b 3b 3b", "4r 4r 4r 5b 5b 5b", "4r 4r 4r 5b 5b 5b"], initialControllerSlots=3, maxOrdinaryControllerSlots=5)
SLOTS = {"elite": (2, 4), "pairs": (3, 5), "gold": (2, 5), "oct": (2, 4)}   # calibrated (CALIBRATION.md); the ladder set's are in LADDER, the others keep theirs
SHORT = {"ladder": "5 颗骰子，每颗只有两种点数，容易成顺子。"}


def g(x):
    return f"{float(x):g}"


class V12ConfigTests(v118.V118ConfigTests):
    """The active files; every text check of V1.1.8 that is not replaced here runs on them unchanged."""

    @classmethod
    def setUpClass(cls):
        cls.old, cls.old_catalog = build.baseline()
        cls.cfg, cls.catalog = build.build()
        cls.groups = ("consumables", "services", "diceUpgrades", "bossModifiers", "lootKinds")

    test_the_generator_output_is_what_shipped = None              # the two files of p1.1.9-rc.1
    test_nothing_but_text_differs_from_p117_and_saves_stay_valid = None  # V1.2 changes rules: the two tests below

    def test_active_files_are_the_generator_output(self):
        self.assertEqual(v113_config.render(self.cfg).encode("utf-8"), build.CONFIG.read_bytes())
        self.assertEqual(v113_config.render(self.catalog).encode("utf-8"), build.CATALOG.read_bytes())

    def test_only_the_versions_the_sets_and_23_cards_differ(self):
        self.assertEqual(("p1.2.0", 14), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))
        self.assertEqual({"configVersion", "saveSchemaVersion", "startingSets", "controllers"}, {k for k in self.cfg if self.cfg[k] != self.old[k]})
        self.assertEqual(list(self.old), list(self.cfg))
        for old, new in ((self.old["controllers"], self.cfg["controllers"]), (self.old_catalog["cards"], self.catalog["cards"])):
            self.assertEqual([c["id"] for c in old], [c["id"] for c in new])
            self.assertEqual(CHANGED, {b["id"] for a, b in zip(old, new) if a != b})
        self.assertEqual({k: v for k, v in self.old_catalog.items() if k != "cards"}, {k: v for k, v in self.catalog.items() if k != "cards"})
        words = {"shortText", "details", "description", "faceValue", "faceText"}
        before = {c["id"]: c for c in self.old["controllers"]}
        for card in self.cfg["controllers"]:
            old, (one, diamond) = before[card["id"]], NEW_KEYS.get(card["id"], ({}, {}))
            with self.subTest(card=card["id"]):
                self.assertEqual({**{k: v for k, v in old.items() if k not in words}, "parameters": self.tuned(card["id"], "parameters", {**old["parameters"], **one}),
                                  "diamondParameters": self.tuned(card["id"], "diamondParameters", {**old["diamondParameters"], **diamond})},
                                 {k: v for k, v in card.items() if k not in words})
                self.assertFalse((set(one) & set(old["parameters"])) | (set(diamond) & set(old["diamondParameters"])))

    def tuned(self, cid, field, values):
        """The numbers calibration changed, each with the value it had."""
        for (card, where, key), (old, new) in rules.TUNED.items():
            if (card, where) == (cid, field):
                self.assertEqual(old, values[key], (cid, key))
                self.assertIn(cid, CHANGED)
                values = {**values, key: new}
        return values

    def test_the_seven_sets(self):
        self.assertEqual([s["id"] for s in self.old["startingSets"]], [s["id"] for s in self.cfg["startingSets"]])
        for old, new in zip(self.old["startingSets"], self.cfg["startingSets"]):
            sid = new["id"]
            with self.subTest(set=sid):
                expected = {**v117.SETS_117[sid], **(LADDER if sid == "ladder" else {}), "submitCapacityDelta": int(sid == "ladder"), "shopFocusIds": LISTS[sid],
                            **(dict(zip(("initialControllerSlots", "maxOrdinaryControllerSlots"), SLOTS[sid])) if sid in SLOTS else {})}
                self.assertEqual(expected, v117.set_facts(new))
                self.assertEqual((old["displayName"], SHORT.get(sid, old["shortText"])), (new["displayName"], new["shortText"]))
        cards = {c["id"]: c for c in self.cfg["controllers"]}
        for sid, ids in LISTS.items():
            self.assertTrue(not ids or 4 <= len(ids) == len(set(ids)), sid)
            self.assertLessEqual({cards[i]["rarity"] for i in ids}, {"uncommon", "rare"}, sid)

    def test_the_generator_refuses_what_the_plan_does_not_have(self):
        with self.assertRaisesRegex(ValueError, "p1.1.7"):
            rules.apply(copy.deepcopy(self.cfg))   # applied twice
        with mock.patch.dict(rules.TUNED, {("C49", "parameters", "retriggers"): (2, 1)}), self.assertRaisesRegex(ValueError, "expected 2"):
            build.build()
        for sid, ids in (("red", ["C69"]), ("std", ["C69"]), ("red", LISTS["red"][::-1])):
            with self.subTest(set=sid, ids=ids), mock.patch.dict(rules.SHOP_FOCUS, {sid: ids}), self.assertRaises(ValueError):
                build.build()
        with mock.patch.object(v12_text, "CARDS", v12_text.CARDS.replace("C70 |", "C71 |")), self.assertRaisesRegex(ValueError, "changed cards"):
            build.build()
        other = copy.deepcopy(self.cfg)
        next(c for c in other["controllers"] if c["id"] == "C01")["parameters"]["x"] = 1
        with self.assertRaisesRegex(ValueError, "C01"):
            build.check_scope(self.old, other, self.old_catalog, self.catalog)
        other = copy.deepcopy(self.cfg)
        next(c for c in other["controllers"] if c["id"] == "C49")["buyPrice"] += 1
        with self.assertRaisesRegex(ValueError, "C49"):
            build.check_scope(self.old, other, self.old_catalog, self.catalog)
        with self.assertRaisesRegex(ValueError, "outside"):
            build.check_scope(self.old, {**self.cfg, "x": 1}, self.old_catalog, self.catalog)

    def test_no_number_got_lost_or_was_made_up(self):
        """The unchanged cards print what V1.1.8 printed; test_the_numbers_of_the_changed_cards covers the 23."""
        before = dict(v118.stars(self.old_catalog))
        for where, row in v118.stars(self.catalog):
            if where.rstrip("◆") not in CHANGED:
                self.assertEqual(before[where], row, where)
        for group in self.groups:
            self.assertEqual(self.old[group], self.cfg[group], group)

    def test_the_numbers_of_the_changed_cards(self):
        """RULES_DELTA 6-a: each number of the new sentences, computed from the parameters of that star."""
        rows = {r["id"]: r for r in self.catalog["cards"]}
        cards = {c["id"]: c for c in self.cfg["controllers"]}
        seen = set()
        for diamond in (False, True):
            def p(cid):
                return {**cards[cid]["parameters"], **(cards[cid]["diamondParameters"] if diamond else {})}

            def says(cid, *parts):
                seen.add(cid)
                row = rows[cid]["diamond"] if diamond else rows[cid]
                whole = "\n".join(v118.lines(row))
                for part in parts:
                    self.assertIn(part, whole, (cid, diamond))

            def add(cid, key):
                return g(F(p(cid)[key], 100))

            grow = lambda cid, key: g(F(cards[cid]["parameters"][key], 100) * F(p(cid).get("growthReadingMultiplier100", 100), 100))
            q = p("C142")
            says("C142", f"得分 ×{add('C142', 'scoreMultiplier100')}", f"顺子每多 1 个连续点数，再多计 {q['retriggersPerExtraPip']} 次", "各再计 1 次")
            q = p("C69")
            start, step, top = q["groupMultiplierFrom"], F(q["groupMultiplierStep100"], 100), q["groupMultiplierCap"]
            first = 1 + step
            says("C69", f"再计 {q['retriggers']} 次", f"红组 {start} 颗得分 ×{g(first)}，每多 1 颗再 +{g(step)}，最多 ×{g(first + step * (top - start))}", f"{start}颗起翻倍", "3 颗以上")
            self.assertEqual((2, 5), (first, first + step * (top - start)))   # k reds: x (k - 3)
            q = p("C146")
            bonus = cards["C146"]["diamondParameters"]["redGroupBonus"] if diamond else 1
            says("C146", f"红组 +{bonus}", f"红组按多 {bonus} 颗算", f"有 {q['minRedGroup']} 颗以上时，得分 ×{add('C146', 'scoreMultiplier100')}", f"最多按 {top} 颗算")
            says("C57", f"加成 +{grow('C57', 'growthStart')}", f"再 +{grow('C57', 'growthEvent')}", f"每次多涨 {grow('C57', 'growthEventPerExtraRed')}", f"最多按 {p('C57')['groupMultiplierCap']} 颗算")
            says("C108", f"自己点数的 {p('C108')['baseAddPerPip']} 倍")
            says("C70", f"每有 1 颗留池骰，第一颗计分 +{p('C70')['baseAddPerPoolDie']}")
            says("C50", f"最后一颗骰子计分 +{p('C50')['baseAdd']}")
            each = p("C76")["baseAddPerExtraRoll"]
            says("C76", f"每掷 1 次，正中间那颗计分 +{each}", f"掷 3 次就是 +{2 * each}")
            each = p("C06")["baseAddPerDistinctPip"]
            says("C06", f"第一颗骰子，计分 +{each}", f"5 种点数一共 +{5 * each}")
            pair = p("C27")["baseAddPerDistinctPairedPip"]
            self.assertEqual(0, pair % 2)
            says("C27", f"前两颗各计分 +{pair // 2}", f"每颗 +{pair // 2}")
            for cid, sentence in (("C49", "再计 {} 次"), ("C153", "第一颗再计 {} 次"), ("C91", "比左右都高的骰子，各再计 {} 次"), ("C105", "红蓝交界的两颗，各再计 {} 次"),
                                  ("C148", "投掷没用完时，最后一颗再计 {} 次"), ("C19", "这时最小的骰子各再计 {} 次，从左数最多 " + str(p("C19")["maxRetriggerDice"]) + " 颗"),
                                  ("C137", "再计 {} 次")):
                says(cid, sentence.format(p(cid)["retriggers"]))
            says("C102", "这次提交也算本关第一次提交", f"每次生效再 +{grow('C102', 'growthEvent')}")
            says("C153", f"加成再 +{grow('C153', 'growthEvent')}")
            says("C104", "这时也算红蓝一样多")
            says("C46", "右边那张卡提交时成长的话，多成长 1 次")
            self.assertEqual(2, p("C46")["rightGrowthMultiplier"])
            says("C135", "本关用掉的道具，过关前仍算持有", "“钥匙串”只算 1 件，每用 1 次都算")
            says("C161", f"加成 +{grow('C161', 'growthStart')}", f"每有一张别的卡成长，再 +{grow('C161', 'growthEvent')}", "掷骰时的成长不算")
            says("C63", f"每有 1 颗骰子，加成 +{add('C63', 'additivePerPermanentDie100')}", "永久骰和临时骰都算")
        self.assertEqual(CHANGED, seen)


class V12NumbersTests(numbers118.V118NumbersTests):
    """Every signed number of the cards of the classes A, B and U, one star against diamond, on the active files."""

    @classmethod
    def files(cls):
        return tuple(json.loads(p.read_text(encoding="utf-8")) for p in (build.CONFIG, build.CATALOG))

    def setUp(self):
        super().setUp()
        self.enterContext(mock.patch.dict(numbers118.UNSIGNED, {("C57", "tips[0]"): [2]}))   # 每次多涨 0.2

    def check_source(self):
        built = {r["id"]: r["diamond"] for r in build.build()[1]["cards"]}
        for cid, row in self.rows.items():
            self.assertEqual(built[cid], row["diamond"], cid)

    def pairs(self, cid):
        """What V1.2 prints that is not a parameter of its own name (one-star value, diamond value, kind)."""
        out, p, d = super().pairs(cid), self.cards[cid]["parameters"], self.cards[cid]["diamondParameters"]
        if cid == "C27":     # half of the pair's addition for each of its two dice
            out.append((F(p["baseAddPerDistinctPairedPip"], 2), F(d["baseAddPerDistinctPairedPip"], 2), "+"))
        if cid == "C57":     # the growth of each red beyond three is read with the diamond's factor, as the growth itself
            out.append((F(p["growthEventPerExtraRed"], 100), F(p["growthEventPerExtraRed"] * d["growthReadingMultiplier100"], 10000), "+"))
        if cid == "C69":     # the multiplier of the red group is the same for both stars
            out.append((F(2), F(2), "×"))
        return out


if __name__ == "__main__":
    unittest.main()