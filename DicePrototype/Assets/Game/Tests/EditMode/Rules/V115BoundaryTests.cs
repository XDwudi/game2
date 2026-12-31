using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    public sealed class V115BoundaryTests
    {
        private GameConfig cfg;

        [SetUp]
        public void ReadConfig()
        {
            string path = Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json");
            string json = File.ReadAllText(path);
            GameConfig.ValidateJson(json);
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json));
            cfg.Validate();
        }

        private static ControllerInstance Card(string id, int serial = 1) => new ControllerInstance
        {
            definitionId = id, instanceId = "c" + serial, acquiredSerial = serial, enchantmentId = "none"
        };

        // Tokens use a pip and colour, e.g. 4B. All levels are 0, with zero spare rolls and no enchanted or gold faces.
        private SubmissionSnapshot Hand(string dice, params ControllerInstance[] cards)
        {
            var tokens = dice.Split(',');
            int capacity = System.Math.Max(5, tokens.Length);
            return new SubmissionSnapshot
            {
                configVersion = cfg.configVersion, stageKind = "normal", modifierId = "",
                capacity = capacity, permanentDiceCount = capacity, ordinaryControllerSlots = 5,
                rollsUsed = 3, submissionsRemainingBefore = 3, equippedControllers = cards,
                dice = tokens.Select((token, index) =>
                {
                    int pip = token[0] - '0';
                    string color = token[1] == 'R' ? "red" : "blue";
                    var die = DiceFactory.CreateStandard(cfg, index + 1);
                    var face = die.faces.Single(f => f.permanentPip == pip);
                    face.baseColor = color;
                    return new SubmissionDie
                    {
                        dieId = die.dieId, faceId = face.faceId, currentPip = pip, currentColor = color,
                        permanentFacesCopy = die.faces, permanentSixFaceSum = 21, lifetime = "permanent"
                    };
                }).ToArray()
            };
        }

        [Test]
        public void V115_C03_AlreadyRedFirstDieStillRetriggers()
        {
            // §4.5: an already-red 4 still repeats once. §2: (4 × 2) × (1 + 1.5) = 20.
            var b = ScoreCalculator.Evaluate(Hand("4R", Card("C03")), cfg);
            Assert.That(b.score, Is.EqualTo("20"));
            Assert.That(b.effectiveColors, Is.EqualTo(new[] { "red" }));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 1 }));
            Assert.That(b.retriggerEntries.Single().abilityId, Is.EqualTo("C03"));
        }

        [TestCase("2B", 6, "8", 200, "16")]
        [TestCase("1B,2B,3B,4B,5B,6B", 36, "57", 1100, "627")]
        public void V115_C06_DistinctPipCountAtItsLimits(string dice, int add, string baseTotal, int hand, string score)
        {
            // v12 3.1 (T-234): one distinct pip adds 6, so (2 + 6) × (1 + 1) = 16.
            // Six distinct pips add 6 × 6 = 36, so (21 + 36) × (10 + 1) = 627.
            var b = ScoreCalculator.Evaluate(Hand(dice, Card("C06")), cfg);
            Assert.That(b.score, Is.EqualTo(score));
            Assert.That(b.baseTotal, Is.EqualTo(baseTotal));
            Assert.That(b.totalHandMult100, Is.EqualTo(hand));
            // v1.2 (RULES_DELTA 3.1; T-211): 6 on the leftmost die of each pip, and nothing on the whole hand.
            Assert.That(b.controllerBaseAdds, Is.Empty); Assert.That(b.triggeredSourceIds.Length, Is.EqualTo(1));
            Assert.That(b.pipContributions.Select((c, i) => (int)c - b.effectivePips[i]), Is.All.EqualTo(6)); Assert.That((int)b.pipContributions.Sum() - b.effectivePips.Sum(), Is.EqualTo(add));
        }

        [Test]
        public void V115_C14_AOneDieOddHandQualifies()
        {
            // §4.3 and §6.2: one blue 3 is all odd. 3 × (1 + 1) × (1 + 4) = 30, then +0.20 growth.
            var b = ScoreCalculator.Evaluate(Hand("3B", Card("C14")), cfg);
            Assert.That(b.score, Is.EqualTo("30"));
            Assert.That(b.additiveEntries.Single().amount100, Is.EqualTo(400));
            Assert.That(b.afterScorePlan.growthChanges.Single().delta, Is.EqualTo(20));
        }

        [Test]
        public void V115_C24_RedOneTurnedIntoTwoGetsNeitherRedFourGroupingNorTenPoints()
        {
            // Signed C24 text: C12 turns the red 1 into a red 2 before grouping and per-die adds. The two red 4s
            // form a group of two (×1), and the mixed-colour hand scores (2 + 4 + 4 + 6) × 2.5 = 40.
            var b = ScoreCalculator.Evaluate(Hand("1R,4R,4R,6B", Card("C12"), Card("C24", 2)), cfg);
            Assert.That(b.score, Is.EqualTo("40"));
            Assert.That(b.effectivePips, Is.EqualTo(new[] { 2, 4, 4, 6 }));
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 2, 4, 4, 6 }));
            Assert.That(b.redValue, Is.EqualTo(4));
            Assert.That(b.redCount, Is.EqualTo(2));
        }

        [Test]
        public void V115_C60_GrowthHalfReadsOnlyHalfOfTheEarnedPart()
        {
            // §6.1 and signed C60 text: B35 halves 31 earned hundredths to 15. The initial +1 remains whole.
            // One blue 6 scores floor(6 × (1 + 1) × (1 + 1.15)) = 25. The scoring plan adds no C60 growth.
            var card = Card("C60");
            card.state.growth = 31;
            var hand = Hand("6B", card);
            hand.stageKind = "boss";
            hand.modifierId = "B35";
            var b = ScoreCalculator.Evaluate(hand, cfg);
            Assert.That(b.score, Is.EqualTo("25"));
            var entry = b.additiveEntries.Single();
            Assert.That(entry.abilityId, Is.EqualTo("C60"));
            Assert.That(entry.amount100, Is.EqualTo(115));
            Assert.That(b.afterScorePlan.growthChanges, Is.Empty);
            Assert.That(card.state.growth, Is.EqualTo(31));
        }

        [Test]
        public void V115_C65_TheOnlyDieIsAlsoTheLastDie()
        {
            // §4.5: the sole blue 4 repeats three times. Its four contributions score (4 × 4) × (1 + 1) = 32.
            var b = ScoreCalculator.Evaluate(Hand("4B", Card("C65")), cfg);
            Assert.That(b.score, Is.EqualTo("32"));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 3 }));
            Assert.That(b.pipSum, Is.EqualTo("16"));
        }

        [Test]
        public void V115_C80_OneOneCanPairWithOnlyTheLeftmostSix()
        {
            // §4.5 and R-09: 1,6,6 makes one pair adding 30. Repeat the 1 and left 6 only.
            // (1 × 2 + 6 × 2 + 6 + 30) × (2.5 + 1) = 175.
            var b = ScoreCalculator.Evaluate(Hand("1B,6B,6B", Card("C80")), cfg);
            Assert.That(b.score, Is.EqualTo("175"));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 1, 1, 0 }));
            Assert.That(b.pipSum, Is.EqualTo("20"));
            Assert.That(b.baseTotal, Is.EqualTo("50"));
        }

        [Test]
        public void V115_C82_FourOfOnePipAndTwoOfAnotherStillContainAFullHouse()
        {
            // §4.2 and signed C82 text: 4 ≥ 3 and 2 ≥ 2, so C82 multiplies by 4 even with quads as the primary hand.
            // §2: (4 × 3 + 2 × 5) × (8 + 1) × 4 = 792.
            var b = ScoreCalculator.Evaluate(Hand("3B,3B,3B,3B,5B,5B", Card("C82")), cfg);
            Assert.That(b.score, Is.EqualTo("792"));
            Assert.That(b.primaryHandId, Is.EqualTo("quads"));
            Assert.That(b.totalHandMult100, Is.EqualTo(900));
            var factor = b.multiplierFactors.Single();
            Assert.That(factor.abilityId, Is.EqualTo("C82"));
            Assert.That(factor.numerator + "/" + factor.denominator, Is.EqualTo("4/1"));
        }

        [Test]
        public void V115_C83_FourPipsJustMeetOneSimpleStraightsLimit()
        {
            // §3.1, §4.1 and §6.2: one C29 lowers the limit to 4. (1+2+3+4) × (10+1+20) = 310,
            // then C83 grows by 1.50 for the next submission.
            var b = ScoreCalculator.Evaluate(Hand("1B,2B,3B,4B", Card("C29"), Card("C83", 2)), cfg);
            Assert.That(b.score, Is.EqualTo("310"));
            Assert.That(b.straightRequiredLength, Is.EqualTo(4));
            Assert.That(b.straightRunLength, Is.EqualTo(4));
            Assert.That(b.handMultAdd100, Is.EqualTo(2000));
            var growth = b.afterScorePlan.growthChanges.Single();
            Assert.That(growth.abilityId, Is.EqualTo("C83"));
            Assert.That(growth.delta, Is.EqualTo(150));
        }

        [Test]
        public void V115_C92_FiveBlueFacesAndOneHiddenRedFaceDoNotQualify()
        {
            // §4.5: the hidden red face breaks the six-face condition. No +15 or retrigger, so 5 × (1 + 1) = 10.
            var hand = Hand("5B", Card("C92"));
            foreach (var face in hand.dice[0].permanentFacesCopy)
                face.baseColor = face.permanentPip == 1 ? "red" : "blue";
            var b = ScoreCalculator.Evaluate(hand, cfg);
            Assert.That(b.score, Is.EqualTo("10"));
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 5 }));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 0 }));
            Assert.That(b.triggeredControllerIds, Does.Not.Contain("C92"));
        }

        [Test]
        public void V115_C105_AHandWithOnlyRedIsMissingTheRequiredBlueDie()
        {
            // Signed C105 text requires red and blue. A single red 4 has no +5, so 4 × (1 + 1.5) = 10.
            var b = ScoreCalculator.Evaluate(Hand("4R", Card("C105")), cfg);
            Assert.That(b.score, Is.EqualTo("10"));
            Assert.That(b.additiveEntries, Is.Empty);
            Assert.That(b.triggeredControllerIds, Does.Not.Contain("C105"));
        }

        [Test]
        public void V115_C137_MimicSharesTheRealCardsStarPip()
        {
            // §4.4 and signed C137 text: both sources choose only the 4; each adds 1 (v12 3.4; T-234). (4 × 3 + 1) × 1 × (1+1+1) = 39.
            var star = Card("C137", 2);
            star.state.starPip = 4;
            var b = ScoreCalculator.Evaluate(Hand("4B,1R", Card("C41"), star), cfg);
            Assert.That(b.score, Is.EqualTo("39"));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 2, 0 }));
            Assert.That(b.additiveEntries.Select(e => e.emitterId), Is.EqualTo(new[] { "c1", "c2" }));
            Assert.That(b.additiveEntries.Select(e => e.stateOwnerId), Is.EqualTo(new[] { "c2", "c2" }));
            Assert.That(b.additiveEntries.Select(e => e.amount100), Is.EqualTo(new long[] { 100, 100 }));
        }

        [Test]
        public void V115_C142_ShortStraightRetriggersOnlyTheLeftmostDieForEachPip()
        {
            // §3 and R-03: C29 permits 1–4, and only the left 2 repeats. §2 and §4.2:
            // (1×2 + 2×2 + 2 + 3×2 + 4×2) × (2.5 + 10 + 1) × 2 = 594.
            var b = ScoreCalculator.Evaluate(Hand("1B,2B,2B,3B,4B", Card("C29"), Card("C142", 2)), cfg);
            Assert.That(b.score, Is.EqualTo("594"));
            Assert.That(b.straightRequiredLength, Is.EqualTo(4));
            Assert.That(b.straightRunLength, Is.EqualTo(4));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 1, 1, 0, 1, 1 }));
            var factor = b.multiplierFactors.Single();
            Assert.That(factor.abilityId, Is.EqualTo("C142"));
            Assert.That(factor.numerator + "/" + factor.denominator, Is.EqualTo("2/1"));
        }

        [Test]
        public void V115_C144_OneOddPrintedPipBecomesAnAllEvenHand()
        {
            // Effective pips and §4.3: C12 turns one red 1 into an even 2. 2 × (1 + 1.5) × (1 + 4) = 25,
            // followed by +0.20 growth for C144.
            var b = ScoreCalculator.Evaluate(Hand("1R", Card("C12"), Card("C144", 2)), cfg);
            Assert.That(b.score, Is.EqualTo("25"));
            Assert.That(b.effectivePips, Is.EqualTo(new[] { 2 }));
            Assert.That(b.additiveEntries.Single().amount100, Is.EqualTo(400));
            Assert.That(b.afterScorePlan.growthChanges.Single().delta, Is.EqualTo(20));
        }

        [Test]
        public void V115_C153_TheSecondSubmissionNoLongerQualifies()
        {
            // §4.3: exactly one earlier submission rules out the +7 and +0.50 growth. 5 × (1 + 1) = 10.
            var hand = Hand("5B", Card("C153"));
            hand.submissionOrdinalBefore = 1;
            hand.submissionsRemainingBefore = 2;
            var b = ScoreCalculator.Evaluate(hand, cfg);
            Assert.That(b.score, Is.EqualTo("10"));
            Assert.That(b.additiveEntries, Is.Empty);
            Assert.That(b.afterScorePlan.growthChanges, Is.Empty);
        }

        [Test]
        public void V115_C158_NoRetriggersMeansAnIdentityFactor()
        {
            // §4.2 and v1.1.3 §6.1: n=0 gives 1.12^0=1 and no factor row. 4 × (1 + 1) = 8.
            var b = ScoreCalculator.Evaluate(Hand("4B", Card("C158")), cfg);
            Assert.That(b.score, Is.EqualTo("8"));
            Assert.That(b.retriggerEvents, Is.Zero);
            Assert.That(b.triggeredControllerIds, Does.Contain("C158"));
            Assert.That(b.multiplierFactors, Is.Empty);
        }

        [Test]
        public void V115_C158_RetriggersOfASealedDieDoNotCount()
        {
            // §4.7 and v1.1.2 §4.1: B05 seals the higher 6, so all three C65 retriggers contribute zero.
            // n=0 gives 1.12^0=1, and the other die contributes 4 × (1 + 1) = 8.
            var hand = Hand("4B,6B", Card("C65"), Card("C158", 2));
            hand.stageKind = "boss";
            hand.modifierId = "B05";
            var b = ScoreCalculator.Evaluate(hand, cfg);
            Assert.That(b.score, Is.EqualTo("8"));
            Assert.That(b.sealedDice, Is.EqualTo(new[] { false, true }));
            Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 0, 3 }));
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 4, 0 }));
            Assert.That(b.retriggerEvents, Is.Zero);
            Assert.That(b.multiplierFactors, Is.Empty);
        }
    }
}
