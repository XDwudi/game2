"""Guards for the independent p1.1.6 reference scorer, rule functions, shelf and golden vectors (tools/v116_golden.py).

The numbers asserted by hand are the worked examples of docs/specs/v116/RULES_DELTA.md (2.3-b, 2.3-d, 6.1-b, 10.2-e, 3-e),
recomputed on snapshots written here, independent of the generator's case builder. Nothing in this file reads or runs the
game's C# code, its tests or the balance simulator.
"""
import copy
import json
import sys
import unittest
from fractions import Fraction

sys.dont_write_bytecode = True
from tools import v116_golden as golden


class V116GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg, cls.config_sha = golden.load_config()
        cls.built = golden.build_all(cls.cfg)
        cls.cases = cls.built["cases"]
        cls.by_id = {c["id"]: c for c in cls.cases}
        cls.v115 = golden.load(golden.SOURCE)
        cls.published = golden.load(golden.GOLDEN)
        cls.evidence = json.loads(golden.EVIDENCE.read_bytes().decode("utf-8"))
        cls.std = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]}
                   for f in cls.cfg["diceDefinition"]["faces"]]

    def snapshot(self, pips, cards, growth=None, stars=None):
        """A minimal formal snapshot written here: standard dice with the given pips up, cards one star unless `stars`."""
        growth, stars = growth or {}, stars or {}
        return {
            "dice": [{"dieId": f"D{k + 1:03d}", "faceId": f"F0{p}", "pip": p, "glass": False, "lifetime": "permanent", "faces": copy.deepcopy(self.std)}
                     for k, p in enumerate(pips)],
            "pool": [], "capacity": 5, "rollsRemaining": 0, "rollsUsed": 3, "submissionsRemainingBefore": 3, "permanentDiceCount": len(pips),
            "submissionOrdinal": 0, "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "",
            "controllers": [{"instanceId": f"ctl_{k + 1:02d}", "definitionId": d, "enchantmentId": "none", "growth": growth.get(k, 0), "growthCatchup": 0,
                             "turnoverUnits2": 3, "activeColor": "", "starPip": 0, "star": stars.get(k, 1), "enchantmentIds": []}
                            for k, d in enumerate(cards)],
            "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "normal", "modifierId": "", "disabledControllerIds": [],
            "stageHandsUsed": [], "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0, "stageScoreBefore": "0",
            "stageTarget": "160", "bindings": None, "debug": False}

    def run_case(self, inp):
        golden.validate("T", inp, self.cfg)
        return golden.score(inp, self.cfg)[0]

    # ---- files on disk, structure, counts ----

    def test_check_files_match_the_generator(self):
        text, provenance = golden.artifacts(self.cfg, self.built, self.config_sha)
        self.assertEqual(text, golden.GOLDEN.read_bytes().decode("utf-8"))
        self.assertEqual(provenance, golden.EVIDENCE.read_bytes().decode("utf-8"))
        self.assertEqual(("v116-golden-1", "p1.1.6", len(self.cases)), (self.published["schema"], self.published["configVersion"], self.published["caseCount"]))
        self.assertEqual(golden.input_digests(self.config_sha), self.published["inputSha256"])
        for path in ("docs/specs/v116/RULES_DELTA.md", "docs/specs/v116/DIAMOND_PARAMS.md", "docs/specs/v116/W4_OPEN_READINGS.md", golden.CONFIG_LABEL):
            self.assertIn(path, self.published["inputSha256"])
        self.assertFalse(self.evidence["derived_from_production_code"])

    def test_same_structure_as_v115(self):
        self.assertEqual(list(self.v115), list(self.published))
        self.assertLessEqual(set(self.v115["functions"]), set(self.published["functions"]))
        old_keys = set(self.v115["cases"][0]["expected"])
        for c in self.cases:
            self.assertLessEqual(old_keys, set(c["expected"]), c["id"])
            self.assertEqual(golden.INPUT_KEYS, set(c["input"]), c["id"])

    def test_case_count_floor_and_carried_inputs(self):
        self.assertGreaterEqual(len(self.cases), 3100)
        self.assertGreaterEqual(self.evidence["new_cases"], 550)
        carried = {c["id"]: c for c in self.cases if c["source"] == golden.SOURCE_LABEL}
        self.assertEqual(len(self.v115["cases"]), len(carried))
        for old in self.v115["cases"]:
            self.assertEqual(old["input"], carried[old["id"]]["input"], old["id"])
        self.assertEqual([], self.evidence["excluded_inputs"])

    # ---- one-star zero change (RULES_DELTA v116 §14-b) ----

    def test_one_star_changes_only_the_two_exceptions(self):
        self.assertEqual([], self.built["unexpectedChanges"])
        self.assertEqual([], self.built["vectorChanges"])
        listed = self.evidence["one_star_zero_change"]["list"]
        self.assertEqual(len(self.built["oneStarChanges"]), len(listed))
        for row in listed:
            self.assertTrue(row["reasons"], row["id"])
            self.assertTrue(all("回旋镖" in r or "留白" in r for r in row["reasons"]), row["id"])
            card = {x["definitionId"] for x in self.by_id[row["id"]]["input"]["controllers"]}
            self.assertTrue({"C151", "C158"} & card, row["id"])
        old = {c["id"]: c["expected"] for c in self.v115["cases"]}
        listed_ids = {r["id"] for r in listed}
        for c in self.cases:
            if c["source"] == golden.SOURCE_LABEL and c["id"] not in listed_ids:
                self.assertEqual(old[c["id"]]["score"], c["expected"]["score"], c["id"])

    # ---- coverage ----

    def test_every_card_has_its_diamond_cases(self):
        rows = self.evidence["diamond_cases"]
        session = self.evidence["session_only_cards"]
        self.assertEqual(153, len(rows) + len(session))
        for card, row in rows.items():
            self.assertTrue(row["hit"] and row["miss"], card)
        for card, row in session.items():
            self.assertTrue(row["functionVectors"], card)

    def test_r10_pairs(self):
        r10 = self.evidence["r10"]
        self.assertEqual([], r10["weaker"])
        cards = {v["card"] for v in r10["pairs_list"]}
        wanted = ({c["id"] for c in self.cfg["controllers"]} - set(self.cfg["shop"]["uniqueControllerIds"]) - {"C45", "C93"}
                  - golden.SESSION_ONLY)
        self.assertEqual(101, len(wanted))
        self.assertEqual(wanted, cards)
        for v in r10["pairs_list"]:
            three, diamond = self.by_id[v["threeCaseId"]], self.by_id[v["diamondCaseId"]]
            self.assertTrue(v["diamondAtLeastThree"], v["pair"])
            self.assertGreaterEqual(int(diamond["expected"]["score"]), int(three["expected"]["score"]), v["pair"])
            self.assertEqual(3, sum(1 for x in three["input"]["controllers"] if x["definitionId"] == v["card"] and x.get("star", 1) == 1))
            self.assertEqual(1, sum(1 for x in diamond["input"]["controllers"] if x["definitionId"] == v["card"] and x.get("star") == 2))
        for card in golden.TIE_LIST:
            if card in golden.R10_FUNCTION_TIES:
                self.assertTrue(r10["function_pairs"][card]["持平"] and r10["function_pairs"][card]["更强"], card)
            else:
                relations = {m["relation"] for v in r10["pairs_list"] if v["card"] == card for m in v["metrics"]}
                self.assertTrue({"持平", "更强"} <= relations, card)

    def test_spec_items_have_cases(self):
        tags = {t for c in self.cases if c["source"] == "new" for t in c["tags"]}
        for t in golden.V116_SPEC_TAGS:
            self.assertIn(t, tags)
        _, problems = golden.coverage(self.cfg, self.built)
        self.assertEqual([], problems)

    # ---- hand computations of the rules-text examples ----

    def test_2_3_b_minority_plus_2_6_reads_plus_10_4(self):
        inp = self.snapshot([3, 3, 5, 4], ["C08"], growth={0: 60})
        one = self.run_case(inp)
        inp["controllers"][0]["star"] = 2
        two = self.run_case(inp)
        self.assertEqual(260, one["additiveTotal100"])
        self.assertEqual(1040, two["additiveTotal100"])
        self.assertEqual("427", two["score"])   # 15 x 2.5 x 11.4 = 427.5

    def test_2_3_d_g160_reads_x1_9(self):
        inp = self.snapshot([3, 3, 5, 4, 2], ["C54"], growth={0: 35}, stars={0: 2})
        factor = self.run_case(inp)["multiplierFactors"][0]
        self.assertEqual(Fraction(19, 10), Fraction(int(factor["numerator"]), int(factor["denominator"])))

    def test_6_1_b_caps(self):
        for star, want in ((1, 9.65), (2, 16.37)):
            p = golden.card_params(self.cfg, "C158", star)
            self.assertEqual(20, p["maxRepeatedScores"])
            self.assertEqual(want, round(float(Fraction(p["echoMultiplier100"], 100) ** 20), 2))
        # 40 repeated scores count 20: diamond 谢幕 (4 x 5 dice) + diamond 压轴好戏 12 + diamond 一马当先 8 with a one-star C158.
        inp = self.snapshot([3, 3, 5, 4, 2], ["C68", "C65", "C64", "C158"], stars={0: 2, 1: 2, 2: 2})
        inp["debug"] = True
        exp = self.run_case(inp)
        self.assertEqual((40, 20), (exp["repeatedScores"], exp["repeatedScoresCounted"]))
        f = exp["multiplierFactors"][-1]
        self.assertEqual(Fraction(112, 100) ** 20, Fraction(int(f["numerator"]), int(f["denominator"])))

    def test_10_2_e_nine_targets(self):
        # The worked example is stated on B(0) = 1.16 亿 (the p1.1.5 D3 stage 24); W6 moved the D3 curve to 2.6 亿, so the
        # example is evaluated on a copy of the configuration that ends there (2026-12-14). W6 set g = 4, q = 1 on 2026-12-18
        # and the example was rewritten with it (TEST_CHANGES E-04; with g = 2, q = 1.1 it was 9,300 万 / 1.7 亿 / 2.3 亿, ...).
        want = {1: (190_000_000, 350_000_000, 460_000_000), 2: (740_000_000, 1_400_000_000, 1_900_000_000), 3: (3_000_000_000, 5_600_000_000, 7_400_000_000)}
        example = golden.with_stage24(self.cfg, "D3", 116_000_000)
        for group, (normal, pressure, boss) in want.items():
            got = golden.endless_targets(example, "D3", group)
            self.assertEqual((str(normal), str(pressure), str(boss)), (got["normalTarget"], got["pressureTarget"], got["bossTarget"]))
            self.assertEqual(str(pressure * 3 // 2), got["pressureChallengeTarget"])

    def test_3_e_five_cash_amounts(self):
        every = ["slotless", "base10", "mult2", "submit1", "roll1"]
        card = lambda i, ench: {"instanceId": f"c{i}", "definitionId": "C46", "star": 1, "enchantmentIds": ench, "growth": 0, "growthCatchup": 0,  # noqa: E731
                                "saleBonus": 0, "fund": 0, "cultivationFacesChanged": 0, "activeColor": "", "starPip": 0}
        out = golden.merge_result(self.cfg, [card(1, every), card(2, every), card(3, [])])
        self.assertEqual([2, 1, 2, 2, 1], [e["gold"] for e in out["cashOut"]])
        self.assertEqual(every, out["enchantmentIds"])

    def test_wrong_diamond_rule_fails_the_hand_checks(self):
        """Reading a diamond growth card as 3 x (instead of 4 x) breaks the 2.3-b hand check."""
        cfg = copy.deepcopy(self.cfg)
        next(c for c in cfg["controllers"] if c["id"] == "C08")["diamondParameters"]["growthReadingMultiplier100"] = 300
        with self.assertRaises(ValueError):
            golden.build_new_cases(cfg)


if __name__ == "__main__":
    unittest.main()
