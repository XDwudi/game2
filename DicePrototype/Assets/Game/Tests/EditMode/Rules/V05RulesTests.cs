using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    public sealed class V06RulesTests
    {
        private GameConfig cfg;
        [SetUp]
        public void Setup()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json"));
            GameConfig.ValidateJson(json); cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json)); cfg.Validate();
        }
        private ControllerInstance Card(string id, string enchant = "none", int serial = 1) => new ControllerInstance
        { instanceId = "C-" + serial, definitionId = id, enchantmentId = enchant, acquiredSerial = serial };
        private SubmissionSnapshot Snapshot(string pips, string colors, string id, string enchant = "none", int capacity = 5)
            => new SubmissionSnapshot { configVersion = cfg.configVersion, capacity = capacity, equippedControllers = new[] { Card(id, enchant) }, dice = pips.Split(',').Select((p, i) => new SubmissionDie { dieId = "D-" + i, faceId = "F01", currentPip = int.Parse(p), currentColor = colors[i] == 'R' ? "red" : "blue", permanentSixFaceSum = 21 }).ToArray() };

        public static IEnumerable Triggers()
        {
            string[] rows = {
                "C02|2,3|BB|2,3|BR", "C03|2|B||", "C06|1,2,3|RBB|1,1,2|RBB", "C07|2,3|BB|2,2|BB",
                "C08|2,3|BB|1,2,3,4,5|BBBBB", "C09|2|B||", "C10|1,2|RB|2,3|BB", "C11|2,2,3,3|BBBB|2,2,2,3|BBBB",
                "C12|1,3,5|RBB|2,4,6|RBB", "C13|1,3,4|RBR|2,4|RR", "C14|1,3,5|RBB|1,3,6|RBB", "C15|1,2,3|RBR|1,2,3|RRR",
                "C17|1,2,3|RBB|4,5,6|RBB", "C18|1,2|RB|1,2,3|RBB", "C19|1|R||", "C20|1,2,3,4,6|RBBRB|1,2,3,6|RBBB",
                "C24|1,4|RR|1,4|BR", "C25|1,2,6|RRR|1,2|BB", "C26|2|B|2,3|BB", "C27|2,2|BB|2,3|BB",
                "C28|2,2,3,3|BBBB|2,2,2,2|BBBB", "C29|1,2,3,4|RBBR|1,2,3,5|RBBB", "C30|2,2,2,5|BBBB|2,2,5|BBB",
                "C31|2,2,2,2|BBBB|2,2,2,5|BBBB", "C32|4|R|4,4,5|RRB", "C33|6,3|BR|6,4|BR",
                "C36|2,5|BB|2|B", "C37|2,5|BB|2|B", "C38|2|B||", "C39|2,3,4|BRB|2,3|RR", "C40|1,3,5|RBB|1,2,4|RBR"
            };
            foreach (string row in rows)
            {
                var r = row.Split('|');
                yield return new TestCaseData(r[0], r[1], r[2], true).SetName("V06-TRIGGER-" + r[0] + "-hit");
                if (r[3] == "") continue;
                // RULES_DELTA 4.4 and 4.5: C06 always triggers (two distinct pips add 24), and C20
                // triggers on the last 6 even with a slot left (the 6 contributes (6 + 30) x 2).
                if (r[0] == "C06") yield return new TestCaseData(r[0], r[3], r[4], true).SetName("V115_TRIGGER-C06-two-distinct");
                else if (r[0] == "C20") yield return new TestCaseData(r[0], r[3], r[4], true).SetName("V115_TRIGGER-C20-last-six-with-empty-slot");
                else yield return new TestCaseData(r[0], r[3], r[4], false).SetName("V06-TRIGGER-" + r[0] + "-miss");
            }
        }
        [TestCaseSource(nameof(Triggers))]
        public void AllSubmissionPredicatesHavePositiveAndNegativeEvidence(string id, string pips, string colors, bool expected)
        {
            // p1.1.1 rewrite (docs/specs/v111/TEST_CHANGES.md): the base enchantment adds 15; C19 triggers on a smallest
            // pip of 1 or 2 and no longer reads the six permanent faces.
            var snapshot = Snapshot(pips, colors, id, "base10");
            var score = ScoreCalculator.Evaluate(snapshot, cfg);
            Assert.That(score.triggeredControllerIds.Contains(id), Is.EqualTo(expected));
            Assert.That(score.enchantBaseAdd, Is.EqualTo(expected ? 15 : 0));
            Assert.That(score.enchantBaseCount, Is.EqualTo(expected ? 1 : 0));
        }

        [Test]
        public void V115_UnequippedControllersNeverTriggerAndProbabilityCardsCannotScoreEnchant()
        {
            foreach (var def in cfg.controllers)
            {
                var s = Snapshot("1,2,3,4,6", "RBRBR", def.id);
                s.equippedControllers = Array.Empty<ControllerInstance>();
                Assert.That(ScoreCalculator.Evaluate(s, cfg).triggeredControllerIds, Is.Empty, def.id);
                if (!def.scoreEnchantEligible)
                {
                    s.equippedControllers = new[] { Card(def.id) };
                    // RULES_DELTA 4.4: C34 hits 4 and 6, C35 hits 1, 2 and 3; each hit adds 5.
                    var expectedTriggers = def.id == "C34" || def.id == "C35" ? new[] { def.id } : Array.Empty<string>();
                    Assert.That(ScoreCalculator.Evaluate(s, cfg).triggeredControllerIds, Is.EqualTo(expectedTriggers));
                    s.equippedControllers[0].enchantmentId = "base10";
                    Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(s, cfg));
                }
            }
        }
        [Test]
        public void BoundaryTriggersReadFrozenOriginalAndEffectiveLayers()
        {
            var copy = Snapshot("2,3", "BB", "C07", "base10"); copy.submissionOrdinalBefore = 1;
            Assert.That(ScoreCalculator.Evaluate(copy, cfg).enchantBaseAdd, Is.Zero);
            var odd = Snapshot("1,3,5", "RBB", "C12", "base10");
            odd.equippedControllers = new[] { Card("C12", "base10"), Card("C06", "base10", 2), Card("C40", "mult2", 3), Card("C13", "base10", 4) };
            var result = ScoreCalculator.Evaluate(odd, cfg);
            CollectionAssert.AreEqual(new[] { "C06", "C12", "C40" }, result.triggeredControllerIds);
            Assert.That(result.enchantBaseAdd, Is.EqualTo(30)); // p1.1.1: two base enchantments x 15
            Assert.That(result.enchantAdditiveCount, Is.EqualTo(1));
            var dye = Snapshot("1,2,3", "RBR", "C15", "base10"); dye.redWave = true;
            Assert.That(ScoreCalculator.Evaluate(dye, cfg).enchantBaseAdd, Is.Zero);
            var gold = Snapshot("1,2,3,4,6", "RBBRB", "C20", "base10"); gold.dice[4].isGold = gold.dice[4].isGlass = true;
            var contribution = ScoreCalculator.Evaluate(gold, cfg);
            Assert.That(contribution.pipContributions[4], Is.EqualTo(108)); // RULES_DELTA 4.5: (6 + 30) x 3 glass, before the one retrigger
            Assert.That(contribution.enchantBaseAdd, Is.EqualTo(15));
        }
        [Test]
        public void BaseEnchantIsOncePerCardAndPairAddLiesOnTheFirstTwoDiceAndIsNotMultipliedByGold()
        {
            var s = Snapshot("1,1,1", "BBB", "C10", "base10"); s.equippedControllers = new[] { Card("C10", "base10"), Card("C27", "base10", 2) };
            foreach (var d in s.dice) d.isGold = true;
            var b = ScoreCalculator.Evaluate(s, cfg);
            // B = 3 x (1 + 15) + 2 x 4 for C27 on the first two dice (v12 RULES_DELTA 3.1; T-234) + 2 x 15 for base enchantments = 86.
            // RULES_DELTA 2: H = trips 5 + blue 1; A = 3 x 0.5 for gold. 86 x 6 x 2.5 = 1290.
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 20, 20, 16 })); Assert.That(b.pipSum, Is.EqualTo("56")); Assert.That(b.enchantBaseAdd, Is.EqualTo(30));
            Assert.That(b.baseTotal, Is.EqualTo("86")); Assert.That(b.score, Is.EqualTo("1290"));
        }
        [Test]
        public void MultipleMultiplierEnchantmentsUseOneFinalFloor()
        {
            var s = Snapshot("1", "B", "C10", "mult2"); s.equippedControllers = new[] { Card("C10", "mult2"), Card("C39", "mult2", 2) };
            var b = ScoreCalculator.Evaluate(s, cfg);
            // RULES_DELTA 2: (1 + 15 + 9) x (scatter 1 + blue 1) x (1 + 1.5 + 1.5) = 200.
            Assert.That(b.baseTotal, Is.EqualTo("25")); Assert.That(b.enchantAdditiveCount, Is.EqualTo(2));
            Assert.That(b.scoreNumerator, Is.EqualTo("200")); Assert.That(b.scoreDenominator, Is.EqualTo("1")); Assert.That(b.score, Is.EqualTo("200"));

            // A gold red 1 adds a pair and makes the score fractional again: (25 + 16) x 2.5 x (1 + 0.5 + 3) = 1845/4.
            var pair = Snapshot("1,1", "BR", "C10", "mult2"); pair.equippedControllers = s.equippedControllers;
            pair.dice[1].isGold = true;
            var fractional = ScoreCalculator.Evaluate(pair, cfg);
            Assert.That(fractional.baseTotal, Is.EqualTo("41")); Assert.That(fractional.enchantAdditiveCount, Is.EqualTo(2));
            Assert.That(fractional.scoreNumerator, Is.EqualTo("1845")); Assert.That(fractional.scoreDenominator, Is.EqualTo("4")); Assert.That(fractional.score, Is.EqualTo("461"));
        }

        // RULES_DELTA 4.4: transfer 1/4 in total, changing each 1/6 to 1/12 or 1/4 on a standard die.
        [TestCase(false, false, true, false, new[] { 83334, 83333, 83333, 250000, 250000, 250000 })]
        [TestCase(false, false, false, true, new[] { 250000, 250000, 250000, 83334, 83333, 83333 })]
        [TestCase(false, false, true, true, new[] { 166667, 166667, 166667, 166667, 166666, 166666 })]
        // Large weights are 2/13 per face except 6 at 3/13. High: subtract 1/12 from each low face and add 1/12 to each high face.
        [TestCase(true, false, true, false, new[] { 70513, 70513, 70513, 237179, 237179, 314103 })]
        // Low: add 1/12 to each low face and subtract (1/4) x (2/7, 2/7, 3/7) from the high faces.
        // Round by largest remainder, using face IDs to break ties.
        [TestCase(true, false, false, true, new[] { 237180, 237179, 237179, 82418, 82418, 123626 })]
        public void GroupTransferFixedVectors(bool large, bool small, bool high, bool low, int[] expected)
            => CollectionAssert.AreEqual(expected, ProbabilityCalculator.BuildUnits(DiceFactory.CreateStandard(cfg, 1).faces, large, small, cfg, high, low));
        [Test]
        public void MissingRepeatedAndExhaustedDonorDigitsMatchReferenceVectors()
        {
            var faces = DiceFactory.CreateStandard(cfg, 1).faces;
            int[] pips = { 1, 2, 4, 4, 5, 6 }; for (int i = 0; i < 6; i++) faces[i].permanentPip = pips[i];
            // RULES_DELTA 4.4: donors 1 and 2 each give 1/8; receiver pips 4, 5 and 6 each gain 1/12,
            // split between the two faces for pip 4. Round each face by largest remainder.
            CollectionAssert.AreEqual(new[] { 41667, 41667, 208333, 208333, 250000, 250000 }, ProbabilityCalculator.BuildUnits(faces, false, false, cfg, true));
            for (int i = 1; i < 6; i++) faces[i].permanentPip = 6;
            var units = ProbabilityCalculator.BuildUnits(faces, true, false, cfg, true);
            CollectionAssert.AreEqual(new[] { 0, 200000, 200000, 200000, 200000, 200000 }, units);
            var rng = new GameRng(1); for (int i = 0; i < 1000; i++) Assert.That(ProbabilityCalculator.Sample(faces, units, rng, cfg).faceId, Is.Not.EqualTo("F01"));
            faces[0].permanentPip = 6;
            CollectionAssert.AreEqual(new[] { 166667, 166667, 166667, 166667, 166666, 166666 }, ProbabilityCalculator.BuildUnits(faces, false, false, cfg, true));
        }
        [Test]
        public void GroupTransferIsExactStableUnderFacePermutationAndDoesNotMutate()
        {
            var faces = DiceFactory.CreateStandard(cfg, 1).faces; faces[0].baseWeight = 17; faces[1].baseWeight = 3; faces[3].texture = "rough"; faces[4].texture = "smooth";
            string before = JsonUtility.ToJson(new FaceContainer { faces = faces });
            var expected = ProbabilityCalculator.BuildUnits(faces, true, true, cfg, true);
            CollectionAssert.AreEqual(expected.Reverse(), ProbabilityCalculator.BuildUnits(faces.Reverse().ToArray(), true, true, cfg, true));
            CollectionAssert.AreEqual(ProbabilityCalculator.BuildUnits(faces, true, true, cfg), ProbabilityCalculator.BuildUnits(faces, true, true, cfg, true, true));
            Assert.That(JsonUtility.ToJson(new FaceContainer { faces = faces }), Is.EqualTo(before));
        }
        [Serializable] private sealed class FaceContainer { public FaceState[] faces; }

        [TestCase(49, "none")]
        [TestCase(50, "slotless")]
        [TestCase(67, "slotless")]
        [TestCase(68, "base10")]
        [TestCase(77, "base10")]
        [TestCase(78, "mult2")]
        [TestCase(81, "mult2")]
        [TestCase(82, "submit1")]
        [TestCase(90, "submit1")]
        [TestCase(91, "roll1")]
        [TestCase(99, "roll1")]
        public void EnchantmentBoundariesAndDedicatedPoolConsumeExactlyOneDraw(int draw, string expected)
        {
            uint seed = 1; for (; seed < 100000; seed++) if (new GameRng(seed).NextIndex(100) == draw) break; Assert.That(seed, Is.LessThan(100000u));
            var baseline = new GameRng(seed); baseline.NextIndex(100); var scoreRng = new GameRng(seed); Assert.That(ControllerRules.DrawEnchantment("C20", null, scoreRng, cfg), Is.EqualTo(expected)); Assert.That(scoreRng.State, Is.EqualTo(baseline.State));
            var nonBaseline = new GameRng(seed); int ticket = nonBaseline.NextIndex(200); string nonExpected = ticket < 100 ? "none" : ticket < 150 ? "slotless" : ticket < 175 ? "submit1" : "roll1";
            var nonRng = new GameRng(seed); Assert.That(ControllerRules.DrawEnchantment("C05", null, nonRng, cfg), Is.EqualTo(nonExpected)); Assert.That(nonRng.State, Is.EqualTo(nonBaseline.State));
        }
        [Test]
        public void ReplacementPoolsExcludeNoneAndCurrentAndAdvanceRng()
        {
            CollectionAssert.AreEqual(new[] { "slotless", "base10", "mult2", "submit1", "roll1" }, ControllerRules.ReplacementEnchantments("C20", "none", cfg));
            CollectionAssert.AreEqual(new[] { "base10", "mult2", "submit1", "roll1" }, ControllerRules.ReplacementEnchantments("C20", "slotless", cfg));
            CollectionAssert.AreEqual(new[] { "slotless", "mult2", "submit1", "roll1" }, ControllerRules.ReplacementEnchantments("C20", "base10", cfg));
            CollectionAssert.AreEqual(new[] { "slotless", "base10", "submit1", "roll1" }, ControllerRules.ReplacementEnchantments("C20", "mult2", cfg));
            CollectionAssert.AreEqual(new[] { "submit1", "roll1" }, ControllerRules.ReplacementEnchantments("C05", "slotless", cfg));
            var rng = new GameRng(1); Assert.That(new[] { "slotless", "submit1", "roll1" }.Contains(ControllerRules.DrawEnchantment("C05", "none", rng, cfg)), Is.True); Assert.That(rng.State, Is.Not.EqualTo(1u));
            Assert.Throws<ArgumentException>(() => ControllerRules.DrawEnchantment("C05", "base10", rng, cfg));
        }
        [Test]
        public void EquipmentSeparatesFourOrdinarySlotsTenInstancesAndDuplicateIds()
        {
            // p0.9.0: five ordinary slots by default; a run that bought slots passes its own count (up to seven).
            var all = cfg.controllers.Take(10).Select((c, i) => Card(c.id, i < 5 ? "none" : "slotless", i + 1)).ToArray();
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(all, cfg)); Assert.That(ControllerRules.OrdinaryUsed(all, cfg), Is.EqualTo(5));
            // p1.1.1 rewrite (docs/specs/v111/TEST_CHANGES.md): all[5] is C07, a cultivation card, which rides for free
            // once it loses its slotless enchantment, so the sixth ordinary card is now all[6] (C08).
            all[5].enchantmentId = "none"; Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(all, cfg)); Assert.That(ControllerRules.OrdinaryUsed(all, cfg), Is.EqualTo(5)); all[5].enchantmentId = "slotless";
            all[6].enchantmentId = "none"; Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(all, cfg));
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(all, cfg, false, 6)); Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(all, cfg, false, 5)); all[6].enchantmentId = "slotless";
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(all.Concat(new[] { Card("C11", "slotless", 11) }), cfg));
            // v1.1 rewrite (docs/specs/v11/RULES_DELTA.md): a repeated definition id is a legal copy; a repeated instance id is not.
            all[9].definitionId = "C01"; Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(all, cfg));
            all[9].instanceId = all[0].instanceId; Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(all, cfg));
        }
        [Test]
        public void BudgetsAndCapacityAreIndependentOfDiceAndCombineAdditively()
        {
            var all = new[] { Card("C01", "submit1"), Card("C21", "roll1", 2), Card("C41", "roll1", 3) };
            Assert.That(ControllerRules.RollBudget(all, cfg), Is.EqualTo(5)); Assert.That(ControllerRules.SubmissionBudget(all, cfg), Is.EqualTo(4)); Assert.That(ControllerRules.Capacity(all, cfg), Is.EqualTo(6));
            all = new[] { Card("C21"), Card("C22", "none", 2) }; Assert.That(ControllerRules.Capacity(all, cfg), Is.EqualTo(8));
            Assert.That(ControllerRules.Capacity(all.Concat(new[] { Card("C09", "none", 3) }), cfg), Is.EqualTo(7));
        }
        [Test]
        public void V115_HandbookIncludesUpgradeableScatterAndSeparatesTemporaryFormationFromUpgradeEligibility()
        {
            var cards = new[] { Card("C21"), Card("C22", "none", 2) }; var levels = new[] { new HandLevel { handId = "pair", level = 12 } }; // p1.1.1: the cap is 12
            var rows = HandbookRules.Build(cfg, levels, cards, 8, 5, 8); Assert.That(rows.Length, Is.EqualTo(16));
            Assert.That(rows[0].handId, Is.EqualTo("scatter")); Assert.That(rows[0].upgradeEligible, Is.True); // RULES_DELTA 2.3: level 0 < 12 and no permanent-die requirement
            var eight = rows.Single(x => x.handId == "eight_kind"); Assert.That(eight.canForm, Is.True); Assert.That(eight.upgradeEligible, Is.False);
            var pair = rows.Single(x => x.handId == "pair"); Assert.That(pair.currentMult100, Is.EqualTo(1450)); Assert.That(pair.upgradeEligible, Is.False); // RULES_DELTA 2.3: 2.5 + 12 x 1
            Assert.That(levels[0].level, Is.EqualTo(12)); Assert.That(cards.Length, Is.EqualTo(2));
        }
        [Test]
        public void HandbookC29ChangesOnlyStraightThresholdAndNextReadRefreshes()
        {
            var levels = Array.Empty<HandLevel>(); var cards = new[] { Card("C29") };
            var row = HandbookRules.Build(cfg, levels, cards, 4, 4, 4).Single(x => x.handId == "straight");
            Assert.That(row.minimumDice, Is.EqualTo(4)); Assert.That(row.canForm, Is.True); Assert.That(row.upgradeEligible, Is.True);
            var without = HandbookRules.Build(cfg, levels, Array.Empty<ControllerInstance>(), 4, 4, 4).Single(x => x.handId == "straight"); Assert.That(without.canForm, Is.False); Assert.That(without.upgradeEligible, Is.False);
            var c12 = HandbookRules.Build(cfg, levels, cards.Concat(new[] { Card("C12", "none", 2) }), 4, 4, 4).Single(x => x.handId == "straight"); Assert.That(c12.canForm, Is.False); Assert.That(c12.upgradeEligible, Is.True);
        }
    }
}
