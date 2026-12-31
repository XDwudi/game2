"""Guards for the independent p1.1.7 reference (tools/v117_golden.py) and its two sample files.

The snapshots and the numbers asserted by hand are written here, without the generator's shorthand. Nothing in this file reads
or runs the game's C# code, its tests or the balance simulator.
"""
import copy
import json
import sys
import unittest
from fractions import Fraction
from pathlib import Path
from unittest import mock

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from tools import v117_golden as golden
import v113_config
import v118_config

RED = {"d6": (1, 4), "d8": (1, 4, 7)}
PREFIX = {"d6": "F", "d8": "E"}
SIDES = {"d6": 6, "d8": 8}
SEES_CARDS = {"C41", "C47", "C100", "C112", "C114", "C151", "C152", "C161"}   # 3-b: these count or copy cards, so a real card differs from the trait


def std_faces(kind):
    return [{"faceId": f"{PREFIX[kind]}{k:02d}", "pip": k, "color": "red" if k in RED[kind] else "blue", "texture": "none", "gold": False} for k in range(1, SIDES[kind] + 1)]


def die(number, kind, pip):
    return {"dieId": f"D{number:03d}", "faceId": f"{PREFIX[kind]}{pip:02d}", "pip": pip, "glass": False, "lifetime": "permanent", "faces": std_faces(kind)}


def hand(dice, cards=(), trait=None, pool=(), modifier=""):
    """dice / pool: (kind, pip) pairs, standard dice; cards: one-star card ids."""
    return {
        "dice": [die(i + 1, *d) for i, d in enumerate(dice)],
        "pool": [dict({"dieId": f"D{len(dice) + i + 1:03d}"}, **{k: v for k, v in zip(("faceId", "pip", "color"), (f"{PREFIX[k]}{p:02d}", p, "red" if p in RED[k] else "blue"))})
                 for i, (k, p) in enumerate(pool)],
        "capacity": max(5, len(dice)), "rollsRemaining": 0, "rollsUsed": 3, "submissionsRemainingBefore": 3, "permanentDiceCount": len(dice) + len(pool),
        "submissionOrdinal": 0, "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "",
        "controllers": [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": c, "enchantmentId": "none", "growth": 0, "growthCatchup": 0, "turnoverUnits2": 3,
                         "activeColor": "", "starPip": 0, "star": 1, "enchantmentIds": []} for i, c in enumerate(cards)],
        "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "boss" if modifier else "normal", "modifierId": modifier, "disabledControllerIds": [],
        "stageHandsUsed": [], "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0, "stageScoreBefore": "0", "stageTarget": "1000000000",
        "bindings": None, "debug": False, "trait": trait}


class V117GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg = json.loads(v113_config.render(v118_config.build()[0]))   # the p1.1.7 rules as they shipped last (T-216)
        cls.old = golden.old_samples_check(cls.cfg)
        cls.built = golden.build(cls.cfg)
        cls.cases = cls.built["cases"]
        cls.random = [c for c in cls.cases if c["source"] == "random"]

    def score(self, inp):
        return golden.score(inp, self.cfg)[0]

    # ---- old samples and files ----

    def test_old_samples_are_unchanged(self):
        self.assertEqual([], self.old["changed"])
        self.assertEqual((3175, 415, 10, 13), tuple(self.old[k] for k in ("cases", "functions", "shelf", "unlock")))
        published = golden.load(golden.SCORES.parent / "GoldenScoresV116.json")
        self.assertEqual(3175, len(published["cases"]))
        self.assertEqual(415, sum(len(v) for v in published["functions"].values()))

    def test_old_samples_check_can_fail(self):
        broken = copy.deepcopy(self.cfg)
        next(h for h in broken["handDefinitions"] if h["id"] == "quads")["baseMult100"] += 1
        self.assertTrue(golden.old_samples_check(broken)["changed"])

    def test_files_match_the_generator_byte_for_byte(self):
        again = golden.build(self.cfg)
        for path, first, second in zip((golden.SCORES, golden.FUNCTIONS_FILE), golden.artifacts(self.cfg, self.built, self.old), golden.artifacts(self.cfg, again, self.old)):
            self.assertEqual(first, second)
            self.assertEqual(first.encode("utf-8"), path.read_bytes())

    def test_headers_and_counts(self):
        scores, functions = (json.loads(p.read_bytes().decode("utf-8")) for p in (golden.SCORES, golden.FUNCTIONS_FILE))
        self.assertEqual(("p1.1.7", "p1.1.7"), (scores["configVersion"], functions["configVersion"]))
        self.assertEqual((len(scores["cases"]), 300), (scores["caseCount"], scores["casesBySource"]["random"]))
        self.assertEqual({k: len(v) for k, v in functions["functions"].items()}, functions["counts"])
        ids = [c["id"] for c in scores["cases"]] + [e["id"] for v in scores["functions"].values() for e in v] + [e["id"] for v in functions["functions"].values() for e in v]
        self.assertEqual(len(ids), len(set(ids)))
        for case in scores["cases"]:
            self.assertTrue(case["rules"], case["id"])
            self.assertIn("trait", case["input"])

    def test_every_clause_of_9_1_has_samples(self):
        rows = golden.coverage(self.built)
        self.assertGreater(len(rows), 100)
        self.assertTrue(all(len(found) >= least for _, _, least, found in rows))
        self.assertGreaterEqual(sum("mixed" in c["tags"] for c in self.cases if c["source"] == "new"), 30)

    def test_notes_carry_the_same_coverage_table(self):
        notes = (Path(golden.__file__).resolve().parents[1] / "docs/specs/v117/G1_NOTES.md").read_bytes().decode("utf-8")
        self.assertIn(golden.coverage_table(self.built), notes)

    # ---- hand formulas on snapshots written here ----

    def assert_score(self, want, inp):
        self.assertEqual(str(want), self.score(inp)["score"])

    def test_hand_formulas_dice(self):
        self.assert_score(45, hand([("d8", 7), ("d8", 8), ("d8", 2)], ["C12"]))                    # 8+8+2 = 18, a pair ×2.5
        self.assert_score(16, hand([("d8", 8), ("d6", 4)], ["C67"]))                               # 8 + 4×2
        self.assert_score(42, hand([("d8", 7), ("d6", 4), ("d6", 3)], ["C33"]))                    # 7−4 = 3: 14×3
        self.assert_score(3, hand([("d8", 7), ("d6", 3)], modifier="B16"))                         # the 7 is sealed
        self.assert_score(360, hand([("d8", k) for k in range(1, 9)]))                             # 36×10, mixed colours
        eight = self.score(hand([("d8", k) for k in range(1, 9)], ["C142"]))
        self.assertEqual(("1440", 8), (eight["score"], eight["straightRunLength"]))                # 72×10×2

    def test_hand_formulas_pip_flip(self):
        flipped = self.score(hand([("d8", 8), ("d6", 6), ("d8", 2)], ["C72"], pool=[("d8", 7), ("d6", 5)], modifier="B40"))
        self.assertEqual([1, 1, 7], flipped["pipContributions"])                                   # 9−8, 7−6, 9−2
        self.assertEqual(("21", "73"), (flipped["baseTotal"], flipped["score"]))                   # pool 2+2 = 4, ×3 = 12; 21×(2.5+1), a pair, all blue

    def test_hand_formulas_traits(self):
        t = lambda c, growth=0: {"definitionId": c, "growth": growth}  # noqa: E731
        self.assert_score(450, hand([("d6", k) for k in range(1, 6)], trait=t("C83")))              # 15×(10+20)
        self.assert_score(517, hand([("d6", k) for k in range(1, 6)], trait=t("C83", 450)))         # 15×34.5 = 517.5
        self.assert_score(150, hand([("d6", k) for k in range(1, 6)]))
        self.assert_score(102, hand([("d8", 7), ("d8", 8), ("d8", 2)], trait=t("C81")))             # 17×(1+5)
        self.assert_score(55, hand([("d6", 4), ("d6", 2), ("d6", 5)], trait=t("C103")))             # 11×5
        self.assert_score(136, hand([("d6", 3), ("d6", 3), ("d6", 5), ("d6", 5), ("d6", 1)], trait=t("C86")))  # 17×4×2
        gold = hand([("d6", 6), ("d6", 4)], trait=t("C89"))
        gold["dice"][0]["faces"][5]["gold"] = True
        self.assert_score(19, gold)                                                                 # 10×1.5×1.3 = 19.5
        red = self.score(hand([("d8", 7), ("d6", 4), ("d8", 1), ("d6", 3)], trait=t("C25")))
        self.assertEqual(("30", 3, 200), (red["score"], red["redCount"], red["redMult100"]))        # 15×2

    # ---- symmetry ----

    def test_faces_opposites_and_flips(self):
        for kind, n in SIDES.items():
            ids = [f["faceId"] for f in std_faces(kind)]
            self.assertEqual(std_faces(kind), golden.standard_faces(kind))
            for k, fid in enumerate(ids, 1):
                self.assertEqual(ids[n - k], golden.opposite_face(fid))
                self.assertEqual(fid, golden.opposite_face(golden.opposite_face(fid)))
                self.assertEqual(n + 1 - k, golden.flip_pip(k, kind))
                self.assertEqual(k, golden.flip_pip(golden.flip_pip(k, kind), kind))

    def test_flipping_the_dice_undoes_the_modifier(self):
        """B40 on dice showing n+1−p scores like no modifier on dice showing p, for cards that read effective pips only."""
        for dice, cards in (([("d8", 7), ("d6", 3), ("d8", 3)], ["C12"]), ([("d8", 8), ("d6", 5), ("d8", 5)], ["C34", "C67"]), ([("d8", k) for k in (4, 5, 6, 7, 8)], ["C142"])):
            plain, turned = hand(dice, cards), hand([(k, SIDES[k] + 1 - p) for k, p in dice], cards, modifier="B40")
            for a, b in zip(plain["dice"], turned["dice"]):                                         # the same colours up
                colour = a["faces"][a["pip"] - 1]["color"]
                b["faces"][b["pip"] - 1]["color"] = colour
            self.assertEqual(self.score(plain)["score"], self.score(turned)["score"])

    def test_probability_symmetry(self):
        ask = lambda faces, **kw: golden.probability(self.cfg, dict({"faces": faces, "largeBuff": False, "smallBuff": False, "c34Stars": [], "c35Stars": []}, **kw))["units"]  # noqa: E731
        for kind, n in SIDES.items():
            faces = [dict(f, weight=1) for f in std_faces(kind)]
            large, small = ask(faces, largeBuff=True), ask(faces, smallBuff=True)
            self.assertEqual((max(large), max(small)), (large[-1], small[0]))
            self.assertLessEqual(abs(large[-1] - small[0]), 1)
            self.assertAlmostEqual(1.5 / (n + 0.5), large[-1] / 1e6, places=5)
            self.assertEqual(ask(faces), ask(faces, c34Stars=[1], c35Stars=[1]))                     # equal pulls cancel
        for entry in self.built["probability"]["probability"]:
            self.assertEqual((1_000_000, len(entry["input"]["faces"])), (sum(entry["expected"]["units"]), len(entry["expected"]["units"])), entry["id"])
            self.assertGreaterEqual(min(entry["expected"]["units"]), 0)

    def test_doc_percentages_of_2_3_b(self):
        for texture, opposite, other in (("smooth", 9.9, 12.9), ("rough", 15.2, 12.1)):
            faces = [dict(f, weight=1) for f in std_faces("d8")]
            faces[2]["texture"] = texture                                                          # E03, the opposite face is E06
            units = golden.probability(self.cfg, {"faces": faces, "largeBuff": False, "smallBuff": False, "c34Stars": [], "c35Stars": []})["units"]
            self.assertEqual(opposite, round(units[5] / 10000, 1))
            self.assertEqual({other}, {round(u / 10000, 1) for i, u in enumerate(units) if i != 5})

    def test_published_vectors_of_the_v05_contract(self):
        """P0_v0.5.md, section C34/C35: the 13 fixed vectors, at the 15 percentage points per card of that version."""
        smooth, rough = {0: "smooth"}, {0: "rough"}
        for pips, textures, large, small, points, want in (
                ("123456", {}, False, False, 0, "166667 166667 166667 166667 166666 166666"), ("123456", smooth, False, False, 0, "173334 173334 173333 173333 173333 133333"),
                ("123456", rough, False, False, 0, "160000 160000 160000 160000 160000 200000"), ("123456", {}, True, False, 0, "153846 153846 153846 153846 153846 230770"),
                ("123456", {}, True, True, 0, "214286 142857 142857 142857 142857 214286"), ("123456", {}, False, False, 15, "116667 116667 116667 216667 216666 216666"),
                ("123456", {}, False, False, -15, "216667 216667 216667 116667 116666 116666"), ("123456", {}, False, False, 15 - 15, "166667 166667 166667 166667 166666 166666"),
                ("123456", {}, True, False, 15, "103846 103846 103846 203846 203846 280770"), ("123456", {}, True, False, -15, "203846 203846 203846 110989 110989 166484"),
                ("124456", {}, False, False, 15, "91667 91667 191667 191667 216666 216666"), ("166666", {}, True, False, 15, "0 200000 200000 200000 200000 200000"),
                ("666666", {}, False, False, 15, "166667 166667 166667 166667 166666 166666")):
            faces = [dict(f, pip=int(v), weight=1, texture=textures.get(i, "none")) for i, (f, v) in enumerate(zip(std_faces("d6"), pips))]
            exact = golden.exact_probabilities(self.cfg, faces, large, small, points)
            self.assertEqual([int(u) for u in want.split()], golden.quantise(exact, 1_000_000), (pips, textures, large, small, points))

    def test_probability_with_unequal_weights_by_hand(self):
        """P037 written out: weights 1 3 1 1 1 2 1 1, E01 smooth (opposite E08), E06 rough (opposite E03), then C34 moves 25 points."""
        v = [Fraction(w) * Fraction(104, 100) * Fraction(96, 100) for w in (1, 3, 1, 1, 1, 2, 1, 1)]
        v[7], v[2] = Fraction(80, 100) * Fraction(96, 100), Fraction(104, 100) * Fraction(120, 100)
        q = [x / sum(v) for x in v]
        low = sum(q[:3])
        by_hand = [x * (low - Fraction(1, 4)) / low for x in q[:3]] + [x + Fraction(1, 20) for x in q[3:]]
        entry = next(e for e in self.built["probability"]["probability"] if e["id"] == "P037")
        self.assertEqual([1, 3, 1, 1, 1, 2, 1, 1], [f["weight"] for f in entry["input"]["faces"]])
        self.assertTrue(all(abs(u - x * 1_000_000) < 1 for u, x in zip(entry["expected"]["units"], by_hand)))

    # ---- relations between p1.1.6 and p1.1.7 ----

    def test_d6_without_trait_scores_like_the_old_reference(self):
        checked = 0
        for case in self.cases:
            inp = copy.deepcopy(case["input"])
            if any(d["faceId"][0] == "E" for d in inp["dice"] + inp["pool"]):
                continue
            inp["trait"] = None
            old = {k: v for k, v in inp.items() if k != "trait"}
            self.assertEqual(golden.canonical(golden.base.score(old, self.cfg)[0]), golden.canonical(self.score(inp)), case["id"])
            checked += 1
        self.assertGreater(checked, 80)

    def test_trait_scores_like_the_same_card_far_left(self):
        """3-a, 3-c: except for the cards that count or copy cards, the trait works like the one-star card in front of every card."""
        checked = set()
        for case in self.cases:
            inp = case["input"]
            if inp["trait"] is None or inp["modifierId"] == "B25" or SEES_CARDS & {c["definitionId"] for c in inp["controllers"]}:
                continue
            card = dict(hand([("d6", 1)], [inp["trait"]["definitionId"]])["controllers"][0], instanceId="ctl_00", growth=inp["trait"]["growth"])
            as_card = dict(copy.deepcopy(inp), trait=None, controllers=[card] + copy.deepcopy(inp["controllers"]))
            left, right = self.score(inp), self.score(as_card)
            for key in ("score", "scoreNumerator", "scoreDenominator", "triggeredControllerIds", "pipRetriggers", "handMultAdd100", "redCount"):
                self.assertEqual(right[key], left[key], (case["id"], key))
            self.assertEqual([s.replace("ctl_00", "TRAIT") for s in right["triggeredSourceIds"]], left["triggeredSourceIds"], case["id"])
            checked.add(inp["trait"]["definitionId"])
        self.assertEqual(set(golden.TRAIT_CARDS), checked)

    def test_trait_comes_first_and_is_never_a_card(self):
        fired = 0
        for case in self.cases:
            out, trait = case["expected"], case["input"]["trait"]
            for ids in (out["triggeredSourceIds"], [f["emitterId"] for f in out["multiplierFactors"]], [s["emitterId"] for s in out["sourceStars"]],
                        [g["ownerInstanceId"] for g in out["afterScorePlan"]["growthChanges"]]):
                self.assertNotIn("TRAIT", ids[1:], case["id"])
                self.assertTrue(trait or "TRAIT" not in ids, case["id"])
            fired += "TRAIT" in out["triggeredSourceIds"]
            self.assertNotIn("TRAIT", case["input"]["disabledControllerIds"])
        self.assertGreater(fired, 100)

    def test_cards_that_count_cards_do_not_see_the_trait(self):
        pairs = [("d6", 3), ("d6", 3), ("d6", 5), ("d6", 5), ("d6", 2)]
        for card in ("C41", "C47", "C151", "C152", "C161"):
            for others in ([card], [card, "C46"], [card, "C50"]):
                with_trait, without = self.score(hand(pairs, others, {"definitionId": "C86", "growth": 0})), self.score(hand(pairs, others))
                self.assertEqual(Fraction(int(without["scoreNumerator"]), int(without["scoreDenominator"])) * 2,
                                 Fraction(int(with_trait["scoreNumerator"]), int(with_trait["scoreDenominator"])), (card, others))   # exactly the trait's own ×2

    # ---- internal consistency ----

    def test_score_is_the_product_of_its_parts(self):
        for case in self.cases:
            out = case["expected"]
            total = Fraction(int(out["baseTotal"])) * Fraction(out["totalHandMult100"], 100) * Fraction(out["redMult100"], 100) * Fraction(100 + out["additiveTotal100"], 100)
            for f in out["multiplierFactors"] + out["globalFactors"]:
                total *= Fraction(int(f["numerator"]), int(f["denominator"]))
            exact = Fraction(int(out["scoreNumerator"]), int(out["scoreDenominator"]))
            self.assertEqual((total, int(out["score"])), (exact, exact.numerator // exact.denominator), case["id"])

    def test_copy_across_kinds(self):
        full = lambda number, kind, pip, start=0: {"dieId": f"D{number:03d}", "faceId": f"{PREFIX[kind]}{pip:02d}", "lifetime": "permanent", "glass": False,  # noqa: E731
                                                   "faces": [dict(f, weight=1) for f in std_faces(kind)]}
        for source, target in (("d8", "d6"), ("d6", "d8")):
            out = golden.after_score(self.cfg, {"dice": [full(1, source, 3), full(2, target, 5)], "pool": [], "submissionOrdinal": 0,
                                                "controllers": [{"instanceId": "ctl_01", "definitionId": "C07", "star": 1, "cultivationFacesChanged": 0}]})
            second = out["dice"][1]
            self.assertEqual(("D002", source, f"{PREFIX[source]}03"), (second["dieId"], second["kind"], second["faceId"]))
            self.assertEqual([dict(f, weight=1) for f in std_faces(source)], second["faces"])
            self.assertEqual(SIDES[source], out["cultivationFacesChanged"][0]["after"])

    def test_quote_thresholds(self):
        price = lambda pips, reds: golden.die_quote(self.cfg, {"faces": [dict(f, pip=p, color="red" if i < reds else "blue") for i, (f, p) in enumerate(zip(std_faces("d8"), pips))]})["price"]  # noqa: E731
        self.assertEqual((4, 3), (price((1, 2, 4, 5, 6, 6, 8, 8), 4), price((1, 2, 3, 5, 6, 6, 8, 8), 4)))
        self.assertEqual((4, 3), (price((1, 1, 2, 2, 3, 3, 4, 6), 4), price((1, 1, 2, 2, 3, 3, 4, 7), 4)))
        self.assertEqual((4, 3), (price((2, 2, 2, 4, 5, 6, 7, 8), 4), price((2, 2, 3, 4, 5, 6, 7, 8), 4)))
        self.assertEqual((4, 3, 4), (price(range(1, 9), 6), price(range(1, 9), 5), price(range(1, 9), 2)))

    # ---- the hand values really guard the reference: break one rule at a time ----

    def test_a_broken_rule_is_caught_by_the_hand_values(self):
        for name, broken in (("flip_pip", lambda pip, kind: 7 - pip), ("opposite_face", lambda fid: fid[0] + f"{7 - int(fid[1:]) if int(fid[1:]) < 7 else int(fid[1:]):02d}")):
            with mock.patch.object(golden, name, broken):
                with self.assertRaises(ValueError, msg=name):
                    golden.build(self.cfg)
        for card, key, value in (("C34", "targetPips", [4, 5, 6]), ("C67", "pips", [2, 4, 6, 8]), ("C86", "stepNumerator", 300), ("C81", "growthEvent", 50)):
            cfg = copy.deepcopy(self.cfg)
            parameters = next(c for c in cfg["controllers"] if c["id"] == card)["parameters"]
            self.assertNotEqual(value, parameters[key])
            parameters[key] = value
            with self.assertRaises(ValueError, msg=card):
                golden.build(cfg)


if __name__ == "__main__":
    unittest.main()
