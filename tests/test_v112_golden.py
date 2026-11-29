"""Guards for the independent p1.1.2 reference scorer, rule functions and golden vectors (tools/v112_golden.py).

The numbers asserted here are the worked examples of docs/specs/v112/RULES_DELTA.md section 4 (and the section 2
window example), written out by hand. Nothing in this file reads or runs the game's C# code.
"""
import copy
import json
import sys
import unittest
from fractions import Fraction
from unittest.mock import patch

sys.dont_write_bytecode = True
from tools import v112_golden as golden


class V112GoldenTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg = golden.load(golden.CONFIG)
        cls.built = golden.build_all(cls.cfg)
        cls.cases = cls.built["cases"]
        cls.by_id = {c["id"]: c for c in cls.cases}
        cls.functions = cls.built["functions"]
        cls.unlock = cls.built["unlock"]
        cls.v111 = golden.load(golden.SOURCE_VECTORS)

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

    def unlock_vector(self, start):
        found = [e for e in self.unlock if e["description"].startswith(start)]
        self.assertEqual(1, len(found), start)
        return found[0]

    # ---- files on disk, counts, structure ----

    def test_check_files_match_the_generator(self):
        text, provenance = golden.artifacts(self.cfg, self.built)
        self.assertEqual(text, golden.GOLDEN.read_bytes().decode("utf-8"))
        self.assertEqual(provenance, golden.EVIDENCE.read_bytes().decode("utf-8"))
        published = golden.load(golden.GOLDEN)
        self.assertEqual((golden.SCHEMA, "p1.1.2", len(self.cases)), (published["schema"], published["configVersion"], published["caseCount"]))
        self.assertEqual(self.cases, published["cases"])
        self.assertEqual(self.functions, published["functions"])
        self.assertEqual(self.unlock, published["unlock"])
        # The header carries the SHA-256 of the rules texts and of the configuration, the readings and the field notes.
        self.assertEqual({golden.rel(p): golden.digest(p) for p in golden.RULES + [golden.CONFIG]}, published["inputSha256"])
        self.assertEqual(golden.OPEN_READINGS, published["openReadings"])
        self.assertEqual(golden.OPEN_READINGS_DOC, published["openReadingsDoc"])
        self.assertTrue((golden.ROOT / golden.OPEN_READINGS_DOC).is_file())
        self.assertIn("fieldNotes", published)
        evidence = json.loads(provenance)
        self.assertFalse(evidence["derived_from_production_code"])
        self.assertEqual(len(self.cases), evidence["cases"])
        self.assertEqual(len(self.built["excluded"]), len(evidence["excluded_inputs"]))

    def test_case_count_floor_and_sources(self):
        by_source = {}
        for c in self.cases:
            by_source[c["source"]] = by_source.get(c["source"], 0) + 1
        self.assertGreaterEqual(len(self.cases), 2200)
        self.assertGreaterEqual(by_source["new"], 85)
        self.assertEqual(len(self.cases), len(self.by_id))
        # Every input of GoldenScoresV111.json is either carried unchanged or excluded because its modifier was retired.
        # The carried cases are labelled with the name of the file they were read from (golden.SOURCE_VECTORS; W4b moved
        # it to tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json).
        old = self.v111["cases"]
        retired = set(golden.RETIRED_MODIFIERS)
        self.assertEqual(len(old), self.built["seen"])
        self.assertEqual(len(old), by_source[golden.SOURCE_VECTORS.name] + len(self.built["excluded"]))
        self.assertEqual(sorted(c["id"] for c in old if c["input"]["modifierId"] in retired), sorted(e["id"] for e in self.built["excluded"]))
        self.assertEqual(32, len(self.built["excluded"]))
        self.assertTrue(all(e["modifierId"] in retired and "§3.5" in e["reason"] for e in self.built["excluded"]))
        carried = {c["derivedFrom"]["id"]: c for c in self.cases if c["source"] == golden.SOURCE_VECTORS.name}
        for o in old:
            if o["input"]["modifierId"] in retired:
                continue
            c = carried[o["id"]]
            self.assertEqual(o["input"], c["input"], o["id"])
            self.assertEqual(f"V111-{o['id']}", c["id"])
            self.assertEqual(o["source"], c["derivedFrom"]["v111Source"])
            self.assertEqual([], c["derivedFrom"]["rewrites"])
        # The v111 sub-sources stay recognisable: 160 + 257 + 416 + 455 + 573 + 264 = 2125.
        kept = {}
        for c in carried.values():
            kept[c["derivedFrom"]["v111Source"]] = kept.get(c["derivedFrom"]["v111Source"], 0) + 1
        self.assertEqual({"GoldenScores.p0.8.0.json": 160, "GoldenScoresV09.p0.9.0.json": 257, "GoldenScoresV10.p1.0.0.json": 416,
                          "GoldenScoresV11.p1.1.0.json": 455, "matrix": 573, "new": 264}, kept)

    def test_every_case_keeps_the_v111_field_set(self):
        expected_keys = set(self.v111["cases"][0]["expected"])
        plan_keys = set(self.v111["cases"][0]["expected"]["afterScorePlan"])
        for c in self.cases:
            self.assertEqual(golden.INPUT_KEYS, set(c["input"]), c["id"])
            self.assertEqual(expected_keys, set(c["expected"]), c["id"])
            self.assertEqual(plan_keys, set(c["expected"]["afterScorePlan"]), c["id"])
            self.assertNotIn(c["input"]["modifierId"], golden.RETIRED_MODIFIERS, c["id"])
            if c["source"] != "new":
                self.assertEqual({"file", "id", "v111Source", "origin", "rewrites", "notes"}, set(c["derivedFrom"]), c["id"])
            if c["handChecked"]:
                self.assertIn("handChecks", c)

    def test_new_cases_do_not_read_any_file(self):
        with patch.object(golden, "load", side_effect=AssertionError("file read while building new cases")):
            cases, _ = golden.build_new_cases(self.cfg)
            functions = golden.build_functions(self.cfg)
            unlock = golden.build_unlock()
        self.assertEqual([c for c in self.cases if c["source"] == "new"], cases)
        self.assertEqual(self.functions, functions)
        self.assertEqual(self.unlock, unlock)

    # ---- coverage ----

    def test_coverage_of_new_effects_section_9_functions_and_unlock(self):
        table, problems = golden.coverage(self.cfg, self.built)
        self.assertEqual([], problems)
        self.assertEqual(golden.SCORING, set(table["cards"]))
        for effect in golden.NEW_SCORING_EFFECTS:
            row = table["effects"][effect]
            self.assertGreaterEqual(row["changesScore"], 1, effect)
            for kind in golden.INTERACTIONS:
                self.assertTrue([c for c in self.cases if f"{effect}:{kind}" in c.get("tags", [])], f"{effect}:{kind}")
        for code in golden.SCORING_EFFECTS:
            self.assertGreaterEqual(table["effects"][code]["changesResult"], 1, code)
        tags = {t for c in self.cases for t in c.get("tags", [])}
        for tag in golden.SPEC9_SCORING_TAGS:
            self.assertIn(tag, tags)
        for kind, wanted in golden.REQUIRED_FUNCTION_TAGS.items():
            have = {t for e in self.functions[kind] for t in e["tags"]}
            self.assertEqual(set(), set(wanted) - have, kind)
        self.assertEqual(set(), set(golden.REQUIRED_UNLOCK_TAGS) - {t for e in self.unlock for t in e["tags"]})
        # The zero-effect cases really leave the score alone, the effective ones really change it.
        for effect in golden.NEW_SCORING_EFFECTS:
            for c in self.cases:
                if c["input"]["modifierId"] and f"{effect}:none" in c.get("tags", []):
                    without, _ = golden.score(c["input"], self.cfg, drop_effect=effect)
                    self.assertEqual(c["expected"]["score"], without["score"], c["id"])
                if f"{effect}:effect" in c.get("tags", []):
                    without, _ = golden.score(c["input"], self.cfg, drop_effect=effect)
                    self.assertNotEqual(c["expected"]["score"], without["score"], c["id"])

    def test_coverage_check_notices_a_missing_case(self):
        built = dict(self.built, cases=[dict(c, tags=[t for t in c.get("tags", []) if t != "PipFlip:none"]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("PipFlip: no none case", problems)
        built = dict(self.built, functions=dict(self.functions, rollToll=[e for e in self.functions["rollToll"] if "钱不够拒绝" not in e["tags"]]))
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("rollToll: no vector for 钱不够拒绝", problems)
        built = dict(self.built, functions=dict(self.functions, stageScoreAfter=[e for e in self.functions["stageScoreAfter"] if "大数" not in e["tags"]]))
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("stageScoreAfter: no vector for 大数", problems)
        built = dict(self.built, cases=[dict(c, tags=[t for t in c.get("tags", []) if t != "万籁俱寂:不占栏位照常"]) for c in self.cases])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("RULES_DELTA v112 §9 / §4 item without a scoring case: 万籁俱寂:不占栏位照常", problems)
        built = dict(self.built, unlock=[e for e in self.unlock if "跨关保留" not in e["tags"]])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("unlock: no vector for 跨关保留", problems)
        keep = [(c, i) for c, i in zip(self.cases, self.built["infos"]) if c["input"]["modifierId"] != "B40"]
        built = dict(self.built, cases=[c for c, _ in keep], infos=[i for _, i in keep])
        _, problems = golden.coverage(self.cfg, built)
        self.assertIn("modifier effect PipFlip: no case where it changes the result", problems)

    def test_hand_checks_fail_when_the_rules_are_wrong(self):
        with patch.object(golden, "halve_factor", lambda f: Fraction(f) / 2 if Fraction(f) > 1 else Fraction(f)):
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)
        with patch.object(golden, "halve_add", lambda a: (a + 1) // 2):
            with self.assertRaisesRegex(ValueError, "hand-computed"):
                golden.build_new_cases(self.cfg)
        # B37 (second version) scored with only one of its two effects: the seal ignored, or the silence ignored.
        for kept in (["EnchantSilence"], ["SealHighest"]):
            cfg = copy.deepcopy(self.cfg)
            next(m for m in cfg["bossModifiers"] if m["id"] == "B37")["effects"] = kept
            with self.assertRaisesRegex(ValueError, "Y091 万籁俱寂.*hand-computed score='252'"):
                golden.build_new_cases(cfg)
        with patch.object(golden, "roll_toll", lambda used, active, amount, wallet: {"toll": amount if active else 0, "rejected": False, "walletAfter": wallet}):
            with patch.dict(golden.FUNCTIONS, rollToll=lambda cfg, i: golden.roll_toll(i["rollsUsed"], i["active"], i["amount"], i["wallet"])):
                with self.assertRaisesRegex(ValueError, "hand-computed"):
                    golden.build_functions(self.cfg)
        # Comparing the decimal strings character by character, or taking the larger hand also when B34 is not effective.
        for wrong in (lambda before, hand, active: {"score": max(before, hand) if active else str(int(before) + int(hand))},
                      lambda before, hand, active: {"score": str(max(int(before), int(hand)))}):
            with patch.object(golden, "stage_score_after", wrong):
                with self.assertRaisesRegex(ValueError, "hand-computed"):
                    golden.build_functions(self.cfg)

    # ---- configuration contract (RULES_DELTA v112 §7.2) and legality ----

    def test_config_contract_is_enforced(self):
        golden.check_config(self.cfg)

        def broken(edit, why):
            cfg = copy.deepcopy(self.cfg)
            edit(cfg)
            with self.assertRaisesRegex(ValueError, why):
                golden.check_config(cfg)

        mod = lambda cfg, i: next(m for m in cfg["bossModifiers"] if m["id"] == i)  # noqa: E731
        broken(lambda c: c.update(configVersion="p1.1.1"), "stop and report")
        broken(lambda c: mod(c, "B25").update(effects=["DisableLeftmost"]), "retired effect codes")
        broken(lambda c: mod(c, "B28").update(maxCycle=6), "B28 window")
        broken(lambda c: mod(c, "B40").update(maxCycle=4), "B40 window")
        broken(lambda c: mod(c, "B29").update(tier=2), "B29 tier")
        broken(lambda c: mod(c, "B11").update(amount=150), "B11 amount")
        broken(lambda c: mod(c, "B40").update(hint=""), "B40 hint is empty")
        broken(lambda c: c["removedBossModifierIds"].remove("B23"), "removedBossModifierIds")
        broken(lambda c: c["bossModifiers"].append(dict(mod(c, "B02"), id="B01")), "boss modifier ids")
        broken(lambda c: next(s for s in c["stages"] if s["stageId"] == "STAGE_06").update(normalTarget="4002"), "STAGE_06 target 4002")
        broken(lambda c: mod(c, "B24").update(effects=["LevelsDown", "ZeroLevels"]), "both ZeroLevels and LevelsDown")
        broken(lambda c: mod(c, "B34").update(effects=["ShrinkingSubmissions"]), "effect codes outside the whitelist: \\['ShrinkingSubmissions'\\]")
        broken(lambda c: mod(c, "B37").update(effects=["EnchantSilence", "DisableRandomPerHand"], amount=1), "B37 effects")
        broken(lambda c: [m.update(minCycle=3, maxCycle=3, tier=2) for m in c["bossModifiers"] if m["id"] in ("B02", "B05", "B10", "B13", "B20", "B17")],
               "cycle 1 has fewer than 3 basic candidates")
        broken(lambda c: next(x for x in c["controllers"] if x["id"] == "C46")["parameters"].update(additiveBonus100=300), "C46.additiveBonus100")

    def test_retired_modifiers_are_illegal_input(self):
        base = copy.deepcopy(self.case("§4.1 例 出头鸟")["input"])
        for retired in golden.RETIRED_MODIFIERS:
            inp = dict(copy.deepcopy(base), modifierId=retired)
            with self.assertRaisesRegex(ValueError, "retired boss modifier"):
                golden.validate("T", inp, self.cfg)
            with self.assertRaisesRegex(ValueError, "retired boss modifier"):
                golden.score(inp, self.cfg)
        for edit, why in ((lambda i: i.update(modifierId="B41"), "unknown boss modifier"),
                          (lambda i: i.update(stageKind="normal"), "a modifier needs a boss stage"),
                          (lambda i: i["controllers"].append({"instanceId": "ctl_01", "definitionId": "C90", "enchantmentId": "none", "growth": 0,
                                                              "growthCatchup": 0, "turnoverUnits2": 3, "activeColor": "", "starPip": 0}), "removed controller")):
            inp = copy.deepcopy(base)
            edit(inp)
            with self.assertRaisesRegex(ValueError, why):
                golden.validate("T", inp, self.cfg)

    def test_per_hand_disable_lists_in_new_cases_follow_section_4_4(self):
        for c in self.cases:
            if c["source"] != "new":
                continue
            inp = c["input"]
            if "DisableRandomPerHand" in golden.effects_of(self.cfg, inp["modifierId"]):
                self.assertEqual(min(1, len(inp["controllers"])), len(inp["disabledControllerIds"]), c["id"])
            else:
                self.assertEqual([], inp["disabledControllerIds"], c["id"])
        # A per-hand list of two cards is not a formal p1.1.2 snapshot.
        inp = copy.deepcopy(self.case("§4.4 例 缴械")["input"])
        inp["disabledControllerIds"] = ["ctl_01", "ctl_02"]
        with self.assertRaisesRegex(ValueError, "只抽 1 件"):
            golden.validate("T", inp, self.cfg)
        self.assertTrue(golden.validate("T", inp, self.cfg, carried=True))

    def test_carried_inputs_that_a_formal_game_cannot_produce_carry_notes(self):
        notes = {c["id"]: c["derivedFrom"]["notes"] for c in self.cases if c["source"] != "new"}
        self.assertTrue(any("p1.1.2 正式局没有失效名单" in n for n in notes["V111-Q257"]))  # 凡人 with the old rare-card list
        # 万籁俱寂 with the old two-card list: the second version (2026-11-29) has no per-hand list at all.
        self.assertTrue(any("p1.1.2 正式局没有失效名单" in n for n in notes["V111-Q258"]))
        self.assertFalse(any("只抽 1 件" in n for n in notes["V111-Q258"]))
        self.assertTrue(any("只抽 1 件" in n for n in notes["V111-Q109"]))  # 缴械 with the old two-card list
        b32 = [c for c in self.cases if c["source"] != "new" and c["input"]["modifierId"] == "B32"]
        self.assertTrue(b32 and all(any("每手投掷次数 2" in n for n in c["derivedFrom"]["notes"]) for c in b32))
        synthetic = [c for c in self.cases if c["source"] != "new" and c["derivedFrom"]["v111Source"] == "GoldenScores.p0.8.0.json"]
        self.assertEqual(160, len(synthetic))
        self.assertTrue(all(any("合成快照" in n for n in c["derivedFrom"]["notes"]) for c in synthetic))

    # ---- RULES_DELTA v112 §2: the window draw ----

    def test_section_2_window_example(self):
        # Three of the five window-7 modifiers drawn (沉默、强弩之末、半吊子): d = 1 still gives only 厚墙、凡人,
        # d = 2 adds 打回原形、削级、缴械 (all 3-5 / 2-5): five candidates, 1/5 each.
        used = ["B02", "B09", "B06", "B12", "B30", "B19"]
        got = golden.window_candidates(self.cfg, 7, used)
        self.assertEqual({"candidates": ["B11", "B24", "B25", "B28", "B29"], "ticketCount": 5, "relaxDistance": 2, "allRemaining": False}, got)
        e = self.vector("windowCandidates", "§2 例 第 7 周期")["expected"]
        self.assertEqual(got, e)
        # The five modifiers whose window holds cycle 7 are the ones the example names, and nothing else reaches cycle 6.
        self.assertEqual(["B06", "B11", "B19", "B29", "B30"], golden.window_candidates(self.cfg, 7, [])["candidates"])
        self.assertEqual(golden.window_candidates(self.cfg, 7, [])["candidates"], golden.window_candidates(self.cfg, 6, [])["candidates"])
        windows = {m["id"]: (m["minCycle"], m["maxCycle"]) for m in self.cfg["bossModifiers"]}
        self.assertEqual(((1, 1), (3, 5), (2, 2)), (windows["B10"], windows["B28"], windows["B40"]))

    def test_window_candidate_vectors(self):
        sizes = {1: 8, 2: 15, 3: 14, 4: 11, 5: 8, 6: 5, 7: 5, 8: 9}
        for e in self.functions["windowCandidates"]:
            self.assertEqual(sorted(e["expected"]["candidates"]), e["expected"]["candidates"], e["id"])
            self.assertEqual(len(e["expected"]["candidates"]), e["expected"]["ticketCount"], e["id"])
            self.assertFalse(set(e["expected"]["candidates"]) & set(e["input"]["usedModifierIds"]), e["id"])
            for tag in e["tags"]:
                if tag.startswith("空列表c"):
                    self.assertEqual(sizes[int(tag[4:])], e["expected"]["ticketCount"], e["id"])
        finals = {m["id"] for m in self.cfg["bossModifiers"] if m["minCycle"] == 8}
        for e in self.functions["windowCandidates"]:
            if e["input"]["cycle"] == 8:
                self.assertEqual(sorted(finals - set(e["input"]["usedModifierIds"])), e["expected"]["candidates"], e["id"])
            else:
                self.assertFalse(set(e["expected"]["candidates"]) & finals, e["id"])
        self.assertEqual(2, self.vector("windowCandidates", "第 7 周期：窗口含 7 的 5 个都已抽走")["expected"]["relaxDistance"])
        every = self.vector("windowCandidates", "第 4 周期（构造）")["expected"]
        self.assertEqual((["B02", "B05"], None, True), (every["candidates"], every["relaxDistance"], every["allRemaining"]))
        o09 = self.vector("windowCandidates", "O09 贿赂第 8 周期首领")
        self.assertEqual(8, len(o09["input"]["usedModifierIds"]))
        self.assertNotIn("B35", o09["expected"]["candidates"])

    # ---- RULES_DELTA v112 §4: the worked examples, one by one ----

    def test_section_4_1_seal_highest_example(self):
        self.assertEqual(11, 0 + 3 + 6 + 2)
        self.expect("§4.1 例 出头鸟", sealedDice=[True, False, False, False], pipContributions=[0, 3, 6, 2], pipSum="11", score="27")
        self.assertEqual(27, golden.final_score(11, 200, 100, 25)[0])
        self.expect("出头鸟 并列在中间", sealedDice=[False, True, False, False])
        self.expect("出头鸟 与不要奇数", sealedDice=[True, False, False], pipContributions=[0, 6, 2])
        self.expect("出头鸟 封印黄金骰并再计", pipRetriggers=[1, 0, 0], additiveTotal100=75, score="21")
        self.expect("出头鸟 已被破咒符解除", sealedDice=[False, False, False, False], score="42")

    def test_b37_second_version_silences_enchantments_and_seals_the_highest_die(self):
        # RULES_DELTA v112 §3.3, §3.5 "万籁俱寂第二版" (user 2026-11-29): EnchantSilence + SealHighest, the rules of §4.1
        # and of B06 沉默. No per-hand list any more (§4.4 is B25 only).
        b37 = next(m for m in self.cfg["bossModifiers"] if m["id"] == "B37")
        self.assertEqual(["EnchantSilence", "SealHighest"], sorted(b37["effects"]))
        self.assertEqual((8, 8, 4), (b37["minCycle"], b37["maxCycle"], b37["tier"]))
        self.assertEqual((8, 8, 4, ["EnchantSilence", "SealHighest"], None), golden.SPEC_MODIFIERS["B37"])
        self.assertNotIn("Y084", self.by_id)  # the per-hand B37 case is retired and its number is not reused
        fresh = [c for c in self.cases if c["source"] == "new" and c["input"]["modifierId"] == "B37"]
        self.assertEqual(["Y091", "Y092", "Y093", "Y094", "Y095"], [c["id"] for c in fresh])
        for c in fresh:
            self.assertEqual([], c["input"]["disabledControllerIds"], c["id"])
            for effect in ("EnchantSilence", "SealHighest"):  # each of the two effects changes every one of these scores
                without, _ = golden.score(c["input"], self.cfg, drop_effect=effect)
                self.assertNotEqual(c["expected"]["score"], without["score"], f"{c['id']} {effect}")
        # 3, 3, 5, 4, 2: the 5 is sealed (12); 稳稳分数 +30 counts, its base enchantment (+15) and the score enchantment of
        # 稳稳乘数 (+1.5) do not: 42 x 2 x (1 + 2) = 252. Without the silence 57 x 2 x 4.5 = 513, without the seal 47 x 2 x 3 = 282.
        self.assertEqual((252, 513, 282), tuple(golden.final_score(b, 200, 100, a)[0] for b, a in ((42, 200), (57, 350), (47, 200))))
        self.expect("万籁俱寂 附魔静默与出头鸟同时生效", sealedDice=[False, False, True, False, False], pipSum="12", baseTotal="42",
                    enchantBaseAdd=0, enchantAdditiveCount=0, score="252")
        # 2, red 6, 3, blue 6: the left 6 (red) is sealed; 蓝色价值 gives +9 to each blue die: 11 + 0 + 12 + 15 = 38, x 2 x 3.
        # Sealing the right 6 instead would give 11 + 6 + 12 + 0 = 29 -> 174.
        self.assertEqual((228, 174), (golden.final_score(38, 200, 100, 200)[0], golden.final_score(29, 200, 100, 200)[0]))
        self.expect("万籁俱寂 并列取最左", sealedDice=[False, True, False, False], pipContributions=[11, 0, 12, 15], score="228")
        # A gold face on the sealed 6: contribution 0, the +0.5 still counts: 8 x 2 x (1 + 0.25 + 0.5 + 2) = 60.
        e = self.expect("万籁俱寂 封印黄金面骰", sealedDice=[True, False, False], pipContributions=[0, 4, 4], additiveTotal100=275, score="60")
        self.assertEqual([("gold", 0, 50)], [(x["kind"], x["dieIndex"], x["amount100"]) for x in e["additiveEntries"] if x["kind"] == "gold"])
        # Retriggers: the sealed left 6 keeps its count from 一马当先 and adds 0; the 1 is counted twice (小小回声): 11 x 2 x 1.25 = 27.5.
        self.assertEqual(27, golden.final_score(0 * 2 + 6 + 1 * 2 + 3, 200, 100, 25)[0])
        self.expect("万籁俱寂 再计", pipRetriggers=[1, 0, 1, 0], pipContributions=[0, 6, 1, 3], pipSum="11", score="27")
        # Slotless keeps working: 3 cards, one slotless -> 2 of 5 ordinary slots used, 留白 +1.25 x 3: 42 x 2 x (1 + 3.75 + 2) = 567
        # (with the slotless card counted as occupying a slot it would be 42 x 2 x 5.5 = 462).
        self.assertEqual((567, 462), (golden.final_score(42, 200, 100, 575)[0], golden.final_score(42, 200, 100, 450)[0]))
        e = self.expect("万籁俱寂 不占栏位附魔照常", additiveTotal100=575, enchantBaseAdd=0, score="567")
        self.assertEqual(5, self.case("万籁俱寂 不占栏位附魔照常")["input"]["ordinaryControllerSlots"])
        self.assertEqual([("C151", 375)], [(x["abilityId"], x["amount100"]) for x in e["additiveEntries"] if x["abilityId"] == "C151"])

    def test_section_4_2_toll_example(self):
        wallet, seen = 5, []
        for used in (0, 1, 2):
            r = golden.roll_toll(used, True, 2, wallet)
            seen.append((r["toll"], r["rejected"], r["walletAfter"]))
            wallet = r["walletAfter"]
        self.assertEqual([(0, False, 5), (2, False, 3), (2, False, 1)], seen)
        first = golden.roll_toll(0, True, 2, wallet)
        second = golden.roll_toll(1, True, 2, first["walletAfter"])
        self.assertEqual((0, False, 1), (first["toll"], first["rejected"], first["walletAfter"]))
        self.assertEqual((True, 1), (second["rejected"], second["walletAfter"]))
        self.assertEqual({"toll": 0, "rejected": False, "walletAfter": 0}, golden.roll_toll(2, False, 2, 0))
        chain = [e for e in self.functions["rollToll"] if "§4.2例" in e["tags"]]
        self.assertEqual([5, 3, 1, 1, 1], [e["expected"]["walletAfter"] for e in chain])
        self.assertEqual([5, 5, 3, 1, 1], [e["input"]["wallet"] for e in chain])

    def test_section_4_3_levels_down_example(self):
        self.assertEqual((2, 0), (golden.level_after(5, 3), golden.level_after(2, 3)))
        self.assertEqual(400 + 125 * 2, self.expect("§4.3 例 削级 三条", score="260")["totalHandMult100"])
        self.expect("§4.3 例 削级 一对", totalHandMult100=200, score="34")
        self.expect("削级 C43 上限仍按实际等级", totalHandMult100=875, upgradeRequested=1, upgradeApplied=0)
        self.expect("削级 改变同点得分组", chosenGroupId="pair", primaryHandId="full_house", totalHandMult100=875)

    def test_section_4_4_per_hand_disable_example(self):
        abc = [{"instanceId": i, "alive": True} for i in ("A", "B", "C")]
        self.assertEqual({"candidates": ["A", "B", "C"], "ticketCount": 3, "handDisabledIds": ["B"]}, golden.hand_disable_candidates(abc, [], True, 1))
        self.assertEqual(["B"], golden.hand_disable_candidates(abc, [], True, 1)["handDisabledIds"])  # the next hand may draw B again
        self.assertEqual({"candidates": [], "ticketCount": 0, "handDisabledIds": []}, golden.hand_disable_candidates([], [], True, None))
        self.expect("§4.4 例 缴械", triggeredSourceIds=["ctl_01", "ctl_03"], score="120")
        self.expect("§4.4 例 续：第二手重抽又抽到 B", triggeredSourceIds=["ctl_01", "ctl_03"], score="120")
        self.assertEqual(["ctl_02"], self.case("§4.4 例 缴械")["input"]["disabledControllerIds"])
        self.expect("缴械 已被破咒符解除", triggeredSourceIds=["ctl_01", "ctl_02", "ctl_03"], score="300")

    def test_section_4_5_multiplier_half_example(self):
        self.assertEqual(Fraction(2), golden.halve_factor(Fraction(3)))
        self.assertEqual(Fraction(7, 4), golden.halve_factor(Fraction(5, 2)))
        self.assertEqual(Fraction(13, 8), golden.halve_factor(Fraction(3, 2) ** 2))
        self.assertEqual(Fraction(1, 2), golden.halve_factor(Fraction(1, 2)))
        self.assertEqual(Fraction(1), golden.halve_factor(Fraction(1)))
        f = lambda e: [(x["numerator"], x["denominator"]) for x in e["multiplierFactors"]]  # noqa: E731
        self.assertEqual([("2", "1")], f(self.expect("§4.5 例 凡人 ×3", score="95")))
        self.assertEqual([("7", "4")], f(self.expect("§4.5 例 凡人 ×2.5", score="52")))
        self.assertEqual([("13", "8")], f(self.expect("§4.5 例 凡人 ×1.5", score="55")))
        self.assertEqual([("1", "2")], f(self.expect("§4.5 例 凡人 ×0.5", score="10")))
        self.expect("凡人 与灵光一闪", score="136")

    def test_section_4_6_best_hand_only_example(self):
        # Target 1,000, three hands 400, 900, 600: the stage score reads 400, 900, 900 and never reaches the target; summed
        # as usual it would be 1,900. With 1,000 as the second hand the stage score is 1,000 and the stage is cleared.
        after = lambda before, hand, active=True: golden.stage_score_after(before, hand, active)["score"]  # noqa: E731
        self.assertEqual("400", after("0", "400"))
        self.assertEqual("900", after("400", "900"))
        self.assertEqual("900", after("900", "600"))
        self.assertEqual(["400", "900", "900"], golden.stage_chain(["400", "900", "600"], True))
        self.assertEqual(["400", "1300", "1900"], golden.stage_chain(["400", "900", "600"], False))
        self.assertEqual(["400", "1000"], golden.stage_chain(["400", "1000"], True))
        # Equal, zero, a numeric (not character) comparison, and exact values beyond 64 bits.
        self.assertEqual(("900", "400", "0", "10"), (after("900", "900"), after("400", "0"), after("0", "0"), after("9", "10")))
        self.assertEqual(str(2 ** 63), after(str(2 ** 63 - 1), str(2 ** 63)))
        self.assertEqual(str(10 ** 20), after(str(10 ** 20 - 1), str(10 ** 20)))
        self.assertEqual(str(2 ** 64), after(str(2 ** 64 - 1), "1", False))
        # Lifted by the talisman or the scapegoat (before the first roll of the first hand): every hand is added.
        self.assertEqual("1300", after("400", "900", False))
        for bad in ("", "-1", "01", "1.0", " 1", "１", None, 1):
            with self.assertRaises(ValueError, msg=repr(bad)):
                golden.stage_score_after(bad, "1", True)
        chain = [e for e in self.functions["stageScoreAfter"] if "§4.6例" in e["tags"] and e["input"]["active"]]
        self.assertEqual(["400", "900", "900", "1000"], [e["expected"]["score"] for e in chain])
        self.assertEqual([("0", "400"), ("400", "900"), ("900", "600"), ("400", "1000")], [(e["input"]["before"], e["input"]["hand"]) for e in chain])
        for e in self.functions["stageScoreAfter"]:
            b, h, s = int(e["input"]["before"]), int(e["input"]["hand"]), int(e["expected"]["score"])
            self.assertEqual(max(b, h) if e["input"]["active"] else b + h, s, e["id"])
            self.assertEqual({"before", "hand", "active"}, set(e["input"]), e["id"])
            self.assertEqual({"score"}, set(e["expected"]), e["id"])
        self.assertTrue(any(int(e["input"]["before"]) >= 2 ** 63 or int(e["input"]["hand"]) >= 2 ** 63 for e in self.functions["stageScoreAfter"]))

    def test_b34_is_a_session_effect_and_scores_like_a_plain_stage(self):
        b34 = next(m for m in self.cfg["bossModifiers"] if m["id"] == "B34")
        self.assertEqual(["BestHandOnly"], b34["effects"])
        self.assertIn("BestHandOnly", golden.SESSION_EFFECTS)
        self.assertNotIn("BestHandOnly", golden.SCORING_EFFECTS)
        self.assertNotIn("ShrinkingSubmissions", golden.SESSION_EFFECTS + golden.SCORING_EFFECTS + golden.NEW_EFFECTS)
        self.assertNotIn("submissionDiceLimit", golden.FUNCTIONS)
        b34_cases = [c for c in self.cases if c["input"]["modifierId"] == "B34"]
        self.assertTrue(b34_cases)
        for c in b34_cases:
            plain = dict(copy.deepcopy(c["input"]), modifierId="")
            self.assertEqual(c["expected"], golden.score(plain, self.cfg)[0], c["id"])

    def test_section_4_7_base_add_half_example(self):
        self.assertEqual(45, (4 + golden.halve_add(15) + golden.halve_add(9)) * 3)
        self.assertEqual((10, 7), (golden.halve_add(20), golden.halve_add(15)))
        self.expect("§4.7 例 釜底抽薪", pipContributions=[45, 8], baseTotal="70", enchantBaseAdd=7, score="175")
        self.expect("釜底抽薪 整手四类加值", baseTotal="48", score="120")
        self.expect("釜底抽薪 再计重复减半后的贡献", pipContributions=[8, 3], pipSum="19")
        self.expect("釜底抽薪 未用投掷奖励不减半", baseTotal="38")
        # The two readings W4-02 and W4-03 are pinned by these cases.
        self.expect("釜底抽薪 同名两张少就是多", pipContributions=[15, 3], score="18")
        self.expect("釜底抽薪 同名两张有也不交", baseTotal="28", score="70")

    def test_section_4_8_pip_flip_example(self):
        self.assertEqual([6, 6, 1, 5], [golden.flip_pip(x) for x in (1, 1, 6, 2)])
        self.expect("§4.8 例 乾坤颠倒", pipContributions=[6, 6, 1, 5], primaryHandId="pair", triggeredSourceIds=[], score="36")
        self.expect("乾坤颠倒 留池骰也换算", controllerMultiplierNumerator="9", controllerMultiplierDenominator="4")
        self.expect("乾坤颠倒 表里如一读印刷的对面点数", pipContributions=[10])
        self.expect("乾坤颠倒 始终如一按六面印刷点数相同判断", pipContributions=[6])
        self.expect("乾坤颠倒 遥控骰子", pipContributions=[16])
        e = self.expect("乾坤颠倒 二三其德的改面计划")
        self.assertEqual([1, -2, -2, -2], [x["amount"] for x in e["afterScorePlan"]["faceChanges"]])

    def test_section_6_divisibility(self):
        for stage in self.cfg["stages"]:
            if stage["stageKind"] == "boss":
                target = int(stage["normalTarget"])
                self.assertEqual(0, target % 5, stage["stageId"])
                self.assertEqual(0, target % 4, stage["stageId"])
                self.assertEqual((0, 0), ((target * 160) % 100, (target * 160 // 100) % 2), stage["stageId"])
                self.assertEqual((0, 0), ((target * 250) % 100, (target * 250 // 100) % 2), stage["stageId"])

    # ---- the keychain model (legacy L6, v111 §8) ----

    def test_keychain_vectors(self):
        uses = lambda r: [(k["instanceId"], k["usesRemaining"]) for k in r["keychains"]]  # noqa: E731
        r = self.unlock_vector("钥匙串 3 → 2 → 1 → 0")["expected"]["results"]
        self.assertEqual([[("I13_1", 2)], [("I13_1", 1)], [], []], [uses(x) for x in r])
        self.assertEqual([False, False, True, False], [x["keychainLeftInventory"] for x in r])
        self.assertEqual((False, "no_source"), (r[3]["accepted"], r[3]["reason"]))
        r = self.unlock_vector("钥匙串跨手、跨关保留")["expected"]["results"]
        self.assertEqual([[("I13_1", 2)], [("I13_1", 2)], [("I13_1", 1)], [("I13_1", 1)], []], [uses(x) for x in r])
        r = self.unlock_vector("徒手：")["expected"]["results"]
        self.assertEqual(("C154", True), (r[0]["source"]["sourceId"], r[0]["accepted"]))
        self.assertEqual((False, "no_items", [("I13_1", 3)]), (r[1]["accepted"], r[1]["reason"], uses(r[1])))
        r = self.unlock_vector("有回心转意时先用")["expected"]["results"]
        self.assertEqual(["C154", "I13"], [x["source"]["sourceId"] for x in r])
        r = self.unlock_vector("两把钥匙串先用库存最早的")["expected"]["results"]
        self.assertEqual(["I13_1", "I13_2"], [x["source"]["instanceId"] for x in r])
        r = self.unlock_vector("§8 例 锁序")["expected"]["results"]
        self.assertEqual([["D003", "D004"], ["D004"], ["D002", "D005"], ["D002"]], [x["lockedDieIds"] for x in r])
        self.assertEqual(["C154", "I13", None, "C154"], [x["source"]["sourceId"] if x["source"] else None for x in r])
        self.assertEqual([], self.unlock_vector("撤回最后一颗")["expected"]["results"][0]["lockedDieIds"])
        r = self.unlock_vector("本手还没掷过")["expected"]["results"][0]
        self.assertEqual((False, "not_rolled", False, [("I13_1", 3)]), (r["accepted"], r["reason"], r["freeUnlockUsed"], uses(r)))
        # A rejected command changes nothing.
        for e in self.unlock:
            state = e["input"]["state"]
            locked, keys = state["lockedDieIds"], uses(state)
            for cmd, res in zip(e["input"]["commands"], e["expected"]["results"]):
                if cmd["op"] != "unlock":
                    locked, keys = cmd["lockedDieIds"], keys
                elif not res["accepted"]:
                    self.assertEqual((locked, keys), (res["lockedDieIds"], uses(res)), e["id"])
                    self.assertIsNone(res["source"], e["id"])
                locked, keys = res["lockedDieIds"], uses(res)


if __name__ == "__main__":
    unittest.main()
