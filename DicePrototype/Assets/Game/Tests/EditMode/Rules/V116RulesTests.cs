using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.6 work package M1A (docs/specs/v116/RULES_DELTA.md 2, 5, 6, 11, 12; DIAMOND_PARAMS.md): the configuration
    // contract of p1.1.6, the one place a source reads its parameters, the star a mimic reads, the growth readings, the
    // enchantment list of a card and the prices. Every scored hand of the diamond cards is compared with the independent
    // reference in V113GoldenTests (the D cases of GoldenScoresV116.json); the checks here are worked out from the rule
    // text and cover what a scored case does not show: refusals of the contract, and the helpers themselves.
    public sealed class V116RulesTests
    {
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        private static string Raw() => File.ReadAllText(DataPath("P0Config.json"));
        private static GameConfig Read(string json = null) => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json ?? Raw()));
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = Read(); cfg.Validate(); }

        private static void Rejects(Action<GameConfig> edit, string why)
        {
            var c = Read(); edit(c);
            var e = Assert.Throws<InvalidOperationException>(() => c.Validate(), why);
            Assert.That(e.Message, Does.Contain(why));
        }
        private static string Swap(string json, string old, string replacement)
        {
            int at = json.IndexOf(old, StringComparison.Ordinal); Assert.That(at, Is.GreaterThanOrEqualTo(0), "fixture text not found: " + old);
            return json.Substring(0, at) + replacement + json.Substring(at + old.Length);
        }
        private static ControllerInstance Card(string id, int serial, int star = 1, params string[] enchantments)
        {
            var card = new ControllerInstance { definitionId = id, instanceId = "c" + serial, acquiredSerial = serial, star = star }; card.SetEnchantments(enchantments);
            if (id == "C45") card.state.activeColor = "red"; return card;
        }

        // ---- RULES_DELTA 1, 12-a: the configuration of p1.1.6 ----

        [Test]
        public void V116_Config_IsP116WithSevenLootKindsTwentyNineUniqueCardsAndDiamondParametersOnEveryCard()
        {
            Assert.That(cfg.configVersion, Is.EqualTo("p1.2.0")); Assert.That(cfg.saveSchemaVersion, Is.EqualTo(14)); // T-103, T-201
            Assert.That(cfg.lootKinds.Select(k => k.id), Is.EqualTo(new[] { "L1", "L2", "L3", "L4", "L5", "L6", "L7" }));
            // 4-a: the six older kinds keep their weights (100 together); the diamond upgrade weighs 15 and takes one pick.
            Assert.That(cfg.lootKinds.Where(k => k.id != "L7").Sum(k => k.weight), Is.EqualTo(100)); Assert.That(cfg.Loot("L7").weight, Is.EqualTo(15)); Assert.That(cfg.Loot("L7").picks, Is.EqualTo(1));
            Assert.That(cfg.diamondLoot.kindId, Is.EqualTo("L7")); Assert.That(new[] { cfg.diamondLoot.firstCycle, cfg.diamondLoot.maxPerMainRun, cfg.diamondLoot.guaranteeFirstCycle, cfg.diamondLoot.guaranteeLastCycle }, Is.EqualTo(new[] { 3, 2, 4, 7 }));
            Assert.That(cfg.diamondRules.mergeCopies, Is.EqualTo(3)); Assert.That(cfg.diamondRules.priceMultiplier, Is.EqualTo(3));
            Assert.That(cfg.shop.uniqueControllerIds.Length, Is.EqualTo(29)); foreach (string id in new[] { "C74", "C82", "C86", "C149" }) Assert.That(cfg.shop.uniqueControllerIds, Does.Contain(id));
            Assert.That(cfg.controllers.Length, Is.EqualTo(153)); Assert.That(cfg.controllers.All(c => c.diamondParameters != null && c.ParametersFor(2) != null && ReferenceEquals(c.ParametersFor(1), c.parameters)), Is.True);
            // 6.1, 6.2: the two one-star changes of this version.
            Assert.That(cfg.Controller("C158").parameters.maxRepeatedScores, Is.EqualTo(20)); Assert.That(cfg.Controller("C158").parameters.echoMultiplier100, Is.EqualTo(112));
            Assert.That(cfg.Controller("C151").parameters.additivePerEmptyOrdinarySlot100, Is.EqualTo(150)); Assert.That(cfg.Controller("C151").parameters.multiplierPerEmptyOrdinarySlot100, Is.EqualTo(150));
            // T-104 (RULES_DELTA v117 4): seven starting sets; no set gives a card, a colour level or a roll any more.
            Assert.That(cfg.startingSets.Select(s => s.id), Is.EqualTo(new[] { "std", "red", "elite", "ladder", "pairs", "gold", "oct" }));
            Assert.That(cfg.startingSets.Select(s => s.dice.Length), Is.EqualTo(new[] { 5, 5, 3, 5, 5, 5, 5 })); Assert.That(cfg.startingSets.All(s => s.dice.All(d => d.faces.Length == (s.id == "oct" ? 8 : 6))), Is.True);
            Assert.That(cfg.startingSets[3].dice[0].faces.Select(f => f.pipValue), Is.EqualTo(new[] { 1, 1, 1, 6, 6, 6 })); Assert.That(cfg.startingSets.All(s => s.startControllerIds.Length == 0), Is.True); // T-210 (RULES_DELTA v12 4)
            Assert.That(cfg.startingSets[1].dice[0].faces.Select(f => f.colorId), Is.EqualTo(new[] { "red", "red", "blue", "red", "blue", "blue" }));
            Assert.That(cfg.startingSets.All(s => s.colorLevels.all_blue == 0 && s.colorLevels.all_red == 0 && s.rollsPerHandDelta == 0), Is.True);
            Assert.That(cfg.startingSets.Select(s => s.initialControllerSlots + "/" + s.maxOrdinaryControllerSlots), Is.EqualTo(new[] { "5/7", "3/5", "2/4", "3/5", "3/5", "2/5", "2/4" })); // T-210, T-235
            // g = 4, q = 1: W6 calibration of 2026-12-18 (TEST_CHANGES E-01; the CP0 initial value was 200 / 110).
            Assert.That(cfg.endless.growth100, Is.EqualTo(400)); Assert.That(cfg.endless.growthStep100, Is.EqualTo(100)); Assert.That(cfg.endless.excludedModifierIds, Is.EqualTo(new[] { "B31" }));
        }

        [Test]
        public void V116_Config_ADiamondReadsItsOwnKeysAndTheOneStarValueOfEveryOtherKey()
        {
            // 7-a. A class: four times; U class: the higher multiplier; a key that is not written reads the one-star value.
            Assert.That(cfg.Controller("C46").ParametersFor(2).additiveBonus100, Is.EqualTo(800)); Assert.That(cfg.Controller("C46").parameters.additiveBonus100, Is.EqualTo(200));
            var c103 = cfg.Controller("C103"); Assert.That(new[] { c103.ParametersFor(2).scoreMultiplier100, c103.ParametersFor(2).strictScoreMultiplier100, c103.ParametersFor(2).looseScoreMultiplier100 }, Is.EqualTo(new[] { 400, 700, 175 }));
            Assert.That(c103.ParametersFor(2).maxOwnedPermanentDice, Is.EqualTo(c103.parameters.maxOwnedPermanentDice), "a key the diamond does not write");
            Assert.That(cfg.Controller("C20").ParametersFor(2).retriggers, Is.EqualTo(4)); Assert.That(cfg.Controller("C20").ParametersFor(2).perDieAdd, Is.EqualTo(120));
            Assert.That(cfg.Controller("C20").ParametersFor(2).lastActualCapacitySlotPip, Is.EqualTo(cfg.Controller("C20").parameters.lastActualCapacitySlotPip));
            Assert.That(cfg.Controller("C53").ParametersFor(2).factorUnits2, Is.EqualTo(new[] { 2, 2, 2, 3, 4, 4, 6, 6, 8 })); Assert.That(cfg.Controller("C53").parameters.factorUnits2[0], Is.EqualTo(1), "the one-star table is untouched");
            Assert.That(cfg.Controller("C36").ParametersFor(2).allSubmittedDice, Is.True); Assert.That(cfg.Controller("C36").parameters.allSubmittedDice, Is.False);
            Assert.That(cfg.Controller("C07").ParametersFor(2).requiredDice, Is.EqualTo(cfg.Controller("C07").parameters.requiredDice), "a card whose diamond differs by rule only");
            // The star only matters at 2: anything else reads the one-star parameters.
            Assert.That(ReferenceEquals(cfg.Controller("C46").ParametersFor(0), cfg.Controller("C46").parameters), Is.True);
            Assert.That(ReferenceEquals(cfg.Controller("C46").ParametersFor(2), cfg.Controller("C46").ParametersFor(2)), Is.True, "the merged parameters are built once");
        }

        [Test]
        public void V116_Config_TheContractRefusesAMissingOrUnknownDiamondKeyAndAWrongStartingSetShape()
        {
            string raw = Raw(); Assert.DoesNotThrow(() => GameConfig.ValidateJson(raw));
            // C02 writes exactly one diamond key. Without it, with another card's key, or with an unknown key the file is refused.
            string c02 = "\"diamondParameters\": {\n        \"scoreMultiplier100\": 400\n      }";
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, c02, "\"diamondParameters\": {}")), "a missing diamond key");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, c02, "\"diamondParameters\": {\n        \"scoreMultiplier100\": 400,\n        \"retriggers\": 4\n      }")), "a key of another card");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, c02, "\"diamondParameters\": {\n        \"scoreMultiplier999\": 400\n      }")), "an unknown key");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, c02, "\"diamondParameters\": {\n        \"scoreMultiplier100\": \"400\"\n      }")), "a string for a number");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, c02, "\"diamondParametres\": {\n        \"scoreMultiplier100\": 400\n      }")), "no diamondParameters at all");
            // The new top-level blocks are part of the contract.
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, "\"firstCycle\": 3,", "")), "a missing schedule field");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, "\"mergeCopies\": 3,", "\"mergeCopies\": 3, \"extra\": 1,")), "an unknown field");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, "\"colorLevels\": {}", "\"colorLevels\": {\"all_green\": 1}")), "an unknown colour");
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(Swap(raw, "\"pipValue\": 1,\n            \"colorId\": \"red\"", "\"pipValue\": 1")), "a face without a colour");
            // A die of a starting set is a bare array of faces in the file and an object with `faces` after the preparation.
            Assert.That(raw, Does.Not.Contain("\"faces\":[{")); Assert.That(GameConfig.PrepareJsonForUnity(raw), Does.Contain("{\"faces\":["));
            Assert.That(Read().startingSets.Sum(s => s.dice.Length), Is.EqualTo(33)); // T-104
        }

        [Test]
        public void V116_Config_TheCheckRefusesEachBrokenP116Fact()
        {
            Rejects(c => c.configVersion = "p1.1.5", "Unsupported config/save version."); Rejects(c => c.saveSchemaVersion = 11, "Unsupported config/save version.");
            Rejects(c => c.configVersion = "p1.1.6", "Unsupported config/save version."); Rejects(c => c.saveSchemaVersion = 12, "Unsupported config/save version."); // T-103
            Rejects(c => c.configVersion = "p1.1.7", "Unsupported config/save version."); Rejects(c => c.saveSchemaVersion = 13, "Unsupported config/save version."); // T-201
            Rejects(c => c.shop.uniqueControllerIds = c.shop.uniqueControllerIds.Take(25).ToArray(), "Unique multiplier cards.");
            Rejects(c => c.lootKinds = c.lootKinds.Take(6).ToArray(), "Missing/wrong entry count.");
            Rejects(c => c.diamondLoot.firstCycle = 2, "Diamond loot schedule."); Rejects(c => c.diamondLoot.maxPerMainRun = 3, "Diamond loot schedule.");
            Rejects(c => c.diamondLoot.kindId = "L6", "Diamond loot kind."); Rejects(c => c.diamondRules.priceMultiplier = 4, "Diamond rules.");
            Rejects(c => c.Controller("C158").parameters.maxRepeatedScores = 0, "C158.");
            Rejects(c => c.Controller("C46").diamondParameters = null, "Missing diamondParameters: C46");
            Rejects(c => c.Controller("C46").diamondParameters.additiveBonus100 = 200, "C46 diamond additive bonus.");
            Rejects(c => c.Controller("C02").diamondParameters.scoreMultiplier100 = 300, "C02 diamond multiplier.");
            Rejects(c => c.Controller("C64").diamondParameters.retriggers = 3, "C64 diamond retriggers.");
            Rejects(c => c.Controller("C08").diamondParameters.growthReadingMultiplier100 = 300, "C08 diamond growth reading.");
            Rejects(c => c.Controller("C54").diamondParameters.growthExcessMultiplier100 = 200, "C54 diamond growth excess.");
            Rejects(c => c.Controller("C53").diamondParameters.factorUnits2 = new[] { 2, 2, 2 }, "C53 diamond table");
            Rejects(c => c.startingSets = c.startingSets.Take(5).ToArray(), "Missing/wrong entry count.");
            Rejects(c => c.startingSets[0].dice = c.startingSets[0].dice.Take(4).ToArray(), "The standard set must equal diceDefinition x initialDiceCount");
            Rejects(c => c.startingSets[1].dice[0].faces = c.startingSets[1].dice[0].faces.Take(5).ToArray(), "Starting set dice: red");
            Rejects(c => c.startingSets[1].dice[0].faces[0].pipValue = 7, "Starting set dice: red"); Rejects(c => c.startingSets[3].startControllerIds = new[] { "C999" }, "Starting set cards: ladder");
            Rejects(c => c.startingSets[5].maxOrdinaryControllerSlots = 8, "Starting set limits: gold"); // T-104
            Rejects(c => c.endless.growth100 = 100, "Endless numbers."); Rejects(c => c.endless.normalRatio100 = 80, "Endless numbers."); Rejects(c => c.endless.excludedModifierIds = new[] { "B99" }, "Endless modifier pool.");
        }

        // ---- RULES_DELTA 2.2-a, 2.5: the star a source reads ----

        [Test]
        public void V116_Sources_ACardReadsItsOwnStarAndAMimicChainReadsOneStarUnlessEveryMimicIsADiamond()
        {
            Func<ControllerInstance[], int[]> stars = row => ControllerRules.ResolveSources(row, null, null, null).Select(s => s.star).ToArray();
            Assert.That(stars(new[] { Card("C46", 1), Card("C46", 2, 2) }), Is.EqualTo(new[] { 1, 2 }));
            // 2.5-a: a one-star mimic copies the one-star ability, whatever the target is. 2.5-b: a diamond mimic copies the target's star.
            Assert.That(stars(new[] { Card("C41", 1), Card("C46", 2, 2) }), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(stars(new[] { Card("C41", 1, 2), Card("C46", 2, 2) }), Is.EqualTo(new[] { 2, 2 }));
            Assert.That(stars(new[] { Card("C41", 1, 2), Card("C46", 2) }), Is.EqualTo(new[] { 1, 1 }));
            // 2.5-c: one one-star mimic anywhere in the chain makes the chain read one star.
            Assert.That(stars(new[] { Card("C41", 1, 2), Card("C41", 2, 2), Card("C46", 3, 2) }), Is.EqualTo(new[] { 2, 2, 2 }));
            Assert.That(stars(new[] { Card("C41", 1, 2), Card("C41", 2), Card("C46", 3, 2) }), Is.EqualTo(new[] { 1, 1, 2 }));
            Assert.That(stars(new[] { Card("C41", 1), Card("C41", 2, 2), Card("C46", 3, 2) }), Is.EqualTo(new[] { 1, 2, 2 }));
            // A source without an ability (a mimic with nothing to its right, a disabled card) reads no star; 2.5-d: a mimic copies no enchantment.
            var row2 = new[] { Card("C46", 1, 2, "base10", "mult2"), Card("C41", 2, 2, "roll1") };
            var sources = ControllerRules.ResolveSources(row2, new[] { new MimicBinding { sourceInstanceId = "c2", targetInstanceId = "c1" } }, null, null);
            Assert.That(sources.Select(s => s.abilityId + ":" + s.star + ":" + string.Join("+", s.enchantmentIds)), Is.EqualTo(new[] { "C46:2:base10+mult2", "C46:2:roll1" }));
            Assert.That(ControllerRules.ResolveSources(row2, null, null, null).Select(s => (s.abilityId ?? "-") + ":" + s.star), Is.EqualTo(new[] { "C46:2", "-:0" }));
            Assert.That(ControllerRules.ResolveSources(row2, null, new[] { "c1" }, null).Select(s => (s.abilityId ?? "-") + ":" + s.star), Is.EqualTo(new[] { "-:0", "-:0" }));
            // The one place a source reads its parameters.
            Assert.That(ControllerRules.Parameters(cfg, sources[0]).additiveBonus100, Is.EqualTo(800));
            Assert.That(ControllerRules.Parameters(cfg, ControllerRules.ResolveSources(new[] { Card("C41", 1), Card("C46", 2, 2) }, null, null, null)[0]).additiveBonus100, Is.EqualTo(200));
        }

        // ---- RULES_DELTA 2.3, 2.4-a: growth readings ----

        [Test]
        public void V116_Growth_ADiamondReadsFourTimesTheOneStarValueAndAUniqueMultiplierOnePointFiveTimesItsExcess()
        {
            // 2.3-b example: C08 starts at +2.0; grown 0.6 -> one star +2.6, diamond +10.4. The state is the one-star one.
            var c08 = Card("C08", 1, 2); c08.state.growth = 60; var source = ControllerRules.ResolveSources(new[] { c08 }, null, null, null)[0];
            Assert.That(cfg.Controller("C08").parameters.growthStart, Is.EqualTo(200)); Assert.That(ControllerRules.GrowthValue(cfg, "C08", c08.state), Is.EqualTo(260));
            Assert.That(ControllerRules.GrowthReading(cfg, source), Is.EqualTo(1040));
            // 2.4-a: GrowthHalf halves the grown part first (61 -> 30), then the diamond reads four times: 4 x (200 + 30) = 920, not (1040 + ...) / 2.
            c08.state.growth = 61; source = ControllerRules.ResolveSources(new[] { c08 }, null, null, null)[0];
            Assert.That(ControllerRules.GrowthReading(cfg, source, true), Is.EqualTo(920)); Assert.That(ControllerRules.GrowthReading(cfg, source), Is.EqualTo(1044));
            c08.star = 1; Assert.That(ControllerRules.GrowthReading(cfg, ControllerRules.ResolveSources(new[] { c08 }, null, null, null)[0], true), Is.EqualTo(230));
            // 2.3-d example: a unique growth multiplier at g = 160 reads x1.9 = (3 x 160 - 100) / 200 as a diamond.
            var c54 = Card("C54", 1, 2); c54.state.growth = 160 - cfg.Controller("C54").parameters.growthStart;
            ControllerRules.GrowthMultiplier(cfg, ControllerRules.ResolveSources(new[] { c54 }, null, null, null)[0], false, out BigInteger n, out BigInteger d);
            Assert.That(n * 10 == d * 19, Is.True, n + "/" + d); Assert.That(n * 200 == d * (3 * 160 - 100), Is.True);
            c54.star = 1; ControllerRules.GrowthMultiplier(cfg, ControllerRules.ResolveSources(new[] { c54 }, null, null, null)[0], false, out n, out d); Assert.That(n * 100 == d * 160, Is.True);
            // An odd grown part under GrowthHalf: g = start + floor(grown / 2), exact afterwards (no second rounding).
            c54.star = 2; c54.state.growth = 15; long g = cfg.Controller("C54").parameters.growthStart + 7;
            ControllerRules.GrowthMultiplier(cfg, ControllerRules.ResolveSources(new[] { c54 }, null, null, null)[0], true, out n, out d); Assert.That(n * 200 == d * (3 * g - 100), Is.True);
        }

        // ---- RULES_DELTA 11-a, 11-b: the enchantment list ----

        [Test]
        public void V116_Enchantments_AreAnOrderedListThatCountsEachKindOncePerCard()
        {
            var plain = Card("C46", 1); Assert.That(plain.Enchantments(), Is.Empty); Assert.That(plain.enchantmentId, Is.EqualTo("none")); Assert.That(plain.HasEnchantment("none"), Is.False);
            var one = Card("C46", 2, 1, "roll1"); Assert.That(one.enchantmentId, Is.EqualTo("roll1")); Assert.That(one.extraEnchantmentIds, Is.Empty); Assert.That(one.Enchantments(), Is.EqualTo(new[] { "roll1" }));
            var many = Card("C46", 3, 2, "slotless", "roll1", "submit1"); Assert.That(many.enchantmentId, Is.EqualTo("slotless")); Assert.That(many.extraEnchantmentIds, Is.EqualTo(new[] { "roll1", "submit1" }));
            Assert.That(many.HasEnchantment("submit1"), Is.True); Assert.That(many.HasEnchantment("base10"), Is.False);
            var row = new[] { plain, one, many };
            // Budgets: +1 roll for each card that carries roll1, +1 submission for each that carries submit1 (once per card).
            Assert.That(ControllerRules.RollBudget(row, cfg), Is.EqualTo(cfg.totalRollsPerHand + 2)); Assert.That(ControllerRules.SubmissionBudget(row, cfg), Is.EqualTo(cfg.submissionsPerStage + 1));
            // Silence takes the roll and submission enchantments away; the slotless one keeps freeing its slot (11-b).
            var silence = StageRules.For(cfg, cfg.bossModifiers.First(m => m.effects.Contains("EnchantSilence")).id, null);
            Assert.That(ControllerRules.RollBudget(row, cfg, 0, null, silence), Is.EqualTo(cfg.totalRollsPerHand)); Assert.That(ControllerRules.OrdinaryUsed(row, cfg), Is.EqualTo(2), "the card with slotless anywhere in its list takes no slot");
            Assert.That(ControllerRules.OrdinaryUsed(new[] { plain, Card("C46", 4, 2, "roll1", "slotless") }, cfg), Is.EqualTo(1), "slotless as a later entry");
            // Equipment check: lists are legal in order, never with repeats; a card that does not score takes no scoring enchantment outside a debug run.
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(row, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card("C46", 1, 2, "roll1", "roll1") }, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card("C05", 1, 2, "roll1", "base10") }, cfg));
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(new[] { Card("C05", 1, 2, "roll1", "base10") }, cfg, true));
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card("C46", 1, 3) }, cfg, true), "star 3 even in a debug run");
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card("C46", 1, 0) }, cfg, true), "star 0");
        }

        [Test]
        public void V116_Scoring_SeveralEnchantmentsOnOneCardEachCountOnceAndSilenceRemovesThem()
        {
            // 11-b: a diamond C50 (base +40; v12 3.1, T-234) with base10 (+15) and mult2 (+1.5): one die of 4 pips, scatter x1, all blue x1 -> H = 2.
            // Base 4 + 40 + 15 = 59; x2 (hand) x (1 + 1.5) = 295.
            var snapshot = new SubmissionSnapshot
            {
                capacity = 5, ordinaryControllerSlots = 5, dice = new[] { new SubmissionDie { dieId = "D001", faceId = "F01", currentPip = 4, currentColor = "blue", permanentSixFaceSum = 21 } },
                equippedControllers = new[] { Card("C50", 1, 2, "slotless", "base10", "mult2", "roll1") }, debug = true
            };
            var score = ScoreCalculator.Evaluate(snapshot, cfg);
            Assert.That(score.pipContributions, Is.EqualTo(new long[] { 44 })); Assert.That(score.enchantBaseCount, Is.EqualTo(1)); Assert.That(score.enchantBaseAdd, Is.EqualTo(15)); Assert.That(score.enchantAdditiveCount, Is.EqualTo(1));
            Assert.That(score.additiveTotal100, Is.EqualTo(150)); Assert.That(score.baseTotal, Is.EqualTo("59")); Assert.That(score.score, Is.EqualTo("295"));
            Assert.DoesNotThrow(() => ScoreExplanation.Build(snapshot, score, cfg), "the step-by-step explanation rebuilds the same score");
            snapshot.modifierId = cfg.bossModifiers.First(m => m.effects.Length == 1 && m.effects[0] == "EnchantSilence").id; score = ScoreCalculator.Evaluate(snapshot, cfg);
            Assert.That(score.enchantBaseCount, Is.Zero); Assert.That(score.enchantAdditiveCount, Is.Zero); Assert.That(score.baseTotal, Is.EqualTo("44")); Assert.That(score.score, Is.EqualTo("88"));
        }

        // ---- RULES_DELTA 7-d: the red group note of the score explanation (M1B-2) ----

        [Test]
        public void V116_Explanation_TheRedGroupLineNamesADiamondC25ApartFromC146()
        {
            // Two red fours. C146 adds 1 (diamond 2, the largest of its sources); a diamond C25 adds 1 of its own (7-d).
            Func<ControllerInstance[], string> note = cards =>
            {
                var snapshot = new SubmissionSnapshot { capacity = 5, ordinaryControllerSlots = 5, debug = true, equippedControllers = cards,
                    dice = new[] { new SubmissionDie { dieId = "D001", faceId = "F04", currentPip = 4, currentColor = "red", permanentSixFaceSum = 21 }, new SubmissionDie { dieId = "D002", faceId = "F04", currentPip = 4, currentColor = "red", permanentSixFaceSum = 21 } } };
                var score = ScoreCalculator.Evaluate(snapshot, cfg); var step = ScoreExplanation.Build(snapshot, score, cfg).global.Single(x => x.kind == "red_group");
                return score.redBonusCount + "|" + (step.note ?? "");
            };
            Assert.That(note(new ControllerInstance[0]), Is.EqualTo("0|"));
            Assert.That(note(new[] { Card("C146", 1) }), Is.EqualTo("1|C146:1"), "one star: as before");
            Assert.That(note(new[] { Card("C146", 1), Card("C25", 2) }), Is.EqualTo("1|C146:1"), "a one-star C25 adds no die");
            Assert.That(note(new[] { Card("C146", 1, 2) }), Is.EqualTo("2|C146:2"));
            Assert.That(note(new[] { Card("C25", 1, 2) }), Is.EqualTo("1|C25:1"), "the die of a diamond C25 is not C146's");
            Assert.That(note(new[] { Card("C146", 1), Card("C25", 2, 2) }), Is.EqualTo("2|C146:1,C25:1"));
            Assert.That(note(new[] { Card("C146", 1, 2), Card("C146", 2), Card("C25", 3, 2), Card("C25", 4, 2) }), Is.EqualTo("3|C146:2,C25:1"), "neither card adds up over its copies");
        }

        // ---- RULES_DELTA 2.2, 2.5, 7-d: the session-side cards as pure functions (M1B-2) ----

        [Test]
        public void V116_SessionSide_EverySourceReadsTheAmountOfItsStarAMimicByItsChainAndADisabledCardNothing()
        {
            // One number per card: one star -> diamond (DIAMOND_PARAMS).
            var amounts = new[] { "C05:3:12", "C52:3:12", "C95:3:12", "C96:25:100", "C97:3:12", "C98:-1:-4", "C99:1:4", "C110:1:4", "C112:1:4", "C114:1:4", "C115:1:4", "C116:1:4", "C120:1:4", "C121:1:4", "C131:1:4", "C133:4:16", "C136:1:4" };
            foreach (string row in amounts)
            {
                string id = row.Split(':')[0]; int one = int.Parse(row.Split(':')[1]), two = int.Parse(row.Split(':')[2]);
                Assert.That(ControllerRules.SessionAmount(cfg, new AbilitySource { abilityId = id, star = 1 }), Is.EqualTo(one), id); Assert.That(ControllerRules.SessionAmount(cfg, new AbilitySource { abilityId = id, star = 2 }), Is.EqualTo(two), id);
                // 2.5-a: a one-star mimic left of the diamond reads one star; 2.5-b: a diamond mimic reads the diamond; 7-d: the sources add up.
                Assert.That(ControllerRules.SessionSum(cfg, ControllerRules.ResolveSources(new[] { Card("C41", 1), Card(id, 2, 2) }, null, null, null), id), Is.EqualTo(one + two), id);
                Assert.That(ControllerRules.SessionSum(cfg, ControllerRules.ResolveSources(new[] { Card("C41", 1, 2), Card(id, 2, 2) }, null, null, null), id), Is.EqualTo(two + two), id);
                Assert.That(ControllerRules.SessionSum(cfg, ControllerRules.ResolveSources(new[] { Card(id, 1, 2), Card(id, 2) }, null, null, null), id), Is.EqualTo(two + one), id);
                // 2.4-d: a disabled diamond has no ability.
                Assert.That(ControllerRules.SessionSum(cfg, ControllerRules.ResolveSources(new[] { Card(id, 1, 2), Card(id, 2) }, null, new[] { "c1" }, null), id), Is.EqualTo(one), id);
            }
            Assert.Throws<ArgumentException>(() => ControllerRules.SessionAmount(cfg, new AbilitySource { abilityId = "C46", star = 2 }));
            Assert.That(ControllerRules.BountyGold(cfg, new AbilitySource { abilityId = "C133", star = 2 }, true, true), Is.EqualTo(24)); Assert.That(ControllerRules.BountyGold(cfg, new AbilitySource { abilityId = "C133", star = 1 }, false, true), Is.EqualTo(2));
            Assert.That(ControllerRules.BountyGold(cfg, new AbilitySource { abilityId = "C133", star = 2 }, false, false), Is.Zero);
            // The limits: positive amounts stop at the room, a price change at one above nothing, no room given means no limit.
            Assert.That(new[] { ControllerRules.GrantedWithin(4, 3), ControllerRules.GrantedWithin(4, 9), ControllerRules.GrantedWithin(4, 0), ControllerRules.GrantedWithin(-4, 2), ControllerRules.GrantedWithin(-4, 9), ControllerRules.GrantedWithin(4, -1) }, Is.EqualTo(new long[] { 3, 4, 0, -2, -4, 4 }));
            // C136: the cap of four goes by the diamond card held, alive, whatever acts this hand; 10 dice in all.
            Assert.That(ControllerRules.TemporaryDiceCap(cfg, new[] { Card("C136", 1) }), Is.EqualTo(3)); Assert.That(ControllerRules.TemporaryDiceCap(cfg, new[] { Card("C136", 1), Card("C136", 2, 2) }), Is.EqualTo(4));
            Assert.That(ControllerRules.TemporaryDiceCap(cfg, new[] { Card("C41", 1, 2), Card("C46", 2, 2) }), Is.EqualTo(3)); var gone = Card("C136", 1, 2); gone.alive = false; Assert.That(ControllerRules.TemporaryDiceCap(cfg, new[] { gone }), Is.EqualTo(3));
            Assert.That(new[] { ControllerRules.MercenaryRoom(cfg, 0, 5, 3), ControllerRules.MercenaryRoom(cfg, 3, 8, 4), ControllerRules.MercenaryRoom(cfg, 0, 9, 4), ControllerRules.MercenaryRoom(cfg, 4, 9, 4), ControllerRules.MercenaryRoom(cfg, 2, 10, 4) }, Is.EqualTo(new[] { 3, 1, 1, 0, 0 }));
            // C131 goes by the star of the card itself.
            Assert.That(ControllerRules.ScapegoatUses(cfg, 1), Is.EqualTo(1)); Assert.That(ControllerRules.ScapegoatUses(cfg, 2), Is.EqualTo(4));
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(new[] { Scapegoat(2, 3) }, cfg)); Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Scapegoat(2, 4) }, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Scapegoat(1, 1) }, cfg)); Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Scapegoat(2, -1) }, cfg, true));
            var other = Card("C46", 1, 2); other.state.scapegoatUses = 1; Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { other }, cfg, true));
            // C140: nothing from a one-star source, nothing for a card of this shop.
            var kings = ControllerRules.ResolveSources(new[] { Card("C140", 1, 2), Card("C140", 2), Card("C41", 3), Card("C140", 4, 2) }, null, null, null);
            Assert.That(ControllerRules.RecycleBonus(cfg, kings, false), Is.EqualTo(6), "two diamonds; the one-star copy and the one-star mimic of a diamond pay nothing"); Assert.That(ControllerRules.RecycleBonus(cfg, kings, true), Is.Zero);
        }
        private static ControllerInstance Scapegoat(int star, int uses) { var card = Card("C131", 1, star); card.state.scapegoatUses = uses; return card; }

        // ---- RULES_DELTA 2.6: prices ----

        [Test]
        public void V116_Prices_ADiamondListsAtThreeBasePricesPlusEveryPremiumAndTheAltarCountsThreeBasePrices()
        {
            int basePrice = cfg.Controller("C46").buyPrice; int[] premiums = { cfg.Enchantment("slotless").buyPremium, cfg.Enchantment("base10").buyPremium, cfg.Enchantment("mult2").buyPremium };
            Assert.That(ControllerRules.ListPrice(Card("C46", 1), cfg), Is.EqualTo(basePrice)); Assert.That(ControllerRules.ListPrice(Card("C46", 1, 2), cfg), Is.EqualTo(3 * basePrice));
            Assert.That(ControllerRules.ListPrice(Card("C46", 1, 2, "slotless", "base10", "mult2"), cfg), Is.EqualTo(3 * basePrice + premiums.Sum()), "the premiums are not tripled (A16)");
            Assert.That(ControllerRules.ListPrice(Card("C46", 1, 1, "slotless", "base10"), cfg), Is.EqualTo(basePrice + premiums[0] + premiums[1]), "2.6-c: a one-star card with two enchantments");
            Assert.That(ControllerRules.SalePrice(Card("C46", 1, 2), cfg), Is.EqualTo(3 * basePrice / cfg.controllerSellDivisor)); Assert.That(ControllerRules.SalePrice(Card("C46", 1, 2), cfg, true), Is.EqualTo(3 * basePrice));
            long step = cfg.Controller("C100").parameters.growthEvent;
            Assert.That(ControllerRules.AltarGrowthStep(cfg, "C46"), Is.EqualTo(basePrice * step)); Assert.That(ControllerRules.AltarGrowthStep(cfg, "C46", 2), Is.EqualTo(3 * basePrice * step)); Assert.That(ControllerRules.AltarGrowthStep(cfg, "C100", 2), Is.Zero);
        }

        // ---- the new cases of GoldenScoresV116.json beyond the field-by-field comparison ----

        [Test]
        public void V116_Golden_EveryNewCaseRebuildsItsScoreStepByStepAndNamesEveryDiamondSource()
        {
            int diamonds = 0;
            foreach (var example in V113Golden.NewCasesV116)
            {
                var snapshot = V113Golden.Snapshot(example, cfg); var score = ScoreCalculator.Evaluate(snapshot, cfg);
                ScoreTrace trace = null; Assert.DoesNotThrow(() => trace = ScoreExplanation.Build(snapshot, score, cfg), example.id);
                Assert.That(trace.global.Last().after, Is.EqualTo(score.score), example.id);
                // A real card reads its own star (RULES_DELTA 2.2-a); only a mimic may read another one (2.5).
                foreach (var source in score.sourceStars)
                {
                    var emitter = snapshot.equippedControllers.Single(c => c.instanceId == source.emitterId);
                    if (emitter.definitionId != "C41") Assert.That(source.star, Is.EqualTo(emitter.star), example.id + " " + source.emitterId);
                    if (source.star == 2) diamonds++;
                }
            }
            Assert.That(diamonds, Is.GreaterThanOrEqualTo(153 * 2), "every card has diamond cases (W4_NOTES 1)");
            // Every one of the 153 cards is scored as a diamond source somewhere in the new cases.
            var covered = new System.Collections.Generic.HashSet<string>(V113Golden.NewCasesV116.SelectMany(c => V113Golden.List(c.expected["sourceStars"]).Select(V113Golden.Obj).Where(s => (long)s["star"] == 2).Select(s => V113Golden.Str(s, "abilityId"))));
            // C41 never is an ability. The cards that are not scored as a diamond anywhere are the 21 whose effect lies outside
            // scoring (W4 reading G-20: their diamond numbers are function vectors, compared by the session work of M1B); each
            // of them is one of the cards that cannot carry a scoring enchantment.
            var unscored = cfg.controllers.Select(c => c.id).Where(id => id != "C41" && !covered.Contains(id)).ToArray();
            Assert.That(unscored.Length, Is.EqualTo(21), string.Join(",", unscored)); Assert.That(unscored.All(id => cfg.enchantRules.nonSubmitControllerIds.Contains(id)), Is.True, string.Join(",", unscored));
        }

        // RULES_DELTA 7-e (acceptance R10): in every pair "three one-star copies against one diamond" of the file the game
        // scores the diamond at least as high as the three copies, and the pair is what the file says it is.
        [Test]
        public void V116_R10_TheDiamondNeverScoresBelowThreeOneStarCopiesInAnyPairOfTheFile()
        {
            var pairs = V113Golden.NewCasesV116.Where(c => c.r10 != null).GroupBy(c => V113Golden.Str(c.r10, "pair")).ToArray();
            Assert.That(pairs.Length, Is.GreaterThanOrEqualTo(108)); int stronger = 0, level = 0; var cards = new System.Collections.Generic.HashSet<string>();
            foreach (var pair in pairs)
            {
                var three = pair.Single(c => V113Golden.Str(c.r10, "role") == "three"); var diamond = pair.Single(c => V113Golden.Str(c.r10, "role") == "diamond");
                Assert.That(V113Golden.Str(three.r10, "threeCaseId"), Is.EqualTo(three.id)); Assert.That(V113Golden.Str(three.r10, "diamondCaseId"), Is.EqualTo(diamond.id));
                string card = V113Golden.Str(three.r10, "card"); cards.Add(card);
                var threeRow = V113Golden.Snapshot(three, cfg).equippedControllers; var diamondRow = V113Golden.Snapshot(diamond, cfg).equippedControllers;
                Assert.That(threeRow.Count(c => c.definitionId == card && c.star == 1), Is.EqualTo(3), pair.Key + " holds three one-star copies"); Assert.That(diamondRow.Count(c => c.definitionId == card && c.star == 2), Is.EqualTo(1), pair.Key + " holds one diamond");
                Assert.That(diamondRow.Count(c => c.definitionId == card), Is.EqualTo(1), pair.Key);
                var a = ExactScoreMath.Parse(ScoreCalculator.Evaluate(V113Golden.Snapshot(three, cfg), cfg).score); var b = ExactScoreMath.Parse(ScoreCalculator.Evaluate(V113Golden.Snapshot(diamond, cfg), cfg).score);
                Assert.That(b >= a, Is.True, pair.Key + ": diamond " + b + " below three copies " + a);
                var metric = V113Golden.List(three.r10["metrics"]).Select(V113Golden.Obj).Single(m => V113Golden.Str(m, "metric") == "score");
                Assert.That(ExactScoreMath.Parse(V113Golden.S(metric["three"])) == a && ExactScoreMath.Parse(V113Golden.S(metric["diamond"])) == b, Is.True, pair.Key + " score metric");
                Assert.That(V113Golden.Flag(three.r10, "diamondAtLeastThree"), Is.True, pair.Key); string relation = V113Golden.Str(three.r10, "relation");
                Assert.That(relation == "更强" || relation == "持平", Is.True, pair.Key + " " + relation);
                if (relation == "更强") stronger++; else level++;
            }
            Assert.That(cards.Count, Is.GreaterThanOrEqualTo(101), "the 101 scoring non-unique cards (W4 reading G-20)"); Assert.That(cards.Contains("C45") || cards.Contains("C93"), Is.False, "the two exceptions of 7-e");
            Assert.That(cards.All(id => !ControllerRules.IsUniqueController(id, cfg)), Is.True); Assert.That(stronger, Is.GreaterThanOrEqualTo(100)); Assert.That(level, Is.GreaterThanOrEqualTo(1));
        }

        // RULES_DELTA 13.1 A1 (W4_NOTES 2): for the A and B class cards a diamond scores what four one-star copies in its
        // place score; the file carries that score for 78 trigger cases.
        [Test]
        public void V116_A1_ADiamondOfAnAOrBClassCardScoresLikeFourOneStarCopiesInItsPlace()
        {
            int compared = 0;
            foreach (var example in V113Golden.AllCases.Where(c => c.crossChecks != null)) // v1.2 (T-214): with the rescored cases put in
            {
                string id = example.id, four = V113Golden.Str(example.crossChecks, "fourOneStarCopiesScore");
                var snapshot = V113Golden.Snapshot(V113Golden.Case(id), cfg);
                Assert.That(ScoreCalculator.Evaluate(snapshot, cfg).score, Is.EqualTo(four), id + ": the diamond itself");
                var diamond = snapshot.equippedControllers.Single(c => c.star == 2);
                snapshot.equippedControllers = snapshot.equippedControllers.SelectMany(c => c != diamond ? new[] { c } : Enumerable.Range(0, 4).Select(k =>
                { var copy = c.Clone(); copy.star = 1; if (k > 0) { copy.instanceId = c.instanceId + "_" + k; copy.acquiredSerial = 1000 + k; } return copy; })).ToArray();
                snapshot.debug = true;
                Assert.That(ScoreCalculator.Evaluate(snapshot, cfg).score, Is.EqualTo(four), id + ": four one-star copies");
                compared++;
            }
            Assert.That(compared, Is.GreaterThanOrEqualTo(78));
        }

        // ---- RULES_DELTA 6.1: the cap of C158 ----

        [TestCase(19, 1, "19")] [TestCase(20, 1, "20")] [TestCase(21, 1, "20")] [TestCase(40, 1, "20")] [TestCase(21, 2, "20")] [TestCase(0, 1, "0")]
        public void V116_C158_CountsAtMostTwentyRepeatedScoresAtEitherStar(int repeats, int star, string counted)
        {
            // One die of 2 pips counted `repeats` more times by a debug row of C64 copies (2 each) and, for an odd count, one C66
            // (1 for a die showing one of its pips). The factor of C158 is its step to the power min(repeats, 20).
            var row = Enumerable.Range(0, repeats / 2).Select(i => Card("C64", i + 1)).ToList(); if (repeats % 2 == 1) row.Add(Card("C66", 90));
            row.Add(Card("C158", 99, star));
            int pip = cfg.Controller("C66").parameters.pips[0];
            var snapshot = new SubmissionSnapshot { capacity = 5, ordinaryControllerSlots = 5, debug = true, equippedControllers = row.ToArray(),
                dice = new[] { new SubmissionDie { dieId = "D001", faceId = "F01", currentPip = pip, currentColor = "blue", permanentSixFaceSum = 21 } } };
            var score = ScoreCalculator.Evaluate(snapshot, cfg);
            Assert.That(score.repeatedScores, Is.EqualTo(repeats)); Assert.That(score.repeatedScoresCounted.ToString(), Is.EqualTo(counted));
            var factor = score.multiplierFactors.SingleOrDefault(f => f.abilityId == "C158"); int k = Math.Min(repeats, 20), step = star == 2 ? 115 : 112;
            if (repeats == 0) { Assert.That(factor, Is.Null, "no repeated score, no factor (6.1-c)"); return; }
            var expected = new ExactFraction(BigInteger.Pow(step, k), BigInteger.Pow(100, k));
            Assert.That(factor.numerator + "/" + factor.denominator, Is.EqualTo(ExactScoreMath.SaveDecimal(expected.Numerator) + "/" + ExactScoreMath.SaveDecimal(expected.Denominator)));
        }

        // ---- M1B-1, RULES_DELTA 3: the merge as a pure rule (the outcomes themselves: the mergeResult vectors of V113GoldenTests) ----

        [Test]
        public void V116_Merge_TakesThreeLiveOneStarCopiesOfOneCardThatIsNotUnique()
        {
            var row = new[] { Card("C46", 1), Card("C10", 2), Card("C46", 3, 2), Card("C46", 4), Card("C02", 5), Card("C46", 6) };
            // 3-a, 2.1-b: only live one-star copies count, in row order; a diamond never does.
            Assert.That(ControllerRules.MergeCopies(row, "C46", cfg).Select(c => c.instanceId), Is.EqualTo(new[] { "c1", "c4", "c6" }));
            Assert.That(ControllerRules.WouldMerge(row.Take(3), "C46", cfg), Is.False, "one copy and a diamond"); Assert.That(ControllerRules.WouldMerge(row.Take(4), "C46", cfg), Is.True, "two one-star copies");
            row[3].alive = false; Assert.That(ControllerRules.MergeCopies(row, "C46", cfg).Select(c => c.instanceId), Is.EqualTo(new[] { "c1", "c6" }), "a dead card does not count");
            // 5-c: a unique card never merges, however many copies a debug workspace holds.
            Assert.That(cfg.shop.uniqueControllerIds, Does.Contain("C02"));
            var unique = new[] { Card("C02", 1), Card("C02", 2), Card("C02", 3) };
            Assert.That(ControllerRules.MergeCopies(unique, "C02", cfg), Is.Empty); Assert.That(ControllerRules.WouldMerge(unique, "C02", cfg), Is.False);
            Assert.Throws<ArgumentException>(() => ControllerRules.Merge(unique, cfg));
            // The outcome is only defined for exactly three copies of one card, each one-star.
            Assert.Throws<ArgumentException>(() => ControllerRules.Merge(new[] { Card("C46", 1), Card("C46", 2) }, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.Merge(new[] { Card("C46", 1), Card("C46", 2), Card("C46", 3), Card("C46", 4) }, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.Merge(new[] { Card("C46", 1), Card("C46", 2), Card("C10", 3) }, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.Merge(new[] { Card("C46", 1), Card("C46", 2, 2), Card("C46", 3) }, cfg));
            // Working the outcome out changes none of the three cards; applying it changes the kept one only.
            var copies = new[] { Card("C46", 1, 1, "base10"), Card("C46", 2, 1, "base10"), Card("C46", 3, 1, "roll1") };
            var merge = ControllerRules.Merge(copies, cfg);
            Assert.That(copies.Select(c => c.star + ":" + string.Join("+", c.Enchantments())), Is.EqualTo(new[] { "1:base10", "1:base10", "1:roll1" }));
            Assert.That(merge.enchantmentIds, Is.EqualTo(new[] { "base10", "roll1" })); Assert.That(merge.enchantmentFrom, Is.EqualTo(new[] { "c1", "c3" }));
            Assert.That(merge.cashOut.Single().fromInstanceId, Is.EqualTo("c2")); Assert.That(merge.cashOutGold, Is.EqualTo(1), "a base enchantment: 2 / 2 (3-e)");
            Assert.Throws<ArgumentException>(() => ControllerRules.ApplyMerge(copies[1], merge), "only the kept card takes the merge");
            ControllerRules.ApplyMerge(copies[0], merge);
            Assert.That(copies[0].star, Is.EqualTo(2)); Assert.That(copies[0].instanceId, Is.EqualTo("c1")); Assert.That(copies[0].acquiredSerial, Is.EqualTo(1)); Assert.That(copies[0].Enchantments(), Is.EqualTo(new[] { "base10", "roll1" }));
        }

        [Test]
        public void V116_ShopSalePrice_AppliesThePaidPriceAndTheMergeCapOnTopOfTheOrdinaryPrice()
        {
            // C10 costs 3: a diamond lists 9 and resells for 4, or for 9 while a C140 source acts (2.6-a).
            var diamond = Card("C10", 1, 2);
            Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, false, false), Is.EqualTo(4)); Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, true, false), Is.EqualTo(9));
            // 2.6-d: merged in this shop, at most the sum of what the three parts resold for.
            Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, false, false, -1, 3), Is.EqualTo(3)); Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, true, false, -1, 7), Is.EqualTo(7));
            Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, false, false, -1, 30), Is.EqualTo(4), "a cap above the price changes nothing");
            // 3-k: a kept card that was bought here keeps its record: no full price, and at most what was paid.
            Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, true, true, 2, 3), Is.EqualTo(2)); Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, true, true, -1, 3), Is.EqualTo(3), "claimed for free here: half price, capped by the parts");
            // The bonuses are part of the price that is capped.
            diamond.state.saleBonus = 5; Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, false, false), Is.EqualTo(9)); Assert.That(ControllerRules.ShopSalePrice(diamond, cfg, false, false, -1, 6), Is.EqualTo(6));
        }

        [Test]
        public void V116_TryGrowthReading_ReadsFourTimesForADiamondAndOnlyForCardsWithAReading()
        {
            // 2.3-b: start + catch-up + grown part, four times for a diamond; the grown part halves first (2.4-a).
            var state = new ControllerDynamicState { growth = 90, growthCatchup = 50 }; int start = cfg.Controller("C51").parameters.growthStart;
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C51", 1, state, false, out long one), Is.True); Assert.That(one, Is.EqualTo(start + 50 + 90));
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C51", 2, state, false, out long two), Is.True); Assert.That(two, Is.EqualTo(4 * (start + 50 + 90)));
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C51", 2, state, true, out long halved), Is.True); Assert.That(halved, Is.EqualTo(4 * (start + 50 + 45)));
            // 2.3-c: C141 reads 4 x (start - cleared stages x decay); its countdown is not a grown part and never halves.
            var p = cfg.Controller("C141").parameters; var counted = new ControllerDynamicState { growth = 1 };
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C141", 1, counted, true, out long bloom), Is.True); Assert.That(bloom, Is.EqualTo(p.initialAdditive100 - p.decayPerClear100));
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C141", 2, counted, false, out long diamondBloom), Is.True); Assert.That(diamondBloom, Is.EqualTo(4 * (p.initialAdditive100 - p.decayPerClear100)));
            // A card without a growth state has no reading; a growth multiplier card gives a fraction instead (2.3-d).
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C46", 2, new ControllerDynamicState(), false, out _), Is.False);
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C54", 2, new ControllerDynamicState(), false, out _), Is.False);
        }
    }
}
