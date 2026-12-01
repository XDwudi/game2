"""Guards for the independent p1.1.3 reference scorer, rule functions, shelf and golden vectors (tools/v113_golden.py).

The numbers asserted here are the worked examples of docs/specs/v113/RULES_DELTA.md §2 and §6.1 and hand computations
of the §6 rules, written out by hand. Nothing in this file reads or runs the game's C# code.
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
from tools import v113_config
from tools import v113_golden as golden


class V113GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # Use the exact bytes the released scorer saw. Its recorded paths remain relative to the shipped project.
        original_path = golden.rel(golden.CONFIG)
        released = v113_config.render(v113_config.build()).encode("utf-8")
        folder = Path(cls.enterClassContext(TemporaryDirectory()))
        historical = folder / "P0Config.json"
        historical.write_bytes(released)
        expected = golden.load(golden.GOLDEN)["inputSha256"][original_path]
        if golden.digest(historical) != expected:
            raise ValueError("Reproduced V1.1.3 configuration differs from the released golden provenance")
        rel = golden.rel
        cls.enterClassContext(patch.object(golden, "CONFIG", historical))
        cls.enterClassContext(patch.object(golden, "rel", lambda p: original_path if Path(p).resolve() == historical else rel(p)))
        cls.cfg = golden.load(historical)
        cls.built = golden.build_all(cls.cfg)
        cls.cases = cls.built["cases"]
        cls.by_id = {c["id"]: c for c in cls.cases}
        cls.functions = cls.built["functions"]
        cls.unlock = cls.built["unlock"]
        cls.shelf = cls.built["shelf"]
        cls.v112 = golden.load(golden.source_vectors())

    def case(self, start):
        """The one new case whose description starts with `start`."""
        found = [c for c in self.cases if c["source"] == "new" and c["description"].startswith(start)]
        self.assertEqual(1, len(found), start)
        return found[0]

    def expect(self, start, **fields):
        expected = self.case(start)["expected"]
        for key, value in fields.items():
            where = expected["afterScorePlan"] if key in expected["afterScorePlan"] else expected
            self.assertEqual(value, where[key], f"{start}: {key}")
        return expected

    def vector(self, kind, start):
        found = [e for e in self.functions[kind] if e["description"].startswith(start)]
        self.assertEqual(1, len(found), start)
        return found[0]

    @staticmethod
    def factors(expected):
        return [(f["abilityId"], Fraction(int(f["numerator"]), int(f["denominator"]))) for f in expected["multiplierFactors"]]

    # ---- files on disk, counts, structure ----

    def test_check_files_match_the_generator(self):
        text, provenance = golden.artifacts(self.cfg, self.built)
        self.assertEqual(text, golden.GOLDEN.read_bytes().decode("utf-8"))
        self.assertEqual(provenance, golden.EVIDENCE.read_bytes().decode("utf-8"))
        published = golden.load(golden.GOLDEN)
        self.assertEqual((golden.SCHEMA, "p1.1.3", len(self.cases)), (published["schema"], published["configVersion"], published["caseCount"]))
        self.assertEqual(self.cases, published["cases"])
        self.assertEqual(self.functions, published["functions"])
        self.assertEqual(self.shelf, published["shelf"])
        self.assertEqual(self.unlock, published["unlock"])
        # The header carries the SHA-256 of the rules texts and of the configuration, the readings and the field notes.
        self.assertEqual({golden.rel(p): golden.digest(p) for p in golden.RULES + [golden.CONFIG]}, published["inputSha256"])
        self.assertIn("docs/specs/v113/RULES_DELTA.md", published["inputSha256"])
        self.assertIn("DicePrototype/Assets/Game/Data/P0Config.json", published["inputSha256"])
        self.assertEqual(golden.OPEN_READINGS, published["openReadings"])
        self.assertEqual(golden.OPEN_READINGS_DOC, published["openReadingsDoc"])
        self.assertTrue((golden.ROOT / golden.OPEN_READINGS_DOC).is_file())
        self.assertEqual(golden.FIELD_NOTES, published["fieldNotes"])
        evidence = json.loads(provenance)
        self.assertFalse(evidence["derived_from_production_code"])
        self.assertEqual(len(self.cases), evidence["cases"])
        self.assertEqual(len(self.built["excluded"]), len(evidence["excluded_inputs"]))
        self.assertTrue(all(e["reason"] and e["cards"] for e in evidence["excluded_inputs"]))
        self.assertEqual(set(golden.V113_EFFECTS), set(evidence["v113_effect_coverage"]))
        for card, row in evidence["v113_effect_coverage"].items():
            self.assertGreaterEqual(row["changesScore"], 1, card)
            self.assertGreaterEqual(row["mimicTriggered"], 1, card)
            self.assertGreaterEqual(row["triggeredUnderB29"], 1, card)

    def test_case_count_floor_and_sources(self):
        by_source = {}
        for c in self.cases:
            by_source[c["source"]] = by_source.get(c["source"], 0) + 1
        self.assertGreaterEqual(len(self.cases), 2300)
        self.assertGreaterEqual(by_source["new"], 90)
        self.assertEqual(len(self.cases), len(self.by_id))
        # Every input of GoldenScoresV112.json is either carried unchanged or excluded because it holds C78 / C79.
        old = self.v112["cases"]
        self.assertEqual(len(old), self.built["seen"])
        self.assertEqual(len(old), by_source[golden.SOURCE_LABEL] + len(self.built["excluded"]))
        retired = {"C78", "C79"}
        with_retired = sorted(o["id"] for o in old if {c["definitionId"] for c in o["input"]["controllers"]} & retired)
        self.assertEqual(with_retired, sorted(e["id"] for e in self.built["excluded"]))
        self.assertEqual(["V111-L09-N124", "V111-L09-N231", "V111-L09-N232", "V111-L09-N234", "V111-L09-N236", "V111-L10-P180",
                          "V111-L10-P190", "V111-L10-P203", "V111-Q141", "Y078"], with_retired)
        self.assertTrue(all("§6.1" in e["reason"] and set(e["cards"]) <= retired for e in self.built["excluded"]))
        carried = {c["derivedFrom"]["id"]: c for c in self.cases if c["source"] == golden.SOURCE_LABEL}
        for o in old:
            if o["id"] in with_retired:
                continue
            c = carried[o["id"]]
            self.assertEqual(o["input"], c["input"], o["id"])
            self.assertEqual(f"V112-{o['id']}", c["id"])
            self.assertEqual(o["source"], c["derivedFrom"]["v112Source"])
            self.assertEqual(o.get("tags", []), c["derivedFrom"]["v112Tags"])
            self.assertEqual([], c["derivedFrom"]["rewrites"])
        kept = {}
        for c in carried.values():
            kept[c["derivedFrom"]["v112Source"]] = kept.get(c["derivedFrom"]["v112Source"], 0) + 1
        self.assertEqual({"GoldenScoresV111.p1.1.1.json": 2116, "new": 93}, kept)

    def test_every_case_keeps_the_v112_field_set(self):
        expected_keys = set(self.v112["cases"][0]["expected"])
        plan_keys = set(self.v112["cases"][0]["expected"]["afterScorePlan"])
        for c in self.cases:
            self.assertEqual(golden.INPUT_KEYS, set(c["input"]), c["id"])
            self.assertEqual(expected_keys, set(c["expected"]), c["id"])
            self.assertEqual(plan_keys, set(c["expected"]["afterScorePlan"]), c["id"])
            self.assertFalse({x["definitionId"] for x in c["input"]["controllers"]} & {"C78", "C79"}, c["id"])
            if c["source"] != "new":
                self.assertEqual({"file", "id", "v112Source", "origin", "v112Tags", "rewrites", "notes"}, set(c["derivedFrom"]), c["id"])
            if c["handChecked"]:
                self.assertIn("handChecks", c)
        for name, entries in self.functions.items():
            for e in entries:
                self.assertEqual(golden.FUNCTION_INPUT_KEYS[name], set(e["input"]), e["id"])

    def test_new_cases_functions_and_shelf_do_not_read_any_file(self):
        with patch.object(golden, "load", side_effect=AssertionError("file read while building new cases")):
            cases, _ = golden.build_new_cases(self.cfg)
            functions = golden.build_functions(self.cfg)
            unlock = golden.build_unlock()
            shelf = golden.build_shelf(self.cfg)
        self.assertEqual([c for c in self.cases if c["source"] == "new"], cases)
        self.assertEqual(self.functions, functions)
        self.assertEqual(self.unlock, unlock)
        self.assertEqual(self.shelf, shelf)

    # ---- coverage ----

    def test_coverage_of_v113_changes_section_11_and_functions(self):
        table, problems = golden.coverage(self.cfg, self.built)
        self.assertEqual([], problems)
        self.assertEqual(golden.SCORING, set(table["cards"]))
        self.assertTrue({"C157", "C158", "C142"} <= set(table["cards"]))
        tags = {t for c in self.cases for t in c.get("tags", [])}
        for card in golden.V113_EFFECTS:
            for kind in golden.V113_INTERACTIONS:
                self.assertIn(f"{card}:{kind}", tags)
        for tag in golden.SPEC11_SCORING_TAGS:
            self.assertIn(tag, tags)
        for kind, wanted in golden.REQUIRED_FUNCTION_TAGS.items():
            have = {t for e in self.functions[kind] for t in e["tags"]}
            self.assertEqual(set(), set(wanted) - have, kind)
        # The p1.1.2 coverage items are still carried (except the one whose only input held C78).
        old_tags = {t for c in self.cases for t in golden.v112_tags_of(c)}
        self.assertEqual(set(), set(golden.V112_SPEC9_TAGS) - old_tags)
        self.assertEqual(("缴械:C78少算",), golden.V112_LOST_TAGS)
        # "effect" cases really change the score when the card is disabled, "none" cases really do not.
        for c in self.cases:
            for card in golden.V113_EFFECTS:
                if f"{card}:effect" in c.get("tags", []):
                    self.assertNotEqual(c["expected"]["score"], golden.score(golden.without_card(c["input"], card), self.cfg)[0]["score"], c["id"])
                if f"{card}:none" in c.get("tags", []):
                    self.assertEqual(c["expected"]["score"], golden.score(golden.without_card(c["input"], card), self.cfg)[0]["score"], c["id"])

    def test_coverage_check_notices_a_missing_case(self):
        built = dict(self.built, cases=[dict(c, tags=[t for t in c.get("tags", []) if t != "C158:none"]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("C158: no none case", problems)
        built = dict(self.built, cases=[dict(c, tags=[t for t in c.get("tags", []) if t != "一条龙:6连"]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("RULES_DELTA v113 §11 / §2 / §6 item without a scoring case: 一条龙:6连", problems)
        built = dict(self.built, functions=dict(self.functions, handCapacity=[e for e in self.functions["handCapacity"] if "上限8" not in e["tags"]]))
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("handCapacity: no vector for 上限8", problems)
        built = dict(self.built, cases=[dict(c, tags=[t for t in c.get("tags", []) if t != "C69:two_hit"]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("C69:two_hit: no case", problems)
        # A tag on a case that does not show it: the disabled case (red group 3) is not a miss, the miss case is not a hit.
        retag = {"C69:disabled": "C69:miss", "C69:miss": "C69:hit"}
        built = dict(self.built, cases=[dict(c, tags=[retag.get(t, t) for t in c.get("tags", [])]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        disabled_id = next(c["id"] for c in self.cases if "C69:disabled" in c.get("tags", []))
        miss_id = next(c["id"] for c in self.cases if "C69:miss" in c.get("tags", []))
        self.assertIn(f"C69:miss: {disabled_id} does not show what the tag says", problems)
        self.assertIn(f"C69:hit: {miss_id} does not show what the tag says", problems)
        self.assertIn("C69:disabled: no case", problems)
        built = dict(self.built, shelf=self.shelf[:7])
        _, problems = golden.coverage(self.cfg, built)
        self.assertTrue(any(p.startswith("shelf vectors") for p in problems))
        stripped = [dict(c, derivedFrom=dict(c["derivedFrom"], v112Tags=[t for t in c["derivedFrom"]["v112Tags"] if t != "乾坤颠倒:遥控骰子"]))
                    if c["source"] != "new" else c for c in self.cases]
        _, problems = golden.coverage(self.cfg, dict(self.built, cases=stripped))
        self.assertIn("p1.1.2 coverage item no longer carried: 乾坤颠倒:遥控骰子", problems)

    def test_hand_checks_fail_when_the_rules_are_wrong(self):
        def broken(edit):
            cfg = copy.deepcopy(self.cfg)
            edit({c["id"]: c["parameters"] for c in cfg["controllers"]})
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(cfg)

        broken(lambda p: p["C64"].update(retriggers=1))                                  # p1.1.2 一马当先
        broken(lambda p: p["C69"].update(retriggers=1, minRedGroup=0))                   # p1.1.2 红色共鸣
        broken(lambda p: p["C103"].update(scoreMultiplier100=200, strictScoreMultiplier100=300))
        broken(lambda p: p["C157"].update(maxScoreMultiplier100=700))                    # no cap at x5
        broken(lambda p: p["C158"].update(echoMultiplier100=120))                        # the proposal's x1.2
        broken(lambda p: p["C151"].update(multiplierPerEmptyOrdinarySlot100=100))         # additive part only
        broken(lambda p: p["C47"].update(multiplierPerController100=100))
        broken(lambda p: p["C142"].update(retriggers=0))
        with patch.object(golden, "halve_factor", lambda f: Fraction(f) / 2 if Fraction(f) > 1 else Fraction(f)):
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)
        core = golden.capacity_core
        with patch.object(golden, "capacity_core", lambda cfg, sources, fx, amount: core(cfg, sources, set(), amount)):  # 窄门 ignored
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)
        budgets = golden.stage_budgets

        def p112_capacity(cfg, controllers, bindings, modifier_id, hand_disabled, stage_disabled, debug=False):
            """The p1.1.2 rule: the capacity is fixed at stage start and ignores the per-hand list (v112 A03)."""
            rolls, chances, _ = budgets(cfg, controllers, bindings, modifier_id, hand_disabled, stage_disabled, debug)
            return rolls, chances, budgets(cfg, controllers, bindings, modifier_id, set(), stage_disabled, debug)[2]

        with patch.object(golden, "stage_budgets", p112_capacity):
            # Either a hand check notices it, or a §2 case (5 dice once 简化提交 is drawn) becomes an illegal snapshot.
            with self.assertRaisesRegex(ValueError, "hand-computed|illegal case: dice count / capacity"):
                golden.build_new_cases(self.cfg)
        with patch.object(golden, "special_die_pip_ranks", lambda cfg, dice: {"ranks": [6, 5, 4, 3, 2, 1], "counts": []}):
            with patch.dict(golden.FUNCTIONS, specialDiePipRanks=lambda cfg, i: golden.special_die_pip_ranks(cfg, i["permanentDice"])):
                with self.assertRaisesRegex(ValueError, "hand-computed"):
                    golden.build_functions(self.cfg)

    # ---- configuration contract (RULES_DELTA v113 §9) and illegal input ----

    def test_config_contract_is_enforced(self):
        golden.check_config(self.cfg)

        def broken(edit, why):
            cfg = copy.deepcopy(self.cfg)
            edit(cfg)
            with self.assertRaisesRegex(ValueError, why):
                golden.check_config(cfg)

        card = lambda cfg, i: next(c for c in cfg["controllers"] if c["id"] == i)  # noqa: E731
        broken(lambda c: c.update(configVersion="p1.1.2"), "stop and report")
        broken(lambda c: c.update(saveSchemaVersion=9), "saveSchemaVersion")
        broken(lambda c: c["removedControllerIds"].remove("C79"), "removedControllerIds")
        broken(lambda c: c.update(removedUpgradeIds=[]), "removedUpgradeIds")
        broken(lambda c: c["controllers"].remove(card(c, "C158")), "150")
        broken(lambda c: card(c, "C157").update(buyPrice=6), "C157 rare 6, rules text rare 7")
        broken(lambda c: card(c, "C124").update(rarity="uncommon", offerWeight=4), "C124")
        broken(lambda c: card(c, "C142")["parameters"].update(handMultAdd100=1000), "C142 parameters")
        broken(lambda c: card(c, "C65")["parameters"].update(requireFullCapacity=True), "C65.requireFullCapacity")
        broken(lambda c: card(c, "C69")["parameters"].update(minRedGroup=0), "C69.minRedGroup")
        broken(lambda c: card(c, "C100")["parameters"].update(growthEvent=15), "C100.growthEvent")
        broken(lambda c: c["shop"]["uniqueControllerIds"].remove("C47"), "uniqueControllerIds")
        broken(lambda c: next(k for k in c["lootKinds"] if k["id"] == "L5").update(picks=1), "lootKinds")
        broken(lambda c: next(h for h in c["handDefinitions"] if h["id"] == "seven_kind").update(requirePermanentDice=6), "seven_kind")
        broken(lambda c: card(c, "C05").update(offerWeight=2), "offerWeight")
        broken(lambda c: c["enchantRules"].update(shopChanceByCyclePercent=[10, 20, 30, 45, 55, 60, 65, 65]), "shopChanceByCyclePercent")

    def test_retired_cards_are_illegal_input(self):
        base = copy.deepcopy(self.case("§6.1 宁缺毋滥 5 颗永久骰")["input"])
        for retired in ("C78", "C79"):
            inp = copy.deepcopy(base)
            inp["controllers"][0]["definitionId"] = retired
            with self.assertRaisesRegex(ValueError, "retired controller"):
                golden.score(inp, self.cfg)
            with self.assertRaisesRegex(ValueError, "retired controller"):
                golden.validate("T", inp, self.cfg)
            with self.assertRaisesRegex(ValueError, "retired controller"):
                golden.altar_growth(self.cfg, retired, "none")
            with self.assertRaisesRegex(ValueError, "retired controller"):
                golden.hand_capacity(self.cfg, [{"instanceId": "a", "definitionId": retired, "alive": True}], {}, [], [], "", 0, False)
        with self.assertRaisesRegex(ValueError, "not an upgradable hand"):
            golden.hand_upgrade_legal(self.cfg, "scatter", 0, 5)

    def test_carried_inputs_that_a_formal_game_cannot_produce_carry_notes(self):
        notes = {c["id"]: c["derivedFrom"]["notes"] for c in self.cases if c["source"] != "new"}
        # p1.1.2 Y080 froze the stage capacity 4 while 缴械 had drawn 简化提交; p1.1.3 §2 gives that hand 5 slots.
        self.assertTrue(any("本手的格数 5" in n for n in notes["V112-Y080"]))
        # Two copies of a unique card exist only in debug runs (v111 §9.3), e.g. the p1.1.2 "凡人 同名两张蓝色疯狂" case.
        twin = [c for c in self.cases if c["source"] != "new" and "原说明：凡人 同名两张蓝色疯狂" in c["description"]]
        self.assertEqual(1, len(twin))
        self.assertTrue(any("同名唯一卡 C02" in n for n in notes[twin[0]["id"]]))
        self.assertFalse(golden.validate("T", copy.deepcopy(self.case("调试 同名两张宁缺毋滥")["input"]), self.cfg))
        inp = copy.deepcopy(self.case("调试 同名两张宁缺毋滥")["input"])
        inp["debug"] = False
        with self.assertRaisesRegex(ValueError, "同名唯一卡 C157"):
            golden.validate("T", inp, self.cfg)

    # ---- RULES_DELTA v113 §2: the per-hand capacity ----

    def test_section_2_example(self):
        # 卡列：大量提交、四平八稳；缴械。第一手抽到大量提交：本手 5 格。第二手抽到四平八稳：7 格。
        cards = [{"instanceId": "A", "definitionId": "C22", "alive": True}, {"instanceId": "B", "definitionId": "C31", "alive": True}]
        first = golden.hand_capacity(self.cfg, cards, {}, [], ["A"], "B25", 0, False)
        second = golden.hand_capacity(self.cfg, cards, {}, [], ["B"], "B25", 0, False)
        self.assertEqual((5, 7), (first["capacity"], second["capacity"]))
        self.assertEqual([5, 7], [e["expected"]["capacity"] for e in self.functions["handCapacity"] if "§2例" in e["tags"]])
        self.assertEqual([5, 7], [c["input"]["capacity"] for c in self.cases if "§2例" in c.get("tags", [])])
        # 增加提交 +1, 简化提交 -1, a mimic copying them, 窄门, expansion items, the cap of 8 and the floor of 1.
        cap = lambda name: self.vector("handCapacity", name)["expected"]["capacity"]  # noqa: E731
        self.assertEqual(5, cap("缴械抽中增加提交"))
        self.assertEqual(5, cap("缴械抽中简化提交"))
        self.assertEqual(6, cap("缴械抽中复制增加提交的百变模仿"))
        self.assertEqual(5, cap("缴械抽中被复制的增加提交"))
        self.assertEqual(4, cap("缴械抽中复制简化提交的百变模仿"))
        self.assertEqual(6, cap("扩容符 1 次后缴械抽中大量提交"))
        self.assertEqual(5, cap("窄门与增加提交"))
        self.assertEqual({"beforeItems": 8, "capacity": 8}, self.vector("handCapacity", "百变模仿复制大量提交")["expected"])
        self.assertEqual({"beforeItems": 1, "capacity": 3}, self.vector("handCapacity", "调试局：五张简化提交与窄门")["expected"])
        # The frozen capacity is the one 有也不交 and 66大顺 read: 4 dice in 5 slots -> +15; 5 dice filling 5 slots with a 6 -> +24.
        self.expect("缴械抽中大量提交：本手 5 格", score="60", baseTotal="30")
        self.assertEqual(5, self.case("缴械抽中大量提交：本手 5 格")["input"]["capacity"])
        self.expect("缴械抽中大量提交时交满 5 格", pipContributions=[3, 3, 5, 4, 30], score="90")
        self.expect("缴械抽中简化提交：本手 5 格", multiplierFactors=[], score="102")
        self.assertEqual(5, self.case("缴械抽中简化提交：本手 5 格")["input"]["capacity"])

    def test_a07_capacity_stops_at_8_in_every_run(self):
        # A07: Capacity (base 5 +/- capacity cards, mimics, 窄门, at least 1) stops at the ordinary 8 in debug runs too; the outer
        # min(run cap, Capacity + itemCapacityBonus) uses the run's cap, so in a debug run only 扩容符 goes past 8.
        by_id = {e["id"]: e for e in self.functions["handCapacity"]}
        self.assertEqual({"beforeItems": 8, "capacity": 8}, by_id["HC-16"]["expected"])     # 百变模仿复制大量提交 5+2+2=9
        self.assertEqual({"beforeItems": 8, "capacity": 11}, by_id["HC-33"]["expected"])    # debug: 4 x 大量提交 13 -> 8, + 3 items
        self.assertFalse(by_id["HC-16"]["input"]["debug"])
        self.assertTrue(by_id["HC-33"]["input"]["debug"])
        self.assertEqual(3, by_id["HC-33"]["input"]["itemCapacityBonus"])

        def hc(cards, items=0, debug=False, mod=""):
            controllers = [{"instanceId": f"c{k}", "definitionId": d, "alive": True} for k, d in enumerate(cards.split())]
            bindings = {c["instanceId"]: (controllers[k + 1]["instanceId"] if k + 1 < len(controllers) else None)
                        for k, c in enumerate(controllers) if c["definitionId"] == "C41"}
            got = golden.hand_capacity(self.cfg, controllers, bindings, [], [], mod, items, debug)
            return got["beforeItems"], got["capacity"]

        self.assertEqual((8, 8), hc("C22 C22 C22 C22", debug=True))           # 13 -> 8, no item: a debug run stays at 8
        self.assertEqual((8, 11), hc("C22 C22 C22 C22", items=3, debug=True))
        self.assertEqual((7, 10), hc("C22", items=3, debug=True))             # the debug outer cap lets items pass 8
        self.assertEqual((7, 8), hc("C22", items=3))                          # the ordinary outer cap does not
        self.assertEqual((8, 8), hc("C41 C22", items=2))
        self.assertEqual((8, 8), hc("C41 C22", mod="B10"))                    # W4-19: 5 - 1 + 2 + 2 = 8, 窄门 summed before the clamp
        self.assertTrue(all(1 <= e["expected"]["beforeItems"] <= 8 for e in self.functions["handCapacity"]))
        # The hand-checked capacityBeforeItems of the scoring cases follow the same definition (at most 8).
        checked = [c for c in self.cases if c.get("handChecks", {}).get("capacityBeforeItems") is not None]
        self.assertTrue(checked)
        self.assertTrue(all(1 <= c["handChecks"]["capacityBeforeItems"] <= 8 for c in checked))
        self.assertEqual([8, 8], [c["handChecks"]["capacityBeforeItems"] for c in checked if "按手容量:上限8" in c["tags"]])
        # The reading A07 replaced (Capacity not clamped) is caught by the hand-written vectors.
        def unclamped(cfg, sources, fx, amount):
            par = {c["id"]: c["parameters"] for c in cfg["controllers"]}
            delta = sum(par[s["ability"]]["capacityDelta"] for s in sources if s["ability"] in golden.CAPACITY_CARDS)
            return max(1, cfg["initialSubmitCapacity"] + delta + (amount if "CapacityDelta" in fx else 0))

        with patch.object(golden, "capacity_core", unclamped):
            with self.assertRaisesRegex(ValueError, "HC-16 .*hand-computed beforeItems=8"):
                golden.build_functions(self.cfg)

    # ---- RULES_DELTA v113 §3: upgrade legality ----

    def test_section_3_upgrade_legality(self):
        legal = lambda hid, level, perm: golden.hand_upgrade_legal(self.cfg, hid, level, perm)["legal"]  # noqa: E731
        for hid, need in (("seven_kind", 7), ("eight_kind", 8), ("four_pair", 8), ("six_kind", 6), ("three_pair", 6), ("two_trips", 6)):
            self.assertEqual((False, True, False), (legal(hid, 0, need - 1), legal(hid, 0, need), legal(hid, 12, 8)), hid)
        for hid in ("pair", "two_pair", "trips", "full_house", "quads", "five_kind", "straight"):
            self.assertEqual((True, False), (legal(hid, 11, 0), legal(hid, 12, 8)), hid)
        for cid in ("all_blue", "all_red"):
            self.assertEqual((True, False), (legal(cid, 11, 0), legal(cid, 12, 8)), cid)
        self.assertEqual(46, len(self.functions["handUpgradeLegal"]))

    # ---- RULES_DELTA v113 §6.1: 宁缺毋滥 and 回旋镖, with the worked example ----

    def test_section_6_1_c157_table(self):
        # "5 颗及以上 ×2、4 颗 ×3、3 颗 ×4、2 颗及以下 ×5"; temporary dice do not count.
        self.assertEqual([("C157", Fraction(2))], self.factors(self.expect("§6.1 宁缺毋滥 5 颗永久骰", score="68")))
        self.assertEqual([("C157", Fraction(3))], self.factors(self.expect("§6.1 宁缺毋滥 4 颗", score="90")))
        self.assertEqual([("C157", Fraction(4))], self.factors(self.expect("§6.1 宁缺毋滥 3 颗", score="110")))
        self.assertEqual([("C157", Fraction(5))], self.factors(self.expect("§6.1 宁缺毋滥 2 颗", score="75")))
        self.assertEqual([("C157", Fraction(5))], self.factors(self.expect("宁缺毋滥 1 颗", score="37")))
        self.assertEqual([("C157", Fraction(4))], self.factors(self.expect("宁缺毋滥 3 颗永久骰 + 2 颗临时骰", score="190")))
        self.assertEqual(3, self.case("宁缺毋滥 3 颗永久骰 + 2 颗临时骰")["input"]["permanentDiceCount"])
        self.assertEqual([("C157", Fraction(2))], self.factors(self.expect("宁缺毋滥 8 颗永久骰", score="68")))
        self.assertEqual([("C157", Fraction(5, 2))], self.factors(self.expect("凡人 宁缺毋滥 3 颗", score="68")))
        self.expect("缴械抽中宁缺毋滥", multiplierFactors=[], score="102")

    def test_section_6_1_c158_example(self):
        # 提交 6、6、3、2，好事成双让两颗 6 各再计 2 次，持有一张表里如一：n = 2 + 2 + 4 = 8，因子 1.1^8 ≈ ×2.14。
        e = self.expect("§6.1 例 回旋镖", pipRetriggers=[2, 2, 0, 0], pipSum="56", score="300")
        self.assertEqual([("C158", Fraction(11, 10) ** 8)], self.factors(e))
        self.assertEqual(2.14, round(float(Fraction(11, 10) ** 8), 2))
        self.assertEqual(300, golden.final_score(7 * 3 + 7 * 3 + 7 + 7, 200, 100, 25, Fraction(11, 10) ** 8)[0])
        # 若第一颗 6 被出头鸟封印：n = 2 + 3 = 5.
        e = self.expect("§6.1 例 续：第一颗 6 被出头鸟封印", sealedDice=[True, False, False, False], pipSum="35", score="140")
        self.assertEqual([("C158", Fraction(11, 10) ** 5)], self.factors(e))
        self.assertEqual(140, golden.final_score(0 + 7 * 3 + 7 + 7, 200, 100, 25, Fraction(11, 10) ** 5)[0])
        # n = 0: no factor, the card still triggers; a mimic is a second (11/10)^n; 凡人 halves the whole factor once.
        self.expect("回旋镖 n = 0：", multiplierFactors=[], triggeredSourceIds=["ctl_01"], score="34")
        self.expect("回旋镖 n = 0 也总是触发", enchantAdditiveCount=1, score="85")
        self.assertEqual([("C158", Fraction(121, 100))] * 2, self.factors(self.expect("回旋镖 百变模仿复制", score="87")))
        self.assertEqual([("C158", Fraction(221, 200))], self.factors(self.expect("凡人 回旋镖", score="66")))
        self.assertEqual([("C158", Fraction(11, 10) ** 4)], self.factors(self.expect("回旋镖 两张表里如一", pipContributions=[10, 12], score="40")))
        self.assertEqual([("C158", Fraction(11, 10) ** 6)], self.factors(self.expect("回旋镖 多张再计卡", pipRetriggers=[3, 1, 0, 0, 2], score="58")))
        # A sealed die's retriggers are not repeats (A03).
        self.assertEqual([("C158", Fraction(11, 10))], self.factors(self.expect("回旋镖 封印骰的再计不算", pipRetriggers=[2, 0, 1], score="6")))

    # ---- RULES_DELTA v113 §6.2 / §6.3 ----

    def test_section_6_2_new_mechanics(self):
        # 留白: +1.25 and x5/4 per empty slot; 控制欲: +0.6 and x21/20 per held card (a mimic is one card, disabled cards count).
        e = self.expect("留白 5 栏占 1、空 4", additiveTotal100=500, score="498")
        self.assertEqual([("C151", Fraction(5, 4) ** 4)], self.factors(e))
        self.assertEqual(498, golden.final_score(17, 200, 100, 500, Fraction(5, 4) ** 4)[0])
        self.expect("留白 5 栏全占", triggeredSourceIds=[], multiplierFactors=[], score="34")
        self.assertEqual([("C151", Fraction(881, 512))], self.factors(self.expect("凡人 留白", score="351")))
        e = self.expect("控制欲 只有自己", additiveTotal100=60, score="57")
        self.assertEqual([("C47", Fraction(21, 20))], self.factors(e))
        self.assertEqual([("C47", Fraction(21, 20) ** 7)], self.factors(self.expect("控制欲 7 件", score="248")))
        self.assertEqual([("C47", Fraction(21, 20) ** 3)], self.factors(self.expect("控制欲 缴械失效的卡也计入件数", score="304")))
        self.assertEqual([("C47", Fraction(21, 20) ** 2)] * 2, self.factors(self.expect("百变模仿复制控制欲", additiveTotal100=240, score="140")))
        # 一条龙: x3 and each die of the straight once more, the leftmost die per pip; no more hand-multiplier add.
        e = self.expect("一条龙 5 连", pipRetriggers=[1] * 5, handMultAdd100=0, totalHandMult100=1000, score="900")
        self.assertEqual([("C142", Fraction(3))], self.factors(e))
        self.expect("一条龙 6 连", pipRetriggers=[1] * 6, score="1260")
        self.expect("一条龙 简单顺子", pipRetriggers=[1, 1, 1, 1, 0], totalHandMult100=1200, score="1188")
        self.expect("一条龙 重复点数只取最左", pipRetriggers=[1, 1, 0, 1, 1], score="1152")
        self.expect("一条龙 没有顺子", triggeredSourceIds=[], score="34")
        self.assertEqual([("C142", Fraction(2))], self.factors(self.expect("凡人 一条龙", score="600")))
        # 祭坛: base price x 0.04 per sale the altar takes (percent units), enchantment premium ignored, the altar itself 0.
        growth = lambda card, enchant="none": golden.altar_growth(self.cfg, card, enchant)["growthDelta"]  # noqa: E731
        self.assertEqual((12, 16, 32, 24, 24, 12, 0), (growth("C10"), growth("C21"), growth("C41"), growth("C124"), growth("C142"),
                                                       growth("C10", "slotless"), growth("C100")))

    def test_section_6_3_number_changes(self):
        self.expect("一马当先 第一颗再计 2 次", pipRetriggers=[2, 0, 0, 0, 0], score="46")
        self.expect("压轴好戏 没占满", pipRetriggers=[0, 0, 0, 2], score="46")
        self.assertLess(len(self.case("压轴好戏 没占满")["input"]["dice"]), self.case("压轴好戏 没占满")["input"]["capacity"])
        self.expect("红色共鸣 红组 2 颗", triggeredSourceIds=[], pipRetriggers=[0, 0, 0], score="20")
        self.expect("红色共鸣 红组 3 颗", pipRetriggers=[2, 2, 2, 0, 0], score="352")
        self.expect("红色共鸣 红组 4 颗", pipRetriggers=[2, 2, 2, 2, 0], score="1200")
        self.expect("红色共鸣 场外红人", redCount=3, pipRetriggers=[2, 2, 0], score="104")
        self.expect("红色共鸣 锦上添红", redCount=3, pipRetriggers=[2, 2, 0], score="104")
        self.expect("褪红 红组倍率定为 1", redMult100=100, pipRetriggers=[2, 2, 2, 0, 0], score="176")
        self.assertEqual([("C103", Fraction(3))], self.factors(self.expect("精兵简政 4 颗永久骰", score="90")))
        self.assertEqual([("C103", Fraction(5))], self.factors(self.expect("精兵简政 3 颗永久骰", score="137")))
        self.expect("精兵简政 5 颗永久骰不触发", triggeredSourceIds=[], score="34")

    def test_c69_consumer_tags(self):
        # §6.3: from a red group of 3, each member retriggers 2 times per triggering source. One case per consumer tag,
        # hand-computed as B x H x R (no colour add, no factor): (tag, score, B, hand x100, red x100, triggered, disabled).
        want = {
            "C69:hit": ("376", 5 * 3 * 3 + 2, 400, 200, ["ctl_01"], []),                               # 5r 5r 5r 2b, trips
            "C69:two_hit": ("744", 6 * 5 * 3 + 1 + 2, 400, 200, ["ctl_01", "ctl_02"], []),              # 6r 6r 6r 1b 2b
            "C69:three_hit": ("1464", 2 * 7 * 4 + 5, 800, 300, ["ctl_01", "ctl_02", "ctl_03"], []),     # 2r x4 5b, quads
            "C69:mimic_hit": ("448", 3 * 5 * 3 + 5 + 6, 400, 200, ["ctl_01", "ctl_02"], []),            # C41 left of C69
            "C69:disabled": ("160", 4 * 3 + 2 + 6, 400, 200, [], ["ctl_01"]),                          # 缴械 drew the C69
            "C69:miss": ("69", 6 + 6 + 3 + 3 + 5, 300, 100, [], []),                                   # red group 2, two pair
            "C69:two_miss": ("38", 3 + 3 + 6 + 2 + 5, 200, 100, [], []),                               # red group 2, pair
        }
        self.assertEqual(set(golden.C69_CONSUMER_TAGS), set(want))
        for tag, (score, base, hand, red, fired, disabled) in want.items():
            found = [c for c in self.cases if tag in c.get("tags", [])]
            self.assertEqual(1, len(found), tag)
            c = found[0]
            self.assertEqual("new", c["source"], tag)
            self.assertTrue(c["id"] >= "Z096" and c["handChecked"], tag)
            self.assertFalse(c["input"]["debug"], tag)
            self.assertEqual(score, str(golden.final_score(base, hand, red, 0)[0]), tag)
            self.assertEqual((score, str(base), hand, red, fired), (c["expected"]["score"], c["expected"]["baseTotal"], c["expected"]["totalHandMult100"],
                                                                     c["expected"]["redMult100"], c["expected"]["triggeredSourceIds"]), tag)
            self.assertEqual(disabled, c["input"]["disabledControllerIds"], tag)
            reals = [x for x in c["input"]["controllers"] if x["definitionId"] == "C69"]
            self.assertEqual(golden.C69_CONSUMER_TAGS[tag][0], len(reals), tag)
            per_member = 2 * len(fired)
            self.assertEqual([per_member] * len(c["expected"]["redMemberIndices"]),
                             [c["expected"]["pipRetriggers"][i] for i in c["expected"]["redMemberIndices"]], tag)
        mimic = next(c for c in self.cases if "C69:mimic_hit" in c.get("tags", []))
        self.assertIsNone(mimic["input"]["bindings"])
        self.assertEqual(["C41", "C69"], [x["definitionId"] for x in mimic["input"]["controllers"]])
        self.assertEqual([], golden.c69_tag_problems(self.cfg, self.cases, self.built["infos"]))
        # The carried p1.1.2 inputs with two or more C69 sources all have a red group below 3: none of them triggers C69.
        for c, info in zip(self.cases, self.built["infos"]):
            if c["source"] != "new" and sum(1 for _, a in info["sources"] if a == "C69") >= 2:
                self.assertLess(c["expected"]["redCount"], 3, c["id"])
                self.assertFalse([e for e in info["triggered"] if info["kinds"][e] == "C69"], c["id"])

    # ---- RULES_DELTA v113 §7: the pip ranking of the special dice ----

    def test_section_7_pip_ranks(self):
        ranks = lambda *dice: golden.special_die_pip_ranks(self.cfg, [list(d) for d in dice])["ranks"]  # noqa: E731
        std = [1, 2, 3, 4, 5, 6]
        self.assertEqual([6, 5, 4, 3, 2, 1], ranks(*[std] * 5))
        self.assertEqual([1, 6, 5, 4, 3, 2], ranks(*[std] * 4, [1] * 6))
        self.assertEqual([3, 5], ranks([3] * 6, [3] * 6, [5] * 6))
        self.assertEqual([4, 2], ranks([2] * 6, [4] * 6))
        self.assertEqual([6], ranks())

    # ---- the shop shelf (v111 §9.1, W3B2 §5) ----

    def test_shelf_vectors(self):
        self.assertEqual(8, golden.check_shelf_procedure())
        got = {(e["input"]["cycle"], e["input"]["seed"]): e["expected"]["offers"] for e in self.shelf}
        self.assertEqual({
            (1, 1): "C39:none,C139:none,C81:none,C108:none",
            (1, 0): "C135:none,C52:none,C124:none,C151:slotless",
            (1, 20261030): "C137:none,C142:submit1,C127:roll1,C76:none",
            (1, 4294967295): "C126:none,C15:none,C13:none,C129:none",
            (3, 1): "C39:slotless,C111:slotless,C135:base10,C83:submit1",
            (3, 0): "C135:none,C137:none,C01:mult2,C114:slotless",
            (3, 20261030): "C137:mult2,C135:mult2,C129:none,C54:mult2",
            (3, 4294967295): "C126:none,C57:none,C156:base10,C35:none",
        }, got)
        prices = {c["id"]: c["buyPrice"] for c in self.cfg["controllers"]}
        for (cycle, _), offers in got.items():
            cards = [o.split(":") for o in offers.split(",")]
            self.assertEqual(4, len({c for c, _ in cards}))
            self.assertLessEqual(prices[cards[0][0]], 4)          # the cheap first offer
            if cycle <= 2:
                self.assertEqual("none", cards[0][1])              # no enchantment ticket for it in cycles 1-2
            self.assertFalse({c for c, _ in cards} & {"C78", "C79"})

    def test_b34_is_a_session_effect_and_scores_like_a_plain_stage(self):
        b34_cases = [c for c in self.cases if c["input"]["modifierId"] == "B34"]
        self.assertTrue(b34_cases)
        for c in b34_cases:
            plain = dict(copy.deepcopy(c["input"]), modifierId="")
            self.assertEqual(c["expected"], golden.score(plain, self.cfg)[0], c["id"])

    def test_keychain_vectors(self):
        # v111 §8 (unchanged in p1.1.3): 3 -> 2 -> 1 -> 0, then no source; the free unlock first; 徒手 blocks only the keychain.
        uses = lambda r: [(k["instanceId"], k["usesRemaining"]) for k in r["keychains"]]  # noqa: E731
        found = lambda start: [e for e in self.unlock if e["description"].startswith(start)][0]["expected"]["results"]  # noqa: E731
        r = found("钥匙串 3 → 2 → 1 → 0")
        self.assertEqual([[("I13_1", 2)], [("I13_1", 1)], [], []], [uses(x) for x in r])
        self.assertEqual((False, "no_source"), (r[3]["accepted"], r[3]["reason"]))
        r = found("有回心转意时先用")
        self.assertEqual(["C154", "I13"], [x["source"]["sourceId"] for x in r])
        r = found("徒手：")
        self.assertEqual((False, "no_items", [("I13_1", 3)]), (r[1]["accepted"], r[1]["reason"], uses(r[1])))


if __name__ == "__main__":
    unittest.main()
