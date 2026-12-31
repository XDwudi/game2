using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    public sealed class ControllerScoreTests
    {
        private GameConfig config;
        [SetUp]
        public void Setup()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json"));
            GameConfig.ValidateJson(json);
            config = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json));
            config.Validate();
        }
        private static TestCaseData Case(string id, string label, string pips, string colors, long score,
            int capacity = 5, int permanentSum = 21, bool equipped = true, string expectedPips = null, string expectedColors = null)
            => new TestCaseData(id, pips, colors, score, capacity, permanentSum, equipped, expectedPips, expectedColors).SetName("CONTENT-" + id + "-" + label);
        public static IEnumerable Cases()
        {
            // RULES_DELTA 2: no rolls are left, and all levels are 0. Scatter x1, pair x2.5, two pair x4,
            // trips x5, straight x10; add 1 for all blue or 1.5 for all red to H. Floor the final value once.
            yield return Case("C02", "hit", "2,3", "BB", 30);                          // 5 x (1 + 1) x 3
            yield return Case("C02", "miss-red", "2,3", "BR", 5);                     // 5 x 1, mixed
            yield return Case("C02", "boundary-single", "2", "B", 12);                 // 2 x (1 + 1) x 3
            yield return Case("C03", "hit", "4,4", "BB", 30, expectedColors: "RB");    // (4 x 2 + 4) x 2.5
            yield return Case("C03", "not-equipped", "4,4", "BB", 28, equipped: false, expectedColors: "BB"); // 8 x (2.5 + 1)
            yield return Case("C03", "boundary-single", "2", "B", 10, expectedColors: "R"); // (2 x 2) x (1 + 1.5)
            // v12 RULES_DELTA 3.1 (T-234): C06 adds 6 on the first die of each distinct pip, even with only two kinds.
            yield return Case("C06", "hit", "1,2,3,4", "RBBR", 34)
                .SetName("V115_CONTENT-C06-four-distinct");                            // (10 + 4 x 6) x 1
            yield return Case("C06", "miss-two-distinct", "1,1,2", "RBB", 40)
                .SetName("V115_CONTENT-C06-two-distinct");                             // (4 + 2 x 6) x 2.5
            yield return Case("C06", "boundary-duplicate-with-four-distinct", "1,2,3,3,4", "RBBBR", 92)
                .SetName("V115_CONTENT-C06-duplicate-with-four-distinct");              // floor((13 + 4 x 6) x 2.5)
            yield return Case("C08", "hit", "3", "B", 18);                             // 3 x (1 + 1) x (1 + 2)
            yield return Case("C08", "miss-full", "1,2,3,4,6", "RBBRB", 16);
            yield return Case("C08", "boundary-one-empty-slot", "2,2,3,3", "BBBB", 150); // 10 x (4 + 1) x (1 + 2)
            yield return Case("C09", "hit", "2", "B", 10, capacity: 4);                // 2 x (1 + 1) x 2.5
            yield return Case("C09", "not-equipped", "2", "B", 4, equipped: false);    // 2 x (1 + 1)
            yield return Case("C09", "boundary-full-reduced-capacity", "1,2,3,4", "RBBR", 25, capacity: 4); // 10 x 2.5
            yield return Case("C10", "hit", "1", "R", 40);                             // (1 + 15) x (1 + 1.5)
            yield return Case("C10", "miss-pip-two", "2", "B", 4);                     // 2 x (1 + 1)
            yield return Case("C10", "boundary-contribution-does-not-change-pair", "1,1", "RB", 80); // 32 x 2.5
            yield return Case("C11", "hit", "2,2,3,3", "BBBB", 90);                    // 10 x (4 + 1 + 4)
            yield return Case("C11", "miss-one-three", "2,2,3,4", "BBBR", 27);         // floor(11 x 2.5), only one pair kind
            yield return Case("C11", "boundary-extra-die-allowed", "2,2,3,3,1", "BBBBR", 88); // 11 x (4 + 4)
            yield return Case("C12", "hit", "1,2", "RB", 10, expectedPips: "2,2");     // 4 x 2.5
            yield return Case("C12", "miss-even-unchanged", "2,4", "BB", 12, expectedPips: "2,4"); // 6 x (1 + 1)
            yield return Case("C12", "boundary-five-to-six", "5,6", "BB", 42, expectedPips: "6,6"); // 12 x (2.5 + 1)
            yield return Case("C13", "hit", "3", "B", 22);                             // (3 + 8) x (1 + 1)
            yield return Case("C13", "miss-even", "4", "B", 8);                        // 4 x (1 + 1)
            yield return Case("C13", "boundary-red-group-uses-original-one", "1,1", "RR", 72); // 18 x (2.5 + 1.5), red group of 2 is x1
            yield return Case("C14", "hit", "3", "B", 30);                             // 3 x (1 + 1) x (1 + 4)
            yield return Case("C14", "miss-mixed-parity", "3,2", "BB", 10);             // 5 x (1 + 1)
            yield return Case("C14", "boundary-single-one", "1", "R", 12);              // floor(1 x (1 + 1.5) x (1 + 4))
            yield return Case("C17", "hit", "3", "B", 24);                             // (3 + 9) x (1 + 1)
            yield return Case("C17", "miss-four", "4", "B", 8);                        // 4 x (1 + 1)
            yield return Case("C17", "boundary-all-three-small-values", "1,2,3", "RBB", 33); // 10 + 11 + 12
            yield return Case("C18", "hit", "2,2", "RB", 120);                         // 4 x (2.5 + 1 + 1.5) x (1 + 5)
            yield return Case("C18", "miss-unequal", "2,2,2", "RRB", 30);              // 6 x 5, red group of 2 is x1
            yield return Case("C18", "boundary-two-different-pips", "3,6", "RB", 189); // 9 x (1 + 1 + 1.5) x (1 + 5)
            // C19 reads the smallest submitted pip, so the two permanent sums give the same result.
            yield return Case("C19", "hit-min-one", "1", "R", 17, permanentSum: 13);   // floor(1 x 2 x (1 + 1.5) x (1 + 2.5)): the die scores again (v1.2 3.2; T-212)
            yield return Case("C19", "permanent-sum-no-longer-matters", "1", "R", 17, permanentSum: 14); // Same 17.5 before flooring
            yield return Case("C19", "miss-min-six", "6", "B", 12, permanentSum: 6);   // 6 x (1 + 1)
            yield return Case("C20", "hit", "1,2,3,4,6", "RBBRB", 82);                 // 1 + 2 + 3 + 4 + (6 + 30) x 2
            yield return Case("C20", "miss-last-five", "1,2,3,4,5", "RBBRB", 150);
            yield return Case("C20", "boundary-last-occupied-not-capacity-slot", "6", "B", 144)
                .SetName("V115_CONTENT-C20-last-occupied-six-with-empty-slots");        // (6 + 30) x 2 x (1 + 1), section 4.5
        }

        [TestCaseSource(nameof(Cases))]
        public void ExplicitControllerOutcomes(string id, string pipText, string colors, long expectedScore,
            int capacity, int permanentSum, bool equipped, string expectedPips, string expectedColors)
        {
            int[] pips = pipText.Split(',').Select(int.Parse).ToArray();
            var snapshot = new SubmissionSnapshot
            {
                configVersion = config.configVersion,
                capacity = capacity,
                equippedControllerIds = equipped ? new[] { id } : Array.Empty<string>(),
                dice = pips.Select((p, i) => new SubmissionDie
                {
                    dieId = "D" + (i + 1).ToString("D3"),
                    faceId = "F01",
                    currentPip = p,
                    currentColor = colors[i] == 'R' ? "red" : "blue",
                    permanentSixFaceSum = permanentSum
                }).ToArray()
            };
            string before = JsonUtility.ToJson(snapshot);
            ScoreBreakdown actual = ScoreCalculator.Evaluate(snapshot, config);
            Assert.That(actual.score, Is.EqualTo(expectedScore.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (expectedPips != null) CollectionAssert.AreEqual(expectedPips.Split(',').Select(int.Parse), actual.effectivePips);
            if (expectedColors != null) CollectionAssert.AreEqual(expectedColors.Select(c => c == 'R' ? "red" : "blue"), actual.effectiveColors);
            Assert.That(JsonUtility.ToJson(snapshot), Is.EqualTo(before));
        }

        // No die rolls are left. RULES_DELTA 2: at level 0, pair is x2.5, scatter x1, blue adds 1 to H and red adds 1.5.
        private static TestCaseData Copies(string id, int copies, string label, string pips, string colors, long score, int capacity = 5, string expectedPips = null, string expectedColors = null)
            => new TestCaseData(id, copies, pips, colors, score, capacity, expectedPips, expectedColors).SetName("CONTENT-DUP-" + id + "x" + copies + "-" + label);
        public static IEnumerable DuplicateCases()
        {
            // Multipliers multiply per copy: 5 x (1 + 1) x 3 x 3.
            yield return Copies("C02", 2, "multiplier-per-copy", "2,3", "BB", 90);
            // Per-die adds add per copy: floor((1 + 15 + 15) x (1 + 1.5)).
            yield return Copies("C10", 2, "die-add-per-copy", "1", "R", 77);
            // C27 adds 4 on each die of the pair, per copy (v12 RULES_DELTA 3.1; T-234): (2 + 2 + 8 + 8) x (2.5 + 1).
            yield return Copies("C27", 2, "base-add-per-copy", "2,2", "BB", 70);
            // C64 retriggers twice per copy: 6 x (1 + 2 + 2) x (1 + 1).
            yield return Copies("C64", 2, "retrigger-per-copy", "6", "B", 60);
            // The middle die counts 1 + 2 + 2 times: (1 + 2 x 5 + 3) x (1 + 1).
            yield return Copies("C109", 2, "middle-retrigger-per-copy", "1,2,3", "BBB", 28);
            // C84 starts at +3 per source (section 4.1): 6 x (2.5 + 1 + 3 + 3).
            yield return Copies("C84", 2, "hand-add-per-copy", "3,3", "BB", 57);
            // Each C20 source adds 30 and a retrigger (section 4.5): 1 + 2 + 3 + 4 + (6 + 30 + 30) x 3.
            yield return Copies("C20", 2, "slot-add-per-copy", "1,2,3,4,6", "RBBRB", 208);
            // Each C47 adds 4 x 0.6 and multiplies by 1.05^4: floor(2 x (1 + 1) x (1 + 9.6) x 1.05^16).
            yield return Copies("C47", 4, "count-multiplier-per-copy", "2", "B", 92);
            // The pip switch applies once: 4 x 2.5, mixed colours.
            yield return Copies("C12", 2, "switch-applies-once", "1,2", "RB", 10, expectedPips: "2,2");
            // The colour switch applies once, but both copies retrigger the first die: (4 x 3 + 4) x 2.5.
            yield return Copies("C03", 2, "switch-applies-once", "4,4", "BB", 40, expectedColors: "RB");
            // The extra red die counts once: 8 x (2.5 + 1.5) x 2 (red group 2 + 1 = 3).
            yield return Copies("C146", 2, "red-bonus-applies-once", "4,4", "RR", 64);
        }

        [TestCaseSource(nameof(DuplicateCases))]
        public void SeveralCopiesOfOneCardStackPerCopyOrApplyOnce(string id, int copies, string pipText, string colors, long expectedScore,
            int capacity, string expectedPips, string expectedColors)
        {
            int[] pips = pipText.Split(',').Select(int.Parse).ToArray();
            var snapshot = new SubmissionSnapshot
            {
                configVersion = config.configVersion, capacity = capacity,
                equippedControllers = Enumerable.Range(1, copies).Select(i => new ControllerInstance { definitionId = id, instanceId = "copy-" + i, acquiredSerial = i }).ToArray(),
                dice = pips.Select((p, i) => new SubmissionDie { dieId = "D" + (i + 1).ToString("D3"), faceId = "F01", currentPip = p, currentColor = colors[i] == 'R' ? "red" : "blue", permanentSixFaceSum = 21 }).ToArray()
            };
            ScoreBreakdown actual = ScoreCalculator.Evaluate(snapshot, config);
            Assert.That(actual.score, Is.EqualTo(expectedScore.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(actual.triggeredSourceIds, Is.EqualTo(Enumerable.Range(1, copies).Select(i => "copy-" + i)), "every copy is its own triggered source");
            if (expectedPips != null) CollectionAssert.AreEqual(expectedPips.Split(',').Select(int.Parse), actual.effectivePips);
            if (expectedColors != null) CollectionAssert.AreEqual(expectedColors.Select(c => c == 'R' ? "red" : "blue"), actual.effectiveColors);
            Assert.That(ScoreExplanation.Build(snapshot, actual, config).global.Last().after, Is.EqualTo(actual.score), "the explanation attributes every copy");
        }

        [Test]
        public void CopiesKeepTheirOwnGrowthColourRandomOutcomeAndGoldBudget()
        {
            Func<int, string, SubmissionSnapshot> one = (pip, color) => new SubmissionSnapshot
            {
                configVersion = config.configVersion, capacity = 5,
                dice = new[] { new SubmissionDie { dieId = "D001", faceId = "F01", currentPip = pip, currentColor = color, permanentSixFaceSum = 21 } }
            };
            Func<string, int, ControllerInstance> card = (id, i) => new ControllerInstance { definitionId = id, instanceId = id + "-" + i, acquiredSerial = i };
            // Growth is per instance: C54 starts at x1.25 and one copy has grown 0.1.
            // RULES_DELTA 2: floor(2 x (1 + 1) x 1.35 x 1.25) = 6.
            var grown = one(2, "blue"); var a = card("C54", 1); a.state.growth = 10; grown.equippedControllers = new[] { a, card("C54", 2) };
            var g = ScoreCalculator.Evaluate(grown, config);
            Assert.That(g.score, Is.EqualTo("6")); Assert.That(g.multiplierFactors.Select(f => f.numerator + "/" + f.denominator), Is.EqualTo(new[] { "27/20", "5/4" }));
            // Each C45 multiplies the dice of its own colour: red 4 x 3 and blue 4 x 3, then a pair in mixed colours: 24 x 2.5 = 60.
            var colours = new SubmissionSnapshot { configVersion = config.configVersion, capacity = 5,
                dice = new[] { new SubmissionDie { dieId = "D001", faceId = "F01", currentPip = 4, currentColor = "red", permanentSixFaceSum = 21 }, new SubmissionDie { dieId = "D002", faceId = "F01", currentPip = 4, currentColor = "blue", permanentSixFaceSum = 21 } } };
            var red = card("C45", 1); red.state.activeColor = "red"; var blue = card("C45", 2); blue.state.activeColor = "blue";
            colours.equippedControllers = new[] { red, blue }; Assert.That(ScoreCalculator.Evaluate(colours, config).score, Is.EqualTo("60"));
            // Both red: the red die is multiplied twice (4 x 9 = 36), the blue one stays 4: (36 + 4) x 2.5 = 100.
            blue.state.activeColor = "red"; colours.equippedControllers = new[] { red, blue }; Assert.That(ScoreCalculator.Evaluate(colours, config).score, Is.EqualTo("100"));
            // Each real C53 has its own frozen outcome: x2 and x3 on a blue 2: 2 x (1 + 1) x 2 x 3 = 24.
            var random = one(2, "blue"); random.equippedControllers = new[] { card("C53", 1), card("C53", 2) };
            random.resolvedRandomChoices = new[] { new RandomMultiplierChoice { ownerInstanceId = "C53-1", units2 = 4 }, new RandomMultiplierChoice { ownerInstanceId = "C53-2", units2 = 6 } };
            Assert.That(ScoreCalculator.Evaluate(random, config).score, Is.EqualTo("24"));
            // C138 copies share the frozen wallet left to right. At 2 gold per x2.5, 3 gold pays for one
            // (2 x (1 + 1) x 2.5 = 10), and 4 gold pays for both (2 x (1 + 1) x 2.5^2 = 25).
            var spend = one(2, "blue"); spend.equippedControllers = new[] { card("C138", 1), card("C138", 2) };
            spend.wallet = 3; var five = ScoreCalculator.Evaluate(spend, config); Assert.That(five.score, Is.EqualTo("10")); Assert.That(five.afterScorePlan.goldSpent, Is.EqualTo(2));
            spend.wallet = 4; var six = ScoreCalculator.Evaluate(spend, config); Assert.That(six.score, Is.EqualTo("25")); Assert.That(six.afterScorePlan.goldSpent, Is.EqualTo(4));
            // After-score growth is planned for each instance: C55 grows by 3 points per submission.
            var plan = one(2, "blue"); plan.equippedControllers = new[] { card("C55", 1), card("C55", 2) };
            Assert.That(ScoreCalculator.Evaluate(plan, config).afterScorePlan.growthChanges.Select(c => c.ownerInstanceId + ":" + c.delta), Is.EqualTo(new[] { "C55-1:3", "C55-2:3" }));
        }
    }
}
