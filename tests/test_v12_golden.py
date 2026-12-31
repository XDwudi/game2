"""Guards for the independent p1.2.0 reference (tools/v12_golden.py) and its three sample files.

The snapshots and the numbers asserted by hand are written here, without the generator's shorthand. Nothing in this file reads
or runs the game's C# code, its tests or the balance simulator.
"""
import copy
import json
import sys
import tempfile
import types
import unittest
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True
from tools import v12_golden as golden

RED = (1, 4)
SCRIPT = Path(golden.__file__).resolve()


def die(number, pip, temporary=False):
    return {"dieId": f"D{number:03d}", "faceId": f"F{pip:02d}", "pip": pip, "glass": False, "lifetime": "stage_temporary" if temporary else "permanent",
            "faces": [{"faceId": f"F{k:02d}", "pip": k, "color": "red" if k in RED else "blue", "texture": "none", "gold": False} for k in range(1, 7)]}


def hand(pips, cards=(), pool=(), modifier="", trait=None, **more):
    """Standard six-sided dice; cards: ids, or (id, star). The third and last roll is used, three submissions are left."""
    cards = [c if isinstance(c, tuple) else (c, 1) for c in cards]
    inp = {
        "dice": [die(i + 1, p) for i, p in enumerate(pips)],
        "pool": [{"dieId": f"D{len(pips) + i + 1:03d}", "faceId": f"F{p:02d}", "pip": p, "color": "red" if p in RED else "blue"} for i, p in enumerate(pool)],
        "capacity": max(5, len(pips)), "rollsRemaining": 0, "rollsUsed": 3, "submissionsRemainingBefore": 3, "permanentDiceCount": len(pips) + len(pool),
        "submissionOrdinal": 0, "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "",
        "controllers": [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": c, "enchantmentId": "none", "growth": 0, "growthCatchup": 0, "turnoverUnits2": 3,
                         "activeColor": "", "starPip": 0, "star": star, "enchantmentIds": []} for i, (c, star) in enumerate(cards)],
        "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "boss" if modifier else "normal", "modifierId": modifier, "disabledControllerIds": [],
        "stageHandsUsed": [], "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0, "stageScoreBefore": "0", "stageTarget": "1000000000",
        "bindings": None, "debug": False, "trait": trait}
    assert set(more) <= set(inp)
    return dict(inp, **more)


def product(out):
    """floor(B x H x R x (1 + A) x M x G) from the parts a sample records."""
    total = Fraction(int(out["baseTotal"])) * Fraction(out["totalHandMult100"], 100) * Fraction(out["redMult100"], 100) * Fraction(100 + out["additiveTotal100"], 100)
    for f in out["multiplierFactors"] + out["globalFactors"]:
        total *= Fraction(int(f["numerator"]), int(f["denominator"]))
    return total


class V12GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg = golden.load_config()
        cls.old = golden.old_samples(cls.cfg)
        cls.built = golden.build(cls.cfg)
        cls.cases, cls.functions = cls.built["cases"], cls.built["functions"]
        cls.texts = golden.artifacts(cls.cfg, cls.built, cls.old)

    def score(self, inp):
        return golden.score(inp, self.cfg)[0]

    def assert_score(self, want, inp):
        self.assertEqual(str(want), self.score(inp)["score"])

    # ---- old samples (G1-1) ----

    def test_old_samples_without_a_changed_card_are_identical(self):
        self.assertEqual([], self.old["breaches"])
        for name, total, without in (("GoldenScoresV116.json", 3175, 2412), ("GoldenScoresV117.json", 522, 369)):
            row = self.old["files"][name]
            self.assertEqual((total, without, without), (row["cases"], row["withoutChangedCards"], row["withoutChangedCardsSame"]), name)
            self.assertEqual(row["withChangedCards"], row["withChangedCardsSame"] + row["changed"])
        self.assertEqual({"v116Functions": 415, "v116Shelf": 10, "v116Unlock": 13, "v117Probability": 80, "v117Functions": 112, "v117StarPip": 7}, self.old["vectors"])
        for e in self.old["changed"]:
            self.assertTrue(e["rules"] and e["changedCards"], e["id"])

    def test_old_samples_check_can_fail(self):
        broken = copy.deepcopy(self.cfg)
        next(h for h in broken["handDefinitions"] if h["id"] == "quads")["baseMult100"] += 1
        self.assertTrue(golden.old_samples(broken)["breaches"])
        broken = copy.deepcopy(self.cfg)
        next(c for c in broken["controllers"] if c["id"] == "C55")["parameters"]["growthEvent"] += 1
        self.assertTrue(golden.old_samples(broken)["breaches"])

    def test_rescored_file_holds_exactly_what_changed(self):
        content = json.loads(self.texts[2])
        listed = {(e["source"], e["id"]): e for e in content["entries"]}
        self.assertEqual((content["entryCount"], 343), (len(listed), len(listed)))
        checked = 0
        for name in ("GoldenScoresV116.json", "GoldenScoresV117.json"):
            for case in golden.load(golden.DATA / name)["cases"]:
                now, entry = self.score(case["input"]), listed.get((name, case["id"]))
                if entry is None:
                    self.assertEqual(golden.canonical(case["expected"]), golden.canonical(now), case["id"])
                    continue
                checked += 1
                self.assertEqual(golden.canonical(now), golden.canonical(entry["expected"]), case["id"])
                self.assertEqual(case["expected"]["score"], entry["oldScore"])
                self.assertEqual([k for k in now if now[k] != case["expected"][k]], entry["changedFields"], case["id"])
                self.assertTrue(entry["changedFields"] or entry["changedRecords"], case["id"])
        self.assertEqual(343, checked)
        self.assertGreaterEqual(sum("handScore" in e for e in content["entries"]), 30)
        self.assertEqual(([], []), (content["diamondBelowThree"], content["diamondNotFour"]))

    # ---- files (G1-4) ----

    def test_files_match_the_generator_byte_for_byte(self):
        again = golden.artifacts(self.cfg, golden.build(self.cfg), golden.old_samples(self.cfg))
        for path, first, second in zip((golden.SCORES, golden.FUNCTIONS_FILE, golden.RESCORED), self.texts, again):
            self.assertEqual(first, second)
            self.assertEqual(first.encode("utf-8"), path.read_bytes(), path.name)

    def test_headers_and_counts(self):
        scores, functions, rescored = (json.loads(p.read_bytes().decode("utf-8")) for p in (golden.SCORES, golden.FUNCTIONS_FILE, golden.RESCORED))
        self.assertEqual({"p1.2.0"}, {x["configVersion"] for x in (scores, functions, rescored)})
        self.assertEqual((len(scores["cases"]), 300), (scores["caseCount"], scores["casesBySource"]["random"]))
        self.assertGreaterEqual(scores["casesBySource"]["new"], 200)
        self.assertEqual({k: len(v) for k, v in functions["functions"].items()}, functions["counts"])
        self.assertEqual({"submitCapacity", "starCandidates", "heldItems", "companionGrowth", "focusPool", "ladderDice"}, set(functions["counts"]))
        ids = [c["id"] for c in scores["cases"]] + [e["id"] for v in functions["functions"].values() for e in v]
        self.assertEqual(len(ids), len(set(ids)))
        for case in scores["cases"]:
            if case["source"] == "new":
                self.assertTrue(case["rules"] and case["handChecked"], case["id"])
        previous = golden.load(golden.OLD_V117)["cases"][0]
        self.assertEqual((list(previous["input"]), list(previous["expected"])), (list(scores["cases"][0]["input"]), list(scores["cases"][0]["expected"])))   # the format of p1.1.7

    def test_every_clause_has_samples(self):
        rows = golden.coverage(self.built)
        self.assertGreater(len(rows), 200)
        self.assertTrue(all(len(found) >= least for _, _, least, found in rows))

    def test_notes_carry_the_same_tables(self):
        notes = (SCRIPT.parents[1] / "docs/specs/v12/G1_NOTES.md").read_bytes().decode("utf-8")
        self.assertIn(golden.coverage_table(self.built), notes)
        self.assertIn(golden.readings_table(self.built), notes)

    def test_bulk_does_not_depend_on_the_number_of_processes(self):
        with tempfile.TemporaryDirectory() as folder:
            one, two = (Path(folder) / f"{jobs}.json" for jobs in (1, 2))
            self.assertEqual(golden.write_bulk(one, 600, 7, 1), golden.write_bulk(two, 600, 7, 2))
            self.assertEqual(one.read_bytes(), two.read_bytes())
            cases = json.loads(one.read_bytes().decode("utf-8"))["cases"]
        self.assertEqual(600, len(cases))
        for case in cases[::20]:
            self.assertEqual(golden.canonical(case["expected"]), golden.canonical(self.score(case["input"])))

    # ---- hand formulas on snapshots written here ----

    def test_hand_formulas_set_cards(self):
        self.assert_score(1680, hand([1, 2, 3, 4, 5, 6], ["C142"]))                          # 21×(1+3)×10×2
        self.assert_score(600, hand([1, 2, 3, 4, 5], ["C142"]))                              # 15×2×10×2
        for k, base, h, r, m in ((3, 36, 6.5, 2, 1), (4, 48, 9.5, 3, 1), (5, 60, 13.5, 4.5, 2), (6, 72, 19.5, 6, 3), (7, 84, 28.5, 8, 4), (8, 96, 41.5, 11, 5)):
            self.assert_score(int(base * h * r * m), hand([4] * k, ["C69"]))
            self.assert_score(int(base / 3 * 5 * h * r * m), hand([4] * k, ["C69", "C69"]))   # 2-c: twice the retriggers, one factor
        self.assert_score(2106, hand([4] * 5, ["C146", "C146"]))                             # 20×13.5×6×1.3
        self.assert_score(684, hand([4] * 4, ["C146"]))                                      # 16×9.5×4.5
        for k, growth in ((2, None), (3, 80), (4, 100), (8, 180)):
            changes = self.score(hand([4] * k, ["C57"]))["afterScorePlan"]["growthChanges"]
            self.assertEqual([growth] if growth else [], [g["delta"] for g in changes])

    def test_hand_formulas_adds_on_one_die(self):
        for card, cards, pool, want in (("C108", ["C108"], (), [15, 4, 2]), ("C70", ["C70"], (3, 3), [11, 4, 2]), ("C50", ["C50"], (), [5, 4, 12]),
                                        ("C76", ["C76"], (), [5, 14, 2]), ("C06", ["C06"], (), [11, 10, 8])):
            out = self.score(hand([5, 4, 2], cards, pool))
            self.assertEqual((want, [], str(sum(want))), (out["pipContributions"], out["controllerBaseAdds"], out["score"]), card)
        self.assertEqual([9, 9, 5, 4], self.score(hand([5, 5, 5, 4], ["C27"]))["pipContributions"])
        self.assert_score(6, hand([6, 4, 2], ["C108"], modifier="B05"))                      # the first die is sealed: 4+2
        self.assert_score(57, hand([5, 4, 2], ["C50", "C65"]))                               # 9+12×4
        self.assert_score(16, hand([5, 4, 2], ["C50"], modifier="B39"))                      # 9+2+5

    def test_adds_on_one_die_total_the_old_whole_hand_adds(self):
        """3.1-a: with the same numbers, and without seals, retriggers and per-die multipliers, the old rule and the new rule give the same score."""
        for card in ("C108", "C70", "C50", "C76", "C06", "C27"):
            for star in (1, 2):
                for pips in ([5], [5, 4], [5, 5, 4], [2, 2, 6, 6, 1]):
                    inp = hand(pips, [(card, star)], [3, 6])
                    self.assertEqual(golden.v117.score(inp, self.cfg)[0]["score"], self.score(inp)["score"], (card, star, pips))

    def test_hand_formulas_retriggers(self):
        for card, star, pips, want, retriggers, more in (
                ("C49", 1, [5, 4, 2], 40, [1, 0, 0], {}), ("C49", 2, [5, 4, 2], 217, [4, 0, 0], {}),                 # 16×2.5; 31×7
                ("C153", 1, [5, 4, 2], 128, [1, 0, 0], {}), ("C91", 1, [2, 6, 4], 63, [0, 1, 0], {}),                # 16×8; 18×3.5
                ("C19", 1, [1, 5, 3], 35, [1, 0, 0], {}), ("C105", 1, [4, 5], 108, [1, 1], {}),                      # 10×3.5; 18×6
                ("C148", 1, [5, 4, 2], 32, [0, 0, 1], {"rollsRemaining": 1, "rollsUsed": 2})):                       # (13+3)×2
            out = self.score(hand(pips, [(card, star)], **more))
            self.assertEqual((str(want), retriggers), (out["score"], out["pipRetriggers"]), (card, star))

    def test_hand_formulas_conditions(self):
        last = {"submissionOrdinal": 2, "submissionsRemainingBefore": 1, "previousPrimary": "scatter"}
        self.assert_score(272, hand([5, 4, 2], ["C102", "C153"], **last))                    # 16×(1+9+7)
        self.assert_score(11, hand([5, 4, 2], ["C153"], **last))
        self.assert_score(272, hand([5, 4, 2], ["C102", "C153"], modifier="B26", **last))    # the boss does not see a first submission
        self.assert_score(455, hand([4, 5, 1], ["C104", "C18"]))                             # 10×3.5×13
        self.assert_score(38, hand([5, 4, 2], ["C63"], [3, 3]))                              # 11×3.5
        temporary = hand([5, 4, 2], ["C63"], [3])
        temporary["dice"][2] = die(3, 2, True)
        self.assert_score(33, dict(temporary, permanentDiceCount=3))                         # 11×(1+4×0.5)
        self.assert_score(86, hand([5, 4, 2], ["C135"], inventoryCount=3))                   # 11+3×25

    def test_hand_formulas_growth(self):
        deltas = lambda cards, **kw: [(g["ownerInstanceId"][-1], g["delta"]) for g in self.score(hand([5, 5, 4], cards, **kw))["afterScorePlan"]["growthChanges"]]  # noqa: E731
        self.assertEqual([("2", 100)], deltas(["C46", "C84"]))
        self.assertEqual([("1", 50)], deltas(["C84", "C46"]))
        self.assertEqual([("3", 100)], deltas(["C46", "C46", "C84"]))
        self.assertEqual([("2", 100), ("3", 50), ("4", 3)], deltas(["C46", "C161", "C84", "C55"]))
        self.assertEqual([("1", 25), ("3", 100)], deltas(["C161", "C46", "C84"]))
        self.assertEqual([("2", 50)], deltas(["C46", "C84"], modifier="B25", disabledControllerIds=["ctl_01"]))

    def test_face_changes_of_hands_without_face_lists(self):
        """v111 6.1: without frozen faces only the rewrites that need them are skipped. C126 changes the pool dice, which the
        snapshot names; the other seven read or change a physical face of a submitted die."""
        def short(inp):
            dice = [{**{k: v for k, v in d.items() if k != "faces"}, "faceId": "F01", "faces": [], "color": "red" if d["pip"] in RED else "blue", "gold": False} for d in inp["dice"]]
            return dict(inp, dice=dice)

        def changes(inp):
            return [(f["sourceId"], f["dieId"], f["faceId"], f["kind"], f["amount"]) for f in self.score(inp)["afterScorePlan"]["faceChanges"]]

        for star, kind, amounts in ((1, "pipDelta", (2, 2)), (2, "pipSet", (6, 8))):
            inp = hand([5, 4], [("C126", star)], [5])
            inp["pool"].append({"dieId": "D004", "faceId": "E07", "pip": 7, "color": "red"})
            inp["permanentDiceCount"] = 4
            want = [("C126", "D003", "F05", kind, amounts[0]), ("C126", "D004", "E07", kind, amounts[1])]
            self.assertEqual((want, want), (changes(inp), changes(short(inp))), star)
            whole, brief = self.score(inp), self.score(short(inp))
            self.assertEqual(golden.canonical(whole), golden.canonical(brief))                # nothing else of this hand reads the faces
        self.assertEqual([], changes(short(hand([5, 4], ["C126"]))))                          # no pool dice, no change
        self.assertEqual([], changes(short(hand([5, 4], ["C126"], [5], modifier="B25", disabledControllerIds=["ctl_01"]))))
        for card in ("C117", "C118", "C119", "C122", "C123", "C124", "C127"):
            for star in (1, 2):
                inp = hand([5, 4], [(card, star)], [5])
                self.assertTrue(changes(inp), (card, star))
                self.assertEqual([], changes(short(inp)), (card, star))
                self.assertEqual(self.score(inp)["triggeredSourceIds"], self.score(short(inp))["triggeredSourceIds"])

    def test_hand_values_of_the_functions(self):
        capacity = lambda set_id, cards="", boss="", items=0, off=False: golden.submit_capacity(self.cfg, {  # noqa: E731
            "setId": set_id, "controllers": [{"instanceId": f"ctl_{i}", "definitionId": c, "alive": True, "star": 1} for i, c in enumerate(cards.split())], "bindings": {},
            "stageDisabledIds": [], "handDisabledIds": [], "modifierId": boss, "traitDisabled": off, "expanders": items})["capacity"]
        self.assertEqual((5, 6, 7, 8, 8, 5, 6), (capacity("std"), capacity("ladder"), capacity("ladder", "C21"), capacity("ladder", "C21 C22"), capacity("ladder", items=3),
                                                 capacity("ladder", boss="B10"), capacity("ladder", off=True)))
        d6, d8 = list(range(1, 7)), list(range(1, 9))
        stars = lambda dice, ticket: golden.star_candidates(self.cfg, {"dice": [{"facePips": f} for f in dice], "holders": [{"instanceId": "a", "ticket": ticket}], "mimics": []})  # noqa: E731
        self.assertEqual((d8, 8), (stars([d8, d8], 7)["candidates"], stars([d8, d8], 7)["starPips"][0]["starPip"]))
        self.assertEqual(d6, stars([d8, d6], 0)["candidates"])
        self.assertEqual(([5], 1), (stars([[5] * 6, d6], 0)["candidates"], stars([[5] * 6, d6], 0)["draws"]))

    def test_the_ladder_dice(self):
        faces = [[(f["pip"], f["color"]) for f in e["expected"]["faces"]] for e in self.functions["ladderDice"]]
        blue = [(p, "blue") for p in (2, 2, 2, 3, 3, 3)]
        red = [(4, "red")] * 3 + [(5, "blue")] * 3
        self.assertEqual([[(1, "red")] * 3 + [(6, "blue")] * 3, blue, blue, red, red], faces)
        configured = next(s for s in self.cfg["startingSets"] if s["id"] == "ladder")["dice"]
        self.assertEqual(faces, [[(f["pipValue"], f["colorId"]) for f in d] for d in configured])

    # ---- internal consistency ----

    def test_score_is_the_product_of_its_parts(self):
        old = [e["expected"] for e in self.old["changed"]]
        for out in [c["expected"] for c in self.cases] + old:
            total = product(out)
            self.assertEqual((total, int(out["score"])), (Fraction(int(out["scoreNumerator"]), int(out["scoreDenominator"])), total.numerator // total.denominator))
            self.assertEqual(int(out["pipSum"]), sum(c * (1 + r) for c, r in zip(out["pipContributions"], out["pipRetriggers"])))
            self.assertFalse({"C108", "C70", "C50", "C76", "C06", "C27"} & {a["abilityId"] for a in out["controllerBaseAdds"]})
            for card in ("C69", "C146"):
                self.assertLessEqual(out["triggeredMultiplierIds"].count(card), 1)

    def test_offer_slots_are_consistent(self):
        rarity = {c["id"]: c["rarity"] for c in self.cfg["controllers"]}
        for e in self.functions["focusPool"]:
            out, inp = e["expected"], e["input"]
            ids = [c["id"] for c in out["candidates"]]
            self.assertEqual((sorted(ids), out["candidateCount"], out["totalWeight"]), (ids, len(set(ids)), sum(c["weight"] for c in out["candidates"])), e["id"])
            self.assertEqual([{"common": 6, "uncommon": 4, "rare": 2}[rarity[i]] for i in ids], [c["weight"] for c in out["candidates"]], e["id"])
            self.assertFalse(set(ids) & (set(inp["earlierIds"]) | set(inp["reservedIds"])), e["id"])
            if out["rule"] == "focus":
                self.assertTrue(inp["afterBoss"] and inp["slotIndex"] == inp["slotCount"] - 1 > 0 and not inp["fromExpansion"], e["id"])

    # ---- the hand values really guard the reference: break one rule at a time ----

    def test_broken_numbers_are_caught_by_the_hand_values(self):
        for card, key, value in (("C142", "retriggersPerExtraPip", 1), ("C69", "groupMultiplierCap", 9), ("C69", "groupMultiplierFrom", 4), ("C146", "minRedGroup", 5),
                                 ("C57", "growthEventPerExtraRed", 50), ("C57", "groupMultiplierCap", 9), ("C49", "retriggers", 2), ("C19", "maxRetriggerDice", 3),
                                 ("C46", "rightGrowthMultiplier", 3), ("C102", "alsoFirstSubmission", False), ("C104", "alsoEvenColors", False), ("C161", "growthEvent", 30)):
            cfg = copy.deepcopy(self.cfg)
            parameters = next(c for c in cfg["controllers"] if c["id"] == card)["parameters"]
            self.assertNotEqual(value, parameters[key])
            parameters[key] = value
            with self.assertRaisesRegex(ValueError, "hand-computed", msg=f"{card} {key}"):
                golden.build(cfg)
        cfg = copy.deepcopy(self.cfg)
        next(s for s in cfg["startingSets"] if s["id"] == "ladder")["submitCapacityDelta"] = 0
        with self.assertRaises(ValueError):
            golden.build(cfg)

    def test_broken_rules_are_caught_by_the_hand_values(self):
        """Each line changes one rule in the text of the reference; building the samples must then fail on what was written by hand:
        a score or another figure, a card that must not be offered, or a drawing ticket that no longer has a candidate."""
        source = SCRIPT.read_text(encoding="utf-8")
        for rule, old, new in (
                ("2-c", 'if leftmost[a] != s["emitter"] or k <', "if k <"),
                ("2-d", 'if leftmost[a] != s["emitter"] or red_count <', "if red_count <"),
                ("2-a", "* (run_length - need)\n", "* (run_length - 5)\n"),
                ("3.1-a", "contributions.append(0 if sealed[i] else v)", "contributions.append(v - pips[i] if sealed[i] else v)"),
                ("3.1 C108", 'i == p["index"]: v += cut(pips[i]', 'i == p["index"]: v += cut(dice[i]["p"]'),
                ("3.1 C76", "middle = (n - 1) // 2", "middle = n // 2"),
                ("3.1-b", 'elif a == "C70" and i == 0: v += cut(pool_n * p["baseAddPerPoolDie"])', 'elif a == "C70" and i == 0: v += pool_n * p["baseAddPerPoolDie"]'),
                ("3.1 C27", 'and nth_of_pip[i] < p["minCountPerGroup"]:', "and True:"),
                ("3.2 C91", "and (i == n - 1 or pips[i] > pips[i + 1]): retriggers", "and (i < n - 1 and pips[i] > pips[i + 1]): retriggers"),
                ("3.2 C105", '                retriggers[red_n] += p["retriggers"]', "                pass"),
                ("3.2 C153", 'if s["emitter"] in fired: retriggers[0] += p["retriggers"]', 'retriggers[0] += p["retriggers"]'),
                ("3.2 C148", 'if s["emitter"] in fired: retriggers[n - 1] += p["retriggers"]', 'if s["emitter"] in fired: retriggers[n - 1] += p["retriggers"] * rolls_left'),
                ("3.3-a", 'if ("FirstHalf" in fx and ordinal == 0)', 'if ("FirstHalf" in fx and (ordinal == 0 or also_first))'),
                ("3.3-c", "return max(n + pool_n, permanent) *", "return permanent *"),
                ("3.4-a", 'for d in inp["dice"] for p in d["facePips"]', 'for d in inp["dice"] if d["lifetime"] == LIFETIME_PERMANENT for p in d["facePips"]'),
                ("3.5-c", '            del bar[e["index"]]\n        elif', '            del bar[e["index"]]\n            used_up += 1\n        elif'),
                ("3.5-d", "            used_up = 0\n", "            pass\n"),
                ("3.6-a", 'if a["definitionId"] == "C46" and a["instanceId"] not in disabled}', 'if a["definitionId"] == "C46"}'),
                ("3.6-a", "right_of_c46 = {b[", "right_of_c46 = {a["),
                ("3.7-c", 'counted = False\n            grow("C62"', 'counted = True\n            grow("C62"'),
                ("3.7-d", '["growthEvent"] * len(grown) if counted', '["growthEvent"] * min(1, len(grown)) if counted'),
                ("v111 6.1", 'not (frozen_faces or a == "C126")', "not frozen_faces"),
                ("4-b", 'inp["modifierId"], inp["expanders"], False)', 'inp["modifierId"], 0, False)'),
                ("5-a", 'elif inp["afterBoss"] and inp["slotIndex"]', 'elif inp["slotIndex"]'),
                ("5-b", '| {s["traitControllerId"]} |', "|"),
                ("5-f", 'if inp["place"] == "shelf" and not inp["fromExpansion"]:', 'if inp["place"] == "shelf":'),
                ("5-g", 'if inp["slotIndex"] == 0:', 'if inp["slotIndex"] == 0 and inp["slotCount"] > 1:')):
            with self.subTest(rule=rule, change=new.strip()):
                self.assertEqual(1, source.count(old), "the line to break is not there exactly once")
                module = types.ModuleType("broken_v12_golden")
                module.__file__ = str(SCRIPT)
                exec(compile(source.replace(old, new), "broken_v12_golden", "exec"), module.__dict__)
                with self.assertRaisesRegex(ValueError, "hand-computed|must not be a candidate|ticket outside the candidates"):
                    module.build(self.cfg)


if __name__ == "__main__":
    unittest.main()
