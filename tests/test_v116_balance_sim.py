"""V1.1.6 W5A, W5B: static checks of the balance simulator's p1.1.6 support (tools/balance_sim); p1.1.7 since V1.1.7.

They do not run the simulator (that is `verify` / `run`, see tools/balance_sim/README.md). They pin the things a
configuration change would otherwise only reveal when the simulator stops: every diamond parameter key of the shipped
configuration is one the fast scorer says it knows, the simulator's stand-in for ConfigValidation.cs still offers what
the rules core takes from the real file, and the target-candidate script accepts the p1.1.6 configuration.
W5B (starting sets, RULES_DELTA 9): the stand-in carries every member of the real file that compiled code uses (the M2
accessors were missing and the simulator stopped compiling), the simulator's own budgets read the run's starting set,
and calibrate.py names the set of a run.
V1.1.7 (docs/specs/v117/RULES_DELTA.md 2, 3, 8; R1_TEST_CHANGES.md T-111): the same budgets also take the run's trait, no
code of the simulator builds a six-sided face id by hand, and verify covers eight-sided dice and the six traits.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SIM = ROOT / "tools" / "balance_sim"
CONFIG = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"
sys.path.insert(0, str(SIM))
import make_targets  # noqa: E402


def config():
    return json.loads(CONFIG.read_text(encoding="utf-8-sig"))


def known_diamond_keys():
    text = (SIM / "Fast.cs").read_text(encoding="utf-8-sig")
    block = re.search(r"KnownDiamondKeys\s*=\s*new HashSet<string>\(StringComparer\.Ordinal\)\s*\{(.*?)\};", text, re.S)
    assert block, "Fast.cs no longer declares KnownDiamondKeys"
    return set(re.findall(r'"([A-Za-z0-9]+)"', block.group(1)))


class DiamondKeyTests(unittest.TestCase):
    def test_every_diamond_key_of_the_configuration_is_known_to_the_fast_scorer(self):
        cfg = config()
        self.assertEqual(cfg["configVersion"], "p1.2.0")  # v12 T-225
        used = {}
        for card in cfg["controllers"]:
            for key in (card.get("diamondParameters") or {}):
                used.setdefault(key, []).append(card["id"])
        unknown = {k: v for k, v in used.items() if k not in known_diamond_keys()}
        self.assertEqual(unknown, {}, "the simulator would stop on these diamond keys (Params in Fast.cs)")
        self.assertGreaterEqual(len(used), 80)

    def test_the_known_list_has_no_key_the_configuration_never_uses(self):
        cfg = config()
        used = {key for card in cfg["controllers"] for key in (card.get("diamondParameters") or {})}
        self.assertEqual(sorted(known_diamond_keys() - used), [], "a key left in KnownDiamondKeys that no card has")

    def test_cards_whose_diamond_scores_differently_are_listed_for_verify(self):
        # The verify mode forces these cards into its random rows (Program.V116Cards); a card whose diamond gains a
        # scoring effect the one-star card lacks must be among them.
        text = (SIM / "Program.cs").read_text(encoding="utf-8-sig")
        block = re.search(r"V116Cards\s*=\s*\{(.*?)\};", text, re.S)
        self.assertIsNotNone(block)
        forced = set(re.findall(r'"(C\d+)"', block.group(1)))
        cfg = config()
        new_effect_keys = {"oddPerDieAdd", "perDieAddAtCap", "additivePerPoolRed100", "oppositePipMultiplier", "redGroupBonus", "maxRequiredDice", "baseAddPerPoolDie", "additiveBonus100", "perDieAdd"}
        gained = set()
        for card in cfg["controllers"]:
            one, two = card["parameters"], card.get("diamondParameters") or {}
            for key in new_effect_keys & set(two):
                if not one.get(key):
                    gained.add(card["id"])
        self.assertTrue(gained, "expected cards whose diamond gains an effect")
        self.assertEqual(sorted(gained - forced), [])


class RelaxedValidationTests(unittest.TestCase):
    def test_the_stand_in_offers_what_the_rules_core_takes_from_the_real_file(self):
        relaxed = (SIM / "ConfigValidationRelaxed.cs").read_text(encoding="utf-8-sig")
        self.assertIn('public const string DiamondLootKindId = "L7";', relaxed)
        self.assertIn("ConfigJsonContract.WrapStartingSetDice(json)", relaxed)
        real = (ROOT / "DicePrototype" / "Assets" / "Game" / "Core" / "Rules" / "ConfigValidation.cs").read_text(encoding="utf-8-sig")
        # Public members of the real file that the stand-in must carry too (the core or the simulator calls them).
        for member in ("DiamondLootKindId", "DefaultDifficultyId", "StageNormalTarget", "StageRiskTarget", "ModifierEffects", "PrepareJsonForUnity", "ValidateFaces"):
            self.assertIn(member, real)
            self.assertIn(member, relaxed, member + " is missing from ConfigValidationRelaxed.cs")

    def test_every_member_of_the_real_file_that_compiled_code_uses_is_in_the_stand_in(self):
        # W5B: M2 added StartingSet / IsStartingSet / StartingColorLevel to ConfigValidation.cs and the session called them;
        # the simulator excludes that file, so it stopped compiling. Any member the compiled code names must be declared here.
        declared = re.compile(r"^\s*(?:public|internal)\s+(?:static\s+|const\s+|readonly\s+|override\s+)*[\w\[\]<>,.]+\s+(\w+)\s*(?:\(|=)", re.M)
        rules = ROOT / "DicePrototype" / "Assets" / "Game" / "Core"
        real = (rules / "Rules" / "ConfigValidation.cs").read_text(encoding="utf-8-sig")
        relaxed = (SIM / "ConfigValidationRelaxed.cs").read_text(encoding="utf-8-sig")
        compiled = [p for p in list((rules / "Rules").glob("*.cs")) + list((rules / "Session").glob("*.cs")) + list(SIM.glob("*.cs"))
                    if p.name not in ("ConfigValidation.cs", "ConfigValidationRelaxed.cs")]
        text = "\n".join(p.read_text(encoding="utf-8-sig") for p in compiled)
        members = set(declared.findall(real))
        self.assertGreaterEqual(len(members), 20)
        used = {m for m in members if re.search(r"\b" + m + r"\b", text)}
        self.assertEqual(sorted(used - set(declared.findall(relaxed))), [], "declare these in ConfigValidationRelaxed.cs (copied unchanged)")

    def test_the_starting_set_accessors_are_copied_unchanged(self):
        real = (ROOT / "DicePrototype" / "Assets" / "Game" / "Core" / "Rules" / "ConfigValidation.cs").read_text(encoding="utf-8-sig")
        relaxed = (SIM / "ConfigValidationRelaxed.cs").read_text(encoding="utf-8-sig")

        def member(text, name):
            match = re.search(r"public[^;{]*?\b" + name + r"\b[^;]*;", text, re.S)
            self.assertIsNotNone(match, name)
            return " ".join(match.group(0).split())

        for name in ("StandardSetId", "StartingSetIds", "StartingSet", "IsStartingSet", "StartingColorLevel"):
            self.assertEqual(member(relaxed, name), member(real, name), name)


class StartingSetTests(unittest.TestCase):
    """W5B (RULES_DELTA 9): where the simulator computes a budget itself, it reads the run's starting set."""

    @staticmethod
    def sources():
        return {p.name: p.read_text(encoding="utf-8-sig") for p in SIM.glob("*.cs") if p.name != "ConfigValidationRelaxed.cs"}

    def test_every_roll_budget_the_simulator_computes_passes_the_sets_rolls(self):
        calls = []
        for name, text in self.sources().items():
            for line in text.splitlines():
                for call in re.findall(r"ControllerRules\.RollBudget\((.*)", line):
                    calls.append((name, call))
        self.assertGreaterEqual(len(calls), 2)
        self.assertEqual([c for c in calls if "SetRollsDelta" not in c[1]], [], "RollBudget without the starting set's rolls (setRollsDelta)")

    def test_every_budget_and_source_list_of_a_state_passes_the_trait(self):
        # p1.1.7 (RULES_DELTA 3): the trait is an ability source, so a budget or a source list computed without it is wrong
        # for six of the seven sets. The trait is an optional last argument, so a forgotten one would compile.
        calls = []
        for name, text in self.sources().items():
            for line in text.splitlines():
                for m in re.finditer(r"ControllerRules\.(RollBudget|SubmissionBudget|Capacity|ResolveSources)\(", line):
                    depth, end = 1, m.end()
                    while depth and end < len(line):
                        depth += {"(": 1, ")": -1}.get(line[end], 0)
                        end += 1
                    calls.append((name, line[m.start():end]))
        self.assertGreaterEqual(len(calls), 12)
        # Combos.cs only builds six-sided hands without a trait (Fresh() starts the standard set).
        self.assertEqual([c for c in calls if "trait" not in c[1] and c[0] != "Combos.cs"], [])

    def test_no_face_id_is_put_together_for_six_sides_only(self):
        for name, text in self.sources().items():
            for line in text.splitlines():
                self.assertNotIn('"F0" +', line, f"{name}: use FDie.FaceId / FaceAt: {line.strip()}")
                if "maxPipValue" in line and name in ("Fast.cs", "Runner.cs"):
                    self.assertIn("StarRange", line, f"{name}: use cfg.MaxPip of the die: {line.strip()}")

    def test_verify_covers_eight_sided_dice_and_every_trait(self):
        program = self.sources()["Program.cs"]
        self.assertIn('kv.Key.StartsWith("v117 ", StringComparison.Ordinal)', program)
        for text in ('"v117 d8: a straight that ends at 8"', '"v117 d8: C12 turns a 7 into an 8"', '"v117 d8: PipFlip reads 9 minus the pip"',
                     '"v117 trait " + id + ": triggered"', '"v117 trait " + id + ": held, not triggered"', '"v117 trait: triggered while cards are disabled"'):
            self.assertIn(text, program)

    def test_a_run_reports_the_red_group_and_the_trait(self):
        # RULES_DELTA 8-b, 8-c.
        program, runner = self.sources()["Program.cs"], self.sources()["Runner.cs"]
        for name in ("redLedPct", "goldFacesMedian", "permanentDiceMedian", "traitGrowthMedian", "traitGrowthByStageMedian"):
            self.assertIn(name + " = ", program)
        self.assertIn("startingSet = sets, v117, logs", program)
        for field in ("public string trait", "finalTraitGrowth", "public long traitGrowth"):
            self.assertIn(field, runner)

    def test_the_configured_base_budgets_and_slots_are_read_only_where_the_rules_say(self):
        # totalRollsPerHand: only with the set's rolls added. initialControllerSlots / maxOrdinaryControllerSlots: the set's,
        # never the configuration's. initialDiceCount: C157 keeps reading the configured 5 (RULES_DELTA 9.1-f); verify uses it
        # to tell which sets have another dice count.
        # verify's coverage lines (they mention `s9.`, the set being compared) name the configured values to tell sets apart.
        allowed_dice = {("Fast.cs", "initialDice = c.initialDiceCount"), ("Program.cs", "s9.dice.Length != cfg.initialDiceCount")}
        for name, text in self.sources().items():
            for line in text.splitlines():
                if "totalRollsPerHand" in line:
                    self.assertRegex(line, r"SetRollsDelta|s9\.rollsPerHandDelta", f"{name}: {line.strip()}")
                if "s9." not in line:
                    self.assertNotRegex(line, r"cfg\.(initialControllerSlots|maxOrdinaryControllerSlots)\b", f"{name}: {line.strip()}")
                if "initialDiceCount" in line:
                    self.assertTrue(any(name == f and s in line for f, s in allowed_dice), f"{name}: a new read of initialDiceCount: {line.strip()}")

    def test_new_runs_name_the_starting_set(self):
        runner = self.sources()["Runner.cs"]
        self.assertRegex(runner, r"CommandKind\.NewRun, c => \{[^}]*c\.startingSetId = StartSet;")
        program = self.sources()["Program.cs"]
        self.assertIn('"--start-set"', program)
        self.assertIn("startSet = StartSet", program)

    def test_calibrate_names_the_set_of_a_run(self):
        import calibrate
        self.assertEqual(calibrate.set_of({"startSet": "elite"}), "elite")
        self.assertEqual(calibrate.set_of({"summary": {"startSet": "crowd"}}), "crowd")
        self.assertIsNone(calibrate.set_of({"summary": {}}))
        self.assertEqual(calibrate.tier_and_set({"difficulty": "D3", "startSet": "std"}), "D3")
        self.assertEqual(calibrate.tier_and_set({"difficulty": "D3", "startSet": "ladder"}), "D3 ladder")
        self.assertEqual(calibrate.tier_and_set({"difficulty": "D2"}), "D2")


class EndlessTests(unittest.TestCase):
    """W5C (RULES_DELTA 10, 11-d): the simulator reads the stages of a run through StageTable, never the configured table
    by index (endless stages lie past stage 24), and its endless mode has a group cap that is reported, not a silent cut."""

    @staticmethod
    def sources():
        return {p.name: p.read_text(encoding="utf-8-sig") for p in SIM.glob("*.cs") if p.name != "ConfigValidationRelaxed.cs"}

    def test_the_bot_and_the_fast_scorer_read_stages_through_the_stage_table(self):
        # Runner.cs and Fast.cs drive and value real runs, endless ones included: no read of cfg.stages, no cycle
        # computed by hand, and the configured targets only where B(0) of the endless formula is read (stage 24).
        for name in ("Runner.cs", "Fast.cs"):
            text = self.sources()[name]
            self.assertNotRegex(text, r"cfg\.stages\b", name)
            self.assertNotRegex(text, r"stageIndex\s*/\s*3", name)
            for line in text.splitlines():
                if re.search(r"\bcfg\.Stage(Normal|Risk)Target\(", line):
                    self.assertIn("IndependentEndlessTargets", line, f"{name}: {line.strip()}")

    def test_the_analysis_modes_that_still_read_the_table_are_the_known_ones(self):
        # Program.cs / Combos.cs read cfg.stages only in the analysis modes and the main-line summary (24 stages by design).
        allowed = {
            "Program.cs": ("stageReached", "var stage = cfg.stages[si]", "clearByStage = new double[cfg.stages.Length + 1]", "for (int k = 1; k <= cfg.stages.Length; k++)",
                           "kind = cfg.stages[k - 1].stageKind", "int blocks = (cfg.stages.Length + 3) / 4", "cfg.stages[Math.Max(1, l.reached) - 1].stageKind",
                           "int lastStage = cfg.stages.Length", "targets = Enumerable.Range(0, cfg.stages.Length)"),
            "Combos.cs": ("for (int i = 0; i < cfg.stages.Length; i++) if (r.stage >=", "Array.FindIndex(cfg.stages, x => x.stageId == parts[0])"),
        }
        for name, texts in allowed.items():
            for line in self.sources()[name].splitlines():
                if re.search(r"cfg\.stages\b", line):
                    self.assertTrue(any(t in line for t in texts), f"{name}: a new read of cfg.stages: {line.strip()}")

    def test_endless_mode_has_a_reported_group_cap(self):
        runner, program = self.sources()["Runner.cs"], self.sources()["Program.cs"]
        self.assertIn("public static bool Endless; public static int EndlessMaxGroups = 30;", runner)
        self.assertIn('"--endless-max-groups"', program)
        # the cap stops the run as an error (EndlessLog.capped) and the invocation exits 1
        self.assertRegex(runner, r"endlessLog\.endlessCapped = true")
        self.assertRegex(program, r"failures = errors \+ capped \+")
        self.assertIn("errors = seeds - ok.Length + endlessErrors", program)
        self.assertIn("EnterEndlessError()", runner)

    def test_the_endless_command_refuses_a_configuration_changed_outside_endless(self):
        program = self.sources()["Program.cs"]
        self.assertIn('case "endless": return EndlessFromStates(', program)
        self.assertIn('root.Remove("endless")', program)
        self.assertRegex(program, r"configShaWithoutEndless != ConfigShaWithoutEndless")

    def test_the_stand_in_checks_the_endless_block_as_the_real_file_does(self):
        real = (ROOT / "DicePrototype" / "Assets" / "Game" / "Core" / "Rules" / "ConfigValidation.cs").read_text(encoding="utf-8-sig")
        relaxed = (SIM / "ConfigValidationRelaxed.cs").read_text(encoding="utf-8-sig")

        def body(text):
            match = re.search(r"private void ValidateEndless\(\)\s*\{(.*?)\n\s*\}", text, re.S)
            self.assertIsNotNone(match)
            return " ".join(match.group(1).split())

        self.assertEqual(body(relaxed), body(real))
        self.assertIn("ValidateEndless();", relaxed)

    def test_verify_covers_two_to_five_enchantments(self):
        program = self.sources()["Program.cs"]
        self.assertIn("var enchRnd = new Random(9117);", program)
        self.assertIn('"v116 endless enchantments: " + k + " on a triggered scoring card"', program)
        self.assertIn("for (int k = 2; k <= 5; k++)", program)


class MakeTargetsTests(unittest.TestCase):
    def test_the_active_configuration_is_a_valid_source(self):
        cfg = config()
        tier = next(d for d in cfg["difficulties"] if d["id"] == "D3")
        same = make_targets.build("D3", [int(x) for x in tier["normalTargets"]], 1)
        self.assertEqual(same, cfg)

    def test_one_tier_changes_and_nothing_else(self):
        cfg = config()
        tier = next(d for d in cfg["difficulties"] if d["id"] == "D5")
        targets = [int(x) for x in tier["normalTargets"]]
        targets[-1] += 20   # the last stage is a boss: a multiple of 20 keeps every TargetPercent target even
        out = make_targets.build("D5", targets, 1)
        self.assertEqual(next(d for d in out["difficulties"] if d["id"] == "D5")["normalTargets"][-1], str(targets[-1]))
        out_rest = json.loads(json.dumps(out)); cfg_rest = json.loads(json.dumps(cfg))
        for c in (out_rest, cfg_rest):
            next(d for d in c["difficulties"] if d["id"] == "D5")["normalTargets"][-1] = "x"
        self.assertEqual(out_rest, cfg_rest)
        # the diamond parameters, the unique list and the loot kinds travel with the candidate
        self.assertEqual(len(out["shop"]["uniqueControllerIds"]), 29)
        self.assertEqual([k["id"] for k in out["lootKinds"]][-1], "L7")
        self.assertTrue(all("diamondParameters" in c for c in out["controllers"]))

    def test_an_older_version_than_p115_is_refused(self):
        self.assertEqual(make_targets.ACCEPTED_VERSIONS, ("p1.1.5", "p1.1.6", "p1.1.7", "p1.2.0"))  # v12 T-225


if __name__ == "__main__":
    unittest.main()
