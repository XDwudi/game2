"""Guards for the independent p1.1.5 reference scorer, rule functions, shelf and golden vectors (tools/v115_golden.py).

The numbers asserted by hand here are the worked examples of docs/specs/v115/RULES_DELTA.md §5 (C159) and of R-12
(UPDATE_PLAN §4.7 item 12, the C148 example the W4 brief calls §4.3, see G-09), and hand computations of the §2-§7 rules.
Nothing in this file reads or runs the game's C# code, its tests or the balance simulator.
"""
import copy
import json
import sys
import unittest
from fractions import Fraction
from unittest.mock import patch

sys.dont_write_bytecode = True
from pathlib import Path
from tempfile import TemporaryDirectory
from tools import v115_golden as golden

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))  # v115_config imports its siblings by bare name
import v113_config  # noqa: E402
import v115_config  # noqa: E402

NEW_FIELDS = {"retriggerEvents", "retriggerBaseAdd", "straightRunLength", "straightRequiredLength", "scatterMult100", "colorHandMult100"}


class V115GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # V1.1.6 (docs/specs/v116/TEST_CHANGES.md section 4, M1A): the active P0Config.json is p1.1.6 now. As
        # tests/test_v113_golden.py does for p1.1.3, use the exact bytes the released p1.1.5 scorer saw (reproduced by
        # tools/v115_config.py and checked against the golden file's own provenance); recorded paths stay the shipped ones.
        original_path = golden.rel(golden.CONFIG)
        released = v113_config.render(v115_config.build()[0]).encode("utf-8")
        folder = Path(cls.enterClassContext(TemporaryDirectory()))
        historical = folder / "P0Config.json"
        historical.write_bytes(released)
        expected = golden.load(golden.GOLDEN)["inputSha256"][original_path]
        if golden.digest(historical) != expected:
            raise ValueError("Reproduced V1.1.5 configuration differs from the released golden provenance")
        rel = golden.rel
        cls.enterClassContext(patch.object(golden, "CONFIG", historical))
        cls.enterClassContext(patch.object(golden, "rel", lambda p: original_path if Path(p).resolve() == historical else rel(p)))
        cls.cfg = golden.load(golden.CONFIG)
        cls.built = golden.build_all(cls.cfg)
        cls.cases = cls.built["cases"]
        cls.infos = cls.built["infos"]
        cls.by_id = {c["id"]: c for c in cls.cases}
        cls.functions = cls.built["functions"]
        cls.shelf = cls.built["shelf"]
        cls.v114 = golden.load(golden.SOURCE)
        cls.std = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]}
                   for f in cls.cfg["diceDefinition"]["faces"]]

    # ---- helpers ----

    def snapshot(self, dice, cards=(), rolls_left=0, ordinal=0, modifier="", growth=None, previous=None, used=()):
        """A minimal formal snapshot written here, independent of the generator's case builder. `dice` is a list of
        (pip, colour) on standard dice (the face that is up repainted); `cards` a list of definition ids."""
        faces_for = []
        for pip, color in dice:
            faces = copy.deepcopy(self.std)
            faces[pip - 1]["color"] = color
            faces_for.append(faces)
        growth = growth or {}
        return {
            "dice": [{"dieId": f"D{k + 1:03d}", "faceId": f"F0{p}", "pip": p, "glass": False, "lifetime": "permanent", "faces": faces_for[k]}
                     for k, (p, _) in enumerate(dice)],
            "pool": [], "capacity": max(5, len(dice)), "rollsRemaining": rolls_left, "rollsUsed": 3 - rolls_left,
            "submissionsRemainingBefore": 3 - ordinal, "permanentDiceCount": len(dice), "submissionOrdinal": ordinal, "wallet": 0,
            "redWave": False, "blueWave": False, "previousPrimary": previous if previous is not None else ("" if ordinal == 0 else "scatter"),
            "controllers": [{"instanceId": f"ctl_{k + 1:02d}", "definitionId": d, "enchantmentId": "none", "growth": growth.get(k, 0),
                             "growthCatchup": 0, "turnoverUnits2": 3, "activeColor": "", "starPip": 0} for k, d in enumerate(cards)],
            "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "boss" if modifier else "normal", "modifierId": modifier,
            "disabledControllerIds": [], "stageHandsUsed": list(used), "inventoryCount": 0, "ordinaryControllerSlots": 5,
            "scoreItemMultiplier": 0, "stageScoreBefore": "0", "stageTarget": "160", "bindings": None, "debug": False}

    def run_case(self, inp):
        golden.validate("T", inp, self.cfg)
        return golden.score(inp, self.cfg)[0]

    @staticmethod
    def factors(expected, ability=None):
        return [Fraction(int(f["numerator"]), int(f["denominator"])) for f in expected["multiplierFactors"] if ability in (None, f["abilityId"])]

    def new_case(self, start):
        found = [c for c in self.cases if c["source"] == "new" and c["description"].startswith(start)]
        self.assertEqual(1, len(found), start)
        return found[0]

    # ---- files on disk, structure, counts ----

    def test_check_files_match_the_generator(self):
        text, provenance = golden.artifacts(self.cfg, self.built)
        self.assertEqual(text, golden.GOLDEN.read_bytes().decode("utf-8"))
        self.assertEqual(provenance, golden.EVIDENCE.read_bytes().decode("utf-8"))
        published = golden.load(golden.GOLDEN)
        self.assertEqual(("v115-golden-1", "p1.1.5", len(self.cases)), (published["schema"], published["configVersion"], published["caseCount"]))
        self.assertEqual(self.cases, published["cases"])
        self.assertEqual(self.functions, published["functions"])
        self.assertEqual(self.shelf, published["shelf"])
        self.assertEqual(self.built["unlock"], published["unlock"])
        self.assertEqual({golden.rel(p): golden.digest(p) for p in golden.RULES + [golden.CONFIG]}, published["inputSha256"])
        for path in ("docs/specs/v115/RULES_DELTA.md", "docs/specs/v115/W4_OPEN_READINGS.md", "DicePrototype/Assets/Game/Data/P0Config.json"):
            self.assertIn(path, published["inputSha256"])
        self.assertEqual(golden.OPEN_READINGS, published["openReadings"])
        self.assertEqual("docs/specs/v115/W4_OPEN_READINGS.md", published["openReadingsDoc"])
        self.assertEqual(golden.FIELD_NOTES, published["fieldNotes"])
        evidence = json.loads(provenance)
        self.assertFalse(evidence["derived_from_production_code"])
        self.assertEqual(len(self.cases), evidence["cases"])
        self.assertEqual([], evidence["excluded_inputs"])
        self.assertEqual(set(golden.V115_CARDS), set(evidence["v115_card_coverage"]))
        for card, row in evidence["v115_card_coverage"].items():
            self.assertTrue(row["hit"] and row["miss"], card)
            self.assertGreaterEqual(row["triggered"], 1, card)

    def test_same_structure_as_v114(self):
        published = golden.load(golden.GOLDEN)
        self.assertEqual(list(self.v114), list(published))
        old_case = self.v114["cases"][0]
        expected_keys = set(old_case["expected"]) | NEW_FIELDS
        plan_keys = set(old_case["expected"]["afterScorePlan"])
        case_keys = {k for c in self.v114["cases"] for k in c}
        for c in self.cases:
            self.assertLessEqual(set(c), case_keys, c["id"])
            self.assertEqual(golden.INPUT_KEYS, set(c["input"]), c["id"])
            self.assertEqual(expected_keys, set(c["expected"]), c["id"])
            self.assertEqual(plan_keys, set(c["expected"]["afterScorePlan"]), c["id"])
            if c["handChecked"]:
                self.assertIn("handChecks", c)
        self.assertLessEqual(set(self.v114["functions"]), set(self.functions))
        self.assertEqual(set(self.v114["functions"]) | {"requiredStraightLength"}, set(self.functions))
        for name, entries in self.functions.items():
            for e in entries:
                self.assertEqual(golden.FUNCTION_INPUT_KEYS[name], set(e["input"]), e["id"])
        for old, new in zip(self.v114["shelf"], self.shelf):
            self.assertEqual((set(old), old["input"], old["id"]), (set(new), new["input"], new["id"]))
        self.assertTrue(set(self.v114["fieldNotes"]) <= set(published["fieldNotes"]))

    def test_case_count_floor_and_carried_inputs(self):
        by_source = {}
        for c in self.cases:
            by_source[c["source"]] = by_source.get(c["source"], 0) + 1
        self.assertGreaterEqual(len(self.cases), 2550)
        self.assertGreaterEqual(by_source["new"], 250)
        self.assertEqual(len(self.cases), len(self.by_id))
        # Every input of GoldenScoresV114.json is carried unchanged under its own id (G-01); none is illegal under p1.1.5.
        old = self.v114["cases"]
        self.assertEqual((2311, 2311, []), (len(old), by_source[golden.SOURCE_LABEL], self.built["excluded"]))
        for o in old:
            c = self.by_id[o["id"]]
            self.assertEqual(golden.SOURCE_LABEL, c["source"])
            self.assertEqual(o["input"], c["input"], o["id"])
            self.assertEqual({"file", "id", "v114Source", "v114Tags", "origin", "rewrites", "notes"}, set(c["derivedFrom"]))
            self.assertEqual((o["id"], o["source"], o.get("tags", []), o.get("derivedFrom"), []),
                             (c["derivedFrom"]["id"], c["derivedFrom"]["v114Source"], c["derivedFrom"]["v114Tags"], c["derivedFrom"]["origin"],
                              c["derivedFrom"]["rewrites"]))
            self.assertEqual({k: o[k] for k in ("cardId", "family") if k in o}, {k: c[k] for k in ("cardId", "family") if k in c})
            self.assertTrue(c["description"].startswith(f"V114 样例 {o['id']} 的输入按 p1.1.5 重算。"))
        self.assertTrue(all(c["id"].startswith("N") for c in self.cases if c["source"] == "new"))

    def test_new_cases_functions_and_shelf_do_not_read_any_file(self):
        with patch.object(golden, "load", side_effect=AssertionError("file read while building new cases")):
            cases, _ = golden.build_new_cases(self.cfg)
            functions = golden.build_functions(self.cfg)
            unlock = golden.build_unlock()
            shelf = golden.build_shelf(self.cfg)
        self.assertEqual([c for c in self.cases if c["source"] == "new"], cases)
        self.assertEqual(self.functions, functions)
        self.assertEqual(self.built["unlock"], unlock)
        self.assertEqual(self.shelf, shelf)

    # ---- coverage ----

    def test_coverage_has_no_gap(self):
        table, problems = golden.coverage(self.cfg, self.built)
        self.assertEqual([], problems)
        self.assertEqual(golden.SCORING, set(table["cards"]))
        self.assertEqual(50, len(golden.V115_CHANGED))
        self.assertEqual(50, len(set(golden.V115_CHANGED)))
        self.assertEqual(("C159", "C160", "C161"), golden.V115_NEW)

    def test_every_changed_and_new_card_triggers_and_does_not(self):
        """W4 brief: each of the 50 changed cards and the 3 new cards has a new case where a real copy triggers (and the card
        changes the result) and one where a real copy is held and does not trigger (for a card that always triggers: held
        but disabled, G-07); threshold cards also have a boundary case."""
        for card in golden.V115_CARDS:
            for kind in ("hit", "miss"):
                tagged = [(c, i) for c, i in zip(self.cases, self.infos) if c["source"] == "new" and f"{card}:{kind}" in c["tags"]]
                self.assertTrue(tagged, f"{card}:{kind}")
                for c, info in tagged:
                    real = [x["instanceId"] for x in c["input"]["controllers"] if x["definitionId"] == card]
                    self.assertTrue(real, c["id"])
                    fired = set(info["triggered"])
                    off = set(c["input"]["disabledControllerIds"])
                    if kind == "hit":
                        self.assertTrue(set(real) & fired, c["id"])
                        self.assertNotEqual(c["expected"], golden.score(golden.without_card(c["input"], card), self.cfg)[0], c["id"])
                    elif card in golden.ALWAYS:
                        self.assertTrue(set(real) <= off, c["id"])
                    else:
                        self.assertFalse(set(real) & (fired | off), c["id"])
            if card in golden.V115_EDGE_CARDS:
                self.assertTrue(any(f"{card}:edge" in c.get("tags", []) for c in self.cases), card)

    def test_spec_items_and_rulings_have_cases(self):
        tags = {t for c in self.cases if c["source"] == "new" for t in c["tags"]}
        for tag in golden.V115_SPEC_TAGS:
            self.assertIn(tag, tags)
        for i in range(1, 14):
            self.assertIn(f"R-{i:02d}", tags)
        for k in range(4):
            for length in range(2, 7):
                self.assertIn(f"简单顺子:k={k},L={length}", tags)
        for lv in range(13):
            self.assertIn(f"散点:{lv}级", tags)
        for pool in (0, 2, 3, 7):
            self.assertIn(f"观众席:留池{pool}", tags)

    def test_coverage_check_notices_a_missing_case(self):
        def without_tag(tag):
            return dict(self.built, cases=[dict(c, tags=[t for t in c["tags"] if t != tag]) if c["source"] == "new" else c for c in self.cases])

        self.assertIn("C160: no hit case", golden.coverage(self.cfg, without_tag("C160:hit"))[1])
        self.assertIn("C109: no miss case", golden.coverage(self.cfg, without_tag("C109:miss"))[1])
        self.assertIn("C148: no edge case", golden.coverage(self.cfg, without_tag("C148:edge"))[1])
        self.assertIn("RULES_DELTA v115 / W4 brief item without a new scoring case: 观众席:留池7",
                      golden.coverage(self.cfg, without_tag("观众席:留池7"))[1])
        # A tag on a case that does not show it: a miss case relabelled as a hit.
        retag = dict(self.built, cases=[dict(c, tags=[{"C14:miss": "C14:hit", "C14:hit": "C14:x"}.get(t, t) for t in c["tags"]])
                                        if c["source"] == "new" else c for c in self.cases])
        self.assertIn("C14: no hit case", golden.coverage(self.cfg, retag)[1])
        built = dict(self.built, functions=dict(self.functions, requiredStraightLength=[e for e in self.functions["requiredStraightLength"]
                                                                                       if "下限2" not in e["tags"]]))
        self.assertIn("requiredStraightLength: no vector for 下限2", golden.coverage(self.cfg, built)[1])

    # ---- hand-computed assertions (RULES_DELTA v115 §5 C159, R-12 = the C148 example, §2-§4) ----

    def test_section_5_c159_example(self):
        """§5: 没有简单顺子，5 连 ×1.5、6 连 ×3.5；一张简单顺子，4 连 ×1.5、5 连 ×3.5、6 连 ×5.5."""
        straight = lambda n: [(p, "red" if p in (1, 4) else "blue") for p in range(1, n + 1)]  # noqa: E731
        cases = [
            # (dice, simple straights, factor, score): 1..L with the standard colours (1 and 4 red), no pair: H = x10.
            (straight(5), 0, Fraction(3, 2), "225"),    # 15 x 10 x 1.5
            (straight(6), 0, Fraction(7, 2), "735"),    # 21 x 10 x 3.5
            (straight(4), 1, Fraction(3, 2), "150"),    # 10 x 10 x 1.5
            (straight(5), 1, Fraction(7, 2), "525"),    # 15 x 10 x 3.5
            (straight(6), 1, Fraction(11, 2), "1155"),  # 21 x 10 x 5.5
        ]
        for dice, simple, factor, total in cases:
            inp = self.snapshot(dice, ["C29"] * simple + ["C159"])
            expected = self.run_case(inp)
            self.assertEqual([factor], self.factors(expected, "C159"), (len(dice), simple))
            self.assertEqual(total, expected["score"], (len(dice), simple))
            self.assertEqual((len(dice), 5 - simple, "straight"),
                             (expected["straightRunLength"], expected["straightRequiredLength"], expected["primaryHandId"]))
        # Two simple straights (UPDATE_PLAN §4.5): 3 连 x1.5, 6 连 x7.5.
        self.assertEqual([Fraction(3, 2)], self.factors(self.run_case(self.snapshot(straight(3), ["C29", "C29", "C159"])), "C159"))
        self.assertEqual([Fraction(15, 2)], self.factors(self.run_case(self.snapshot(straight(6), ["C29", "C29", "C159"])), "C159"))
        # The vectors of the file carry the same numbers.
        self.assertEqual("225", self.new_case("§5 例 没有简单顺子、5 连")["expected"]["score"])
        self.assertEqual("735", self.new_case("§5 例 没有简单顺子、6 连")["expected"]["score"])
        self.assertEqual("1155", self.new_case("§5 例 一张简单顺子、6 连")["expected"]["score"])

    def test_r12_c148_example(self):
        """R-12 / UPDATE_PLAN §4.7 #12 (the §4.3 C148 example of the brief, G-09): first submission with 2 rolls left: +2,
        then +0.2 growth; second with 1 roll left: +1 + 0.2 = +1.2, then +0.1."""
        pair = [(3, "blue"), (3, "blue"), (5, "blue"), (4, "red"), (2, "blue")]
        first = self.run_case(self.snapshot(pair, ["C148"], rolls_left=2))
        self.assertEqual([200], [e["amount100"] for e in first["additiveEntries"] if e["abilityId"] == "C148"])
        self.assertEqual([{"ownerInstanceId": "ctl_01", "abilityId": "C148", "delta": 20, "reset": False, "halve": False}],
                         first["afterScorePlan"]["growthChanges"])
        self.assertEqual("172", first["score"])  # (17 + 3 x 2) x 2.5 x 3 = 172.5
        second = self.run_case(self.snapshot(pair, ["C148"], rolls_left=1, ordinal=1, growth={0: 20}, previous="pair", used=["pair"]))
        self.assertEqual([120], [e["amount100"] for e in second["additiveEntries"] if e["abilityId"] == "C148"])
        self.assertEqual([("C148", 10)], [(e["abilityId"], e["delta"]) for e in second["afterScorePlan"]["growthChanges"]])
        self.assertEqual("110", second["score"])  # (17 + 3) x 2.5 x 2.2
        none = self.run_case(self.snapshot(pair, ["C148"], rolls_left=0))
        self.assertEqual(([], []), ([e for e in none["additiveEntries"] if e["abilityId"] == "C148"], none["afterScorePlan"]["growthChanges"]))
        self.assertEqual("172", self.new_case("R-12 例 见好就收 第一次")["expected"]["score"])
        self.assertEqual("110", self.new_case("R-12 例 续")["expected"]["score"])

    def test_hand_values_of_the_formula(self):
        # §2.1 / §2.3 scatter: 17 x (1 + 2 x level); §2.2 colours in H; no colour entry in A any more.
        scat = [(1, "red"), (3, "blue"), (5, "blue"), (6, "blue"), (2, "blue")]
        self.assertEqual(("17", 100, 0), (lambda e: (e["score"], e["scatterMult100"], e["colorHandMult100"]))(self.run_case(self.snapshot(scat))))
        blue = self.run_case(self.snapshot([(3, "blue"), (3, "blue"), (5, "blue")]))
        self.assertEqual(("38", 100, 0, "all_blue", 350), (blue["score"], blue["colorHandMult100"], blue["colorAdd100"], blue["colorId"],
                                                           blue["totalHandMult100"]))
        self.assertFalse([e for e in blue["additiveEntries"] if e["kind"] == "color"])
        # C18: red 4 and blue 2: H = scatter 1 + red 1.5 + blue 1 = 3.5, +5: 6 x 3.5 x 6 = 126.
        c18 = self.run_case(self.snapshot([(4, "red"), (2, "blue")], ["C18"]))
        self.assertEqual(("126", 250, ""), (c18["score"], c18["colorHandMult100"], c18["colorId"]))
        # §3.1: three simple straights, Lreq 2; 2-3 is a straight x10.
        two = self.run_case(self.snapshot([(2, "blue"), (3, "red"), (6, "blue")], ["C29", "C29", "C29"]))
        self.assertEqual(("110", 2, 2, "straight"), (two["score"], two["straightRunLength"], two["straightRequiredLength"], two["primaryHandId"]))
        # §4.1 "exactly": full house triggers C84 and C85, quads neither.
        fh = self.run_case(self.snapshot([(5, "blue"), (5, "blue"), (5, "blue"), (2, "red"), (2, "blue")], ["C84", "C85"]))
        quads = self.run_case(self.snapshot([(5, "blue")] * 4 + [(2, "red")], ["C84", "C85"]))
        self.assertEqual(("247", 700, "176", 0), (fh["score"], fh["handMultAdd100"], quads["score"], quads["handMultAdd100"]))
        # §5 C160 / R-04: 一马当先 gives E = 2: base + 50: (17 + 6 + 50) x 2.5 = 182.5.
        pair = [(3, "blue"), (3, "blue"), (5, "blue"), (4, "red"), (2, "blue")]
        echo = self.run_case(self.snapshot(pair, ["C64", "C160"]))
        self.assertEqual(("182", 2, 50), (echo["score"], echo["retriggerEvents"], echo["retriggerBaseAdd"]))
        # §6.5 C161: two other cards grow (C11, C08), g = 2: +0.5.
        g = self.run_case(self.snapshot([(3, "blue"), (3, "blue"), (5, "blue"), (5, "blue")], ["C161", "C11", "C08"]))
        self.assertEqual([("C161", 50), ("C11", 100), ("C08", 30)], [(e["abilityId"], e["delta"]) for e in g["afterScorePlan"]["growthChanges"]])
        self.assertEqual("576", g["score"])

    def test_every_case_follows_the_new_fields(self):
        above_straight = {h["id"] for h in self.cfg["handDefinitions"] if h["structuralPriority"] > 40}
        for c, info in zip(self.cases, self.infos):
            e = c["expected"]
            self.assertEqual(0, e["colorAdd100"], c["id"])
            self.assertFalse([x for x in e["additiveEntries"] if x["kind"] == "color"], c["id"])
            self.assertEqual(sum(r for r, s in zip(e["pipRetriggers"], e["sealedDice"]) if not s), e["retriggerEvents"], c["id"])
            self.assertEqual(e["scatterMult100"] > 0, e["primaryHandId"] == "scatter", c["id"])
            if e["straightRunLength"] >= e["straightRequiredLength"]:
                self.assertIn(e["primaryHandId"], above_straight | {"straight"}, c["id"])
            else:
                self.assertNotEqual("straight", e["primaryHandId"], c["id"])
            if not any(info["kinds"][s] == "C160" for s in info["triggered"]):
                self.assertEqual(0, e["retriggerBaseAdd"], c["id"])

    def test_hand_checks_fail_when_the_rules_are_wrong(self):
        def broken(edit):
            cfg = copy.deepcopy(self.cfg)
            edit(cfg, {c["id"]: c["parameters"] for c in cfg["controllers"]})
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(cfg)

        broken(lambda c, p: p["C159"].update(perExtraPip100=150))
        broken(lambda c, p: p["C148"].update(growthEvent=20))
        broken(lambda c, p: p["C160"].update(baseAddPerRetrigger=20))
        broken(lambda c, p: p["C147"].update(maxRetriggers=2))
        broken(lambda c, p: p["C29"].update(lengthReductionPerSource=0))
        broken(lambda c, p: p["C161"].update(growthEvent=20))
        broken(lambda c, p: p["C158"].update(echoMultiplier100=110))
        broken(lambda c, p: p["C142"].update(scoreMultiplier100=300))
        broken(lambda c, p: next(h for h in c["handDefinitions"] if h["id"] == "scatter").update(incrementPerLevel100=100))
        broken(lambda c, p: next(h for h in c["colorDefinitions"] if h["id"] == "all_red").update(baseAdd100=50, addPerLevel100=50))
        # A scorer without straights, or with the p1.1.4 fixed length 5 whatever the simple straights, is caught.
        with patch.object(golden, "longest_run", lambda values: 0):
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)
        with patch.object(golden, "required_length", lambda cfg, k: 5):
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)

    # ---- configuration contract (RULES_DELTA v115 §9) and functions ----

    def test_config_contract_is_enforced(self):
        golden.check_config(self.cfg)

        def broken(edit, why):
            cfg = copy.deepcopy(self.cfg)
            edit(cfg)
            with self.assertRaisesRegex(ValueError, why):
                golden.check_config(cfg)

        card = lambda cfg, i: next(c for c in cfg["controllers"] if c["id"] == i)  # noqa: E731
        broken(lambda c: c.update(configVersion="p1.1.4"), "stop and report")
        broken(lambda c: c.update(saveSchemaVersion=10), "saveSchemaVersion")
        broken(lambda c: c["controllers"].remove(card(c, "C161")), "153")
        broken(lambda c: card(c, "C159").update(buyPrice=6), "C159 rare 6, rules text rare 7")
        broken(lambda c: c["shop"]["uniqueControllerIds"].remove("C159"), "uniqueControllerIds")
        broken(lambda c: card(c, "C11")["parameters"].update(additiveBonus100=800), "C11")
        broken(lambda c: card(c, "C86")["parameters"].update(stepNumerator=300), "C86")
        broken(lambda c: card(c, "C29")["parameters"].update(minimumStraightLength=4), "C29")
        broken(lambda c: c["handDefinitions"].pop(), "scatter")
        broken(lambda c: next(h for h in c["handDefinitions"] if h["id"] == "pair").update(baseMult100=200), "pair")
        broken(lambda c: next(h for h in c["colorDefinitions"] if h["id"] == "all_blue").update(baseAdd100=25), "colour terms")
        broken(lambda c: c["difficulties"].pop(), "difficulties")
        broken(lambda c: c["difficulties"][2]["normalTargets"].__setitem__(5, "5201"), "odd")
        broken(lambda c: c["difficulties"][0]["normalTargets"].__setitem__(1, "1000"), "times the previous")
        broken(lambda c: c["difficulties"][4]["normalTargets"].__setitem__(0, "100"), "fall with the tier")
        broken(lambda c: c["stages"][0].update(normalTarget="120"), "target field")
        broken(lambda c: c["presentation"].update(contentIconCount=184), "contentIconCount")

    def test_functions_and_shelf(self):
        lengths = {e["input"]["c29Sources"]: e["expected"]["requiredLength"] for e in self.functions["requiredStraightLength"]}
        self.assertEqual({0: 5, 1: 4, 2: 3, 3: 2, 4: 2, 8: 2}, lengths)
        self.assertEqual({"legal": True}, golden.hand_upgrade_legal(self.cfg, "scatter", 11, 0))
        self.assertEqual({"legal": False}, golden.hand_upgrade_legal(self.cfg, "scatter", 12, 8))
        self.assertEqual(8, golden.check_shelf_procedure(self.cfg))
        self.assertEqual([(1, 1), (1, 0), (1, 20261030), (1, 4294967295), (3, 1), (3, 0), (3, 20261030), (3, 4294967295)],
                         [(e["input"]["cycle"], e["input"]["seed"]) for e in self.shelf])
        offers = [e["expected"]["offers"].split(",") for e in self.shelf]
        self.assertTrue(all(len(o) == 4 and len({x.split(":")[0] for x in o}) == 4 for o in offers))

    def test_family_mismatches_are_listed(self):
        evidence = json.loads(golden.EVIDENCE.read_text(encoding="utf-8"))
        listed = sorted(m["id"] for m in evidence["carried_family_mismatches"])
        self.assertEqual(sorted(m["id"] for m in golden.family_mismatches(self.cases, self.infos)), listed)
        self.assertIn("V112-V111-M-C06-miss", listed)
        self.assertEqual(12, len(listed))


if __name__ == "__main__":
    unittest.main()
