"""V1.1.6 W5A: static checks of the balance simulator's p1.1.6 support (tools/balance_sim).

They do not run the simulator (that is `verify` / `run`, see tools/balance_sim/README.md). They pin the things a
configuration change would otherwise only reveal when the simulator stops: every diamond parameter key of the shipped
configuration is one the fast scorer says it knows, the simulator's stand-in for ConfigValidation.cs still offers what
the rules core takes from the real file, and the target-candidate script accepts the p1.1.6 configuration.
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
        self.assertEqual(cfg["configVersion"], "p1.1.6")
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
        for member in ("DiamondLootKindId", "DefaultDifficultyId", "StageNormalTarget", "StageRiskTarget", "ModifierEffects", "PrepareJsonForUnity", "Opposite", "ValidateFaces"):
            self.assertIn(member, real)
            self.assertIn(member, relaxed, member + " is missing from ConfigValidationRelaxed.cs")


class MakeTargetsTests(unittest.TestCase):
    def test_the_shipped_p116_configuration_is_a_valid_source(self):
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
        self.assertEqual(make_targets.ACCEPTED_VERSIONS, ("p1.1.5", "p1.1.6"))


if __name__ == "__main__":
    unittest.main()
