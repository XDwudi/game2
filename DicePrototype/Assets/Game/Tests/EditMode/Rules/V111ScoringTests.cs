using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.1 rules-layer examples of docs/specs/v111/RULES_DELTA.md sections 2-7 and 10, worked out by hand from the
    // rule text. Every expected value is derived in the comment next to it; none is copied from the scorer's output.
    //
    // Fixture conventions. Dice are written "4Rg,1Bx": pip, effective colour (R red, B blue), then g = gold face up,
    // x = glass die. RULES_DELTA 2: level 0 unless stated (scatter x1, pair x2.5, two pair x4, trips x5, quads x8,
    // straight x10, blue adds 1 to H, red adds 1.5). No rolls left (no unused-roll bonus), capacity 5 (or the number
    // of dice when larger), 5 ordinary slots, 5 permanent dice, 3 rolls used, 3 submissions left, empty wallet.
    // Red group: 0-2 dice x1, 3 x2, 4 x3, 5 x4.5, 6 x6, 7 x8, 8 and more x11.
    public sealed class V111ScoringTests
    {
        private GameConfig cfg;
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        [SetUp]
        public void Setup()
        {
            string json = File.ReadAllText(DataPath("P0Config.json")); GameConfig.ValidateJson(json);
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json)); cfg.Validate();
        }

        private static ControllerInstance Card(string id, int serial, string enchant = "none")
            => new ControllerInstance { definitionId = id, instanceId = "c" + serial, acquiredSerial = serial, enchantmentId = enchant };
        private static ControllerInstance[] Cards(params string[] ids) => ids.Select((id, i) => Card(id, i + 1)).ToArray();

        /// <summary>A standard die (faces F01-F06 = 1-6) lying on the face of the given pip, with that face's colour
        /// and gold flag set from the token.</summary>
        private SubmissionDie Die(int index, string token)
        {
            int pip = token[0] - '0'; string color = token[1] == 'R' ? "red" : "blue"; string flags = token.Substring(2);
            var faces = DiceFactory.CreateStandard(cfg, 1).faces; var up = faces.Single(f => f.permanentPip == pip);
            up.baseColor = color; up.isGold = flags.Contains("g");
            return new SubmissionDie { dieId = "d" + index, faceId = up.faceId, currentPip = pip, currentColor = color, isGold = up.isGold, isGlass = flags.Contains("x"), permanentSixFaceSum = 21, permanentFacesCopy = faces, lifetime = "permanent" };
        }
        /// <summary>extra is "key=value;key=value": wallet, pool (dice joined by +), rolls (left), rollsUsed, ordinal,
        /// slots, perm, left (submissions left before this one), cap, stage, boss, inv, prev, score, target.</summary>
        private SubmissionSnapshot Snap(string dice, string extra, params ControllerInstance[] cards)
        {
            var tokens = dice.Split(',');
            var s = new SubmissionSnapshot
            {
                configVersion = cfg.configVersion, capacity = Math.Max(5, tokens.Length), rollsRemaining = 0, rollsUsed = 3, submissionsRemainingBefore = 3,
                permanentDiceCount = 5, ordinaryControllerSlots = 5, stageKind = "normal", modifierId = "", equippedControllers = cards,
                dice = tokens.Select((t, i) => Die(i, t)).ToArray()
            };
            foreach (string pair in (extra ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string key = pair.Substring(0, pair.IndexOf('=')), value = pair.Substring(pair.IndexOf('=') + 1);
                switch (key)
                {
                    case "wallet": s.wallet = long.Parse(value); break;
                    case "pool": s.poolDice = value.Split('+').Select((t, i) => new PoolDie { dieId = "p" + i, faceId = "F0" + t[0], currentPip = t[0] - '0', currentColor = t[1] == 'R' ? "red" : "blue" }).ToArray(); break;
                    case "rolls": s.rollsRemaining = int.Parse(value); break;
                    case "rollsUsed": s.rollsUsed = int.Parse(value); break;
                    case "ordinal": s.submissionOrdinalBefore = int.Parse(value); break;
                    case "slots": s.ordinaryControllerSlots = int.Parse(value); break;
                    case "perm": s.permanentDiceCount = int.Parse(value); break;
                    case "left": s.submissionsRemainingBefore = int.Parse(value); break;
                    case "cap": s.capacity = int.Parse(value); break;
                    case "stage": s.stageKind = value; break;
                    case "boss": s.modifierId = value; break;
                    case "inv": s.inventoryCount = int.Parse(value); break;
                    case "prev": s.previousPrimaryHandId = value; break;
                    case "score": s.stageScoreBefore = value; break;
                    case "target": s.stageTarget = value; break;
                    default: throw new ArgumentException("Unknown fixture key " + key);
                }
            }
            return s;
        }
        private ScoreBreakdown Score(SubmissionSnapshot s)
        {
            string before = JsonUtility.ToJson(s);
            var result = ScoreCalculator.Evaluate(s, cfg);
            Assert.That(JsonUtility.ToJson(s), Is.EqualTo(before), "scoring must not change its input");
            // The explanation rebuilds every number and throws on any mismatch.
            Assert.That(ScoreExplanation.Build(s, result, cfg).global.Last().after, Is.EqualTo(result.score));
            return result;
        }
        private static string[] Entries(ScoreBreakdown b) => b.additiveEntries.Select(e => e.kind + ":" + e.abilityId + ":" + (e.emitterId ?? "-") + ":" + e.dieIndex + ":" + e.amount100).ToArray();
        private static string[] Factors(ScoreBreakdown b) => b.multiplierFactors.Select(f => f.abilityId + "=" + f.numerator + "/" + f.denominator).ToArray();

        // ---- Section 2: the ten steps and the additive zone ----

        [Test]
        public void V115_AdditiveZone_Scores3200AndARetriggerOnlyChangesTheBase()
        {
            // RULES_DELTA 2 and 4.4: two pair x4; mixed colours; three red dice merged by C25 give x2.
            // A = gold 0.5 + C46 2 + C105 5 + enchantment 1.5 = 9.
            // v1.2 (RULES_DELTA 3.2; T-212): C105 scores the rightmost red and the leftmost blue die again, B = 20 + 6 + 6 = 32.
            // C09 x2.5, boss FirstHalf x1/2: 32 x 4 x 2 x 10 x 2.5 x 0.5 = 3200.
            var cards = new[] { Card("C25", 1), Card("C46", 2, "mult2"), Card("C105", 3), Card("C09", 4) };
            var b = Score(Snap("4Rg,4R,6R,6B", "boss=B26", cards));
            Assert.That(b.baseTotal, Is.EqualTo("32")); Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 0, 0, 1, 1 })); Assert.That(b.totalHandMult100, Is.EqualTo(400)); Assert.That(b.redMult100, Is.EqualTo(200));
            Assert.That(b.colorId, Is.Null); Assert.That(b.colorAdd100, Is.Zero);
            Assert.That(Entries(b), Is.EqualTo(new[] { "gold:U06:-:0:50", "controller:C46:c2:-1:200", "controller:C105:c3:-1:500", "enchantment:mult2:c2:-1:150" }));
            Assert.That(b.additiveTotal100, Is.EqualTo(900)); Assert.That(b.enchantAdditiveCount, Is.EqualTo(1));
            Assert.That(Factors(b), Is.EqualTo(new[] { "C09=5/2" }));
            Assert.That(b.globalFactors.Select(f => f.numerator + "/" + f.denominator), Is.EqualTo(new[] { "1/2" }));
            Assert.That(b.score, Is.EqualTo("3200"));
            // C64 counts the first die (contribution 4) twice more: B = 32 + 8, A still 9.
            // 40 x 4 x 2 x 10 x 2.5 x 0.5 = 4000.
            var again = Score(Snap("4Rg,4R,6R,6B", "boss=B26", cards.Concat(new[] { Card("C64", 5) }).ToArray()));
            Assert.That(again.baseTotal, Is.EqualTo("40")); Assert.That(again.additiveTotal100, Is.EqualTo(900)); Assert.That(again.score, Is.EqualTo("4000"));
        }

        [Test]
        public void V111_HandHalf_FloorsTheHundredthsOfTheHandMultiplier()
        {
            // RULES_DELTA 2.3, 4.1 and 7: level 1 pair 3.5 + C84 (3 + 0.01 grown) = 6.51.
            // Base 6 + 6 + C44 (94 x 2) = 200. Halve H in hundredths: floor(651 / 2) = 325.
            // 200 x 3.25 = 650. Exact halving would give 651.
            var c84 = Card("C84", 2); c84.state.growth = 1;
            var s = Snap("6B,6R", "wallet=94;boss=B19", Card("C44", 1), c84); s.handLevels = new[] { new HandLevel { handId = "pair", level = 1 } };
            var b = Score(s);
            Assert.That(b.baseTotal, Is.EqualTo("200")); Assert.That(b.handMultBeforeModifier100, Is.EqualTo(651)); Assert.That(b.totalHandMult100, Is.EqualTo(325));
            Assert.That(b.score, Is.EqualTo("650"));
        }

        [Test]
        public void V111_GoldFace_AddsHalfPerSubmittedFaceAndNoLongerDoublesTheDie()
        {
            // Section 7.2: two gold faces give +1; with C89 the score is also x1.3 per gold face = x1.69.
            // RULES_DELTA 2: B = 2 + 3, H = scatter 1 + blue 1, A = gold 0.5 + 0.5.
            // 5 x 2 x 2 x 1.69 = 169/5 = 33.8; floor = 33.
            var b = Score(Snap("2Bg,3Bg", "", Card("C89", 1)));
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 2, 3 }));
            Assert.That(Entries(b), Is.EqualTo(new[] { "gold:U06:-:0:50", "gold:U06:-:1:50" }));
            Assert.That(Factors(b), Is.EqualTo(new[] { "C89=169/100" }));
            Assert.That(b.scoreNumerator, Is.EqualTo("169")); Assert.That(b.scoreDenominator, Is.EqualTo("5")); Assert.That(b.score, Is.EqualTo("33"));
        }

        [Test]
        public void V115_GoldFace_StaysInTheAdditiveZoneUnderBaseAddHalfAndOnASealedDie()
        {
            // B39 (BaseAddHalf) leaves gold in A. RULES_DELTA 2 and 7: 2 x (1 + 1) x (1 + 0.5) = 6.
            var baseHalf = Score(Snap("2Bg", "boss=B39"));
            Assert.That(baseHalf.additiveTotal100, Is.EqualTo(50)); Assert.That(baseHalf.score, Is.EqualTo("6"));
            // B05 (SealHighest) seals the only die. The gold bonus survives: 0 x (1 + 1) x (1 + 0.5) = 0.
            var sealedDie = Score(Snap("2Bg", "boss=B05"));
            Assert.That(sealedDie.pipContributions, Is.EqualTo(new long[] { 0 })); Assert.That(sealedDie.additiveTotal100, Is.EqualTo(50)); Assert.That(sealedDie.score, Is.EqualTo("0"));
        }

        [Test]
        public void V111_Enchantments_BaseAdds15AndScoreAdds150UnlessSilenced()
        {
            // C50 adds 10 to the base (v12 3.1; T-234): 2 + 3 + 10 = 15; mixed colours. Score enchantment +1.5: 15 x 2.5 = 37.5 -> 37.
            var scoreEnchant = Score(Snap("2B,3R", "", Card("C50", 1, "mult2")));
            Assert.That(Entries(scoreEnchant), Is.EqualTo(new[] { "enchantment:mult2:c1:-1:150" })); Assert.That(scoreEnchant.enchantAdditiveCount, Is.EqualTo(1)); Assert.That(scoreEnchant.score, Is.EqualTo("37"));
            // EnchantSilence (B06): the card still triggers, its enchantment gives nothing: 15.
            var silenced = Score(Snap("2B,3R", "boss=B06", Card("C50", 1, "mult2")));
            Assert.That(silenced.triggeredSourceIds, Is.EqualTo(new[] { "c1" })); Assert.That(silenced.additiveEntries, Is.Empty); Assert.That(silenced.enchantAdditiveCount, Is.Zero); Assert.That(silenced.score, Is.EqualTo("15"));
            // Base enchantment: 15 + 15 = 30.
            var baseEnchant = Score(Snap("2B,3R", "", Card("C50", 1, "base10")));
            Assert.That(baseEnchant.enchantBaseAdd, Is.EqualTo(15)); Assert.That(baseEnchant.enchantBaseCount, Is.EqualTo(1)); Assert.That(baseEnchant.score, Is.EqualTo("30"));
            // A card that does not trigger does not fire its enchantment: C149 needs exactly one die.
            var idle = Score(Snap("2B,3R", "", Card("C149", 1, "mult2")));
            Assert.That(idle.triggeredSourceIds, Is.Empty); Assert.That(idle.additiveEntries, Is.Empty); Assert.That(idle.score, Is.EqualTo("5"));
        }

        [Test]
        public void V111_C49_TwoCopiesAddPerFiveOrHalveTwiceWithoutAFive()
        {
            // Two 5s, two cards: each adds 2 x 1.5 = 3. v1.2 (RULES_DELTA 3.2; T-212): each also scores every 5 once more,
            // so a 5 counts three times: 30 x (2.5 + 1) x (1 + 6) = 735.
            var fives = Score(Snap("5B,5B", "", Cards("C49", "C49")));
            Assert.That(Entries(fives), Is.EqualTo(new[] { "controller:C49:c1:-1:300", "controller:C49:c2:-1:300" }));
            Assert.That(fives.pipRetriggers, Is.EqualTo(new[] { 2, 2 })); Assert.That(fives.multiplierFactors, Is.Empty); Assert.That(fives.score, Is.EqualTo("735"));
            // No 5: both cards still trigger, each halves. floor(5 x (1 + 1) x 1/4) = 2.
            var none = Score(Snap("2B,3B", "", Cards("C49", "C49")));
            Assert.That(none.triggeredSourceIds, Is.EqualTo(new[] { "c1", "c2" })); Assert.That(Factors(none), Is.EqualTo(new[] { "C49=1/2", "C49=1/2" }));
            Assert.That(none.controllerMultiplierNumerator + "/" + none.controllerMultiplierDenominator, Is.EqualTo("1/4")); Assert.That(none.score, Is.EqualTo("2"));
        }

        [Test]
        public void V111_Score_SpecSection14WorkedExample()
        {
            // RULES_DELTA 2: H = quads 8 + red 1.5. Red group of four 4s x3. B = 17. A = two gold faces x 0.5.
            // C155 x2, C149 is idle on five dice, C53 ticket 3 = x1.5.
            // 17 x 9.5 x 3 x 2 x 2 x 1.5 = 2907; floor(2907 / 2) = 1453 with FirstHalf.
            var s = Snap("4Rg,4Rg,4R,4R,1R", "", Cards("C155", "C149", "C53"));
            s.resolvedRandomChoices = new[] { new RandomMultiplierChoice { ownerInstanceId = "c3", units2 = 3 } };
            var b = Score(s);
            Assert.That(b.baseTotal, Is.EqualTo("17")); Assert.That(b.totalHandMult100, Is.EqualTo(950)); Assert.That(b.redMult100, Is.EqualTo(300)); Assert.That(b.additiveTotal100, Is.EqualTo(100));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1", "c3" })); Assert.That(Factors(b), Is.EqualTo(new[] { "C155=2/1", "C53=3/2" }));
            Assert.That(b.score, Is.EqualTo("2907"));
            s.modifierId = "B26"; Assert.That(Score(s).score, Is.EqualTo("1453"));
        }

        // ---- Section 3: colours, levels and the red group ----

        [TestCase("2B", "all_blue", 3, 400, "10")]    // RULES_DELTA 2.2: 2 x (1 + 1 + 3 x 1)
        [TestCase("2R", "all_red", 12, 1950, "41")]  // 2 x (1 + 1.5 + 12 x 1.5)
        [TestCase("2B", "all_blue", 0, 100, "4")]    // 2 x (1 + 1)
        [TestCase("2R", "all_red", 0, 150, "5")]     // 2 x (1 + 1.5)
        public void V115_Colour_IsAHandMultiplierTermByLevel(string dice, string colorId, int level, int expectedTerm100, string expectedScore)
        {
            var s = Snap(dice, ""); s.colorLevels = new[] { new HandLevel { handId = colorId, level = level } };
            var b = Score(s);
            Assert.That(b.colorId, Is.EqualTo(colorId)); Assert.That(b.colorHandMult100, Is.EqualTo(expectedTerm100));
            Assert.That(b.totalHandMult100, Is.EqualTo(100 + expectedTerm100)); // Scatter contributes 100.
            Assert.That(b.colorAdd100, Is.Zero); Assert.That(b.additiveTotal100, Is.Zero); Assert.That(b.score, Is.EqualTo(expectedScore));
        }

        [Test]
        public void V115_Colour_ZeroLevelsKeepsLevel0AndNoRedClearsOnlyTheColourTerm()
        {
            // RULES_DELTA 2 and 7: ZeroLevels (B28) reads level 3 red at the level 0 term. 2 x (1 + 1.5) = 5.
            var zero = Snap("2R", "boss=B28"); zero.colorLevels = new[] { new HandLevel { handId = "all_red", level = 3 } };
            var z = Score(zero); Assert.That(z.colorHandMult100, Is.EqualTo(150)); Assert.That(z.colorAdd100, Is.Zero); Assert.That(z.score, Is.EqualTo("5"));
            // NoRed (B22) clears the red term. Red group x1, gold stays in A: 2 x 1 x (1 + 0.5) = 3.
            var noRed = Score(Snap("2Rg", "boss=B22"));
            Assert.That(noRed.colorId, Is.EqualTo("all_red")); Assert.That(noRed.colorHandMult100, Is.Zero); Assert.That(noRed.colorAdd100, Is.Zero);
            Assert.That(Entries(noRed), Is.EqualTo(new[] { "gold:U06:-:0:50" })); Assert.That(noRed.redMult100, Is.EqualTo(100)); Assert.That(noRed.score, Is.EqualTo("3"));
            // Mixed colours give no colour term: (2 + 3) x 1 = 5.
            var mixed = Score(Snap("2R,3B", "")); Assert.That(mixed.colorId, Is.Null); Assert.That(mixed.colorHandMult100, Is.Zero); Assert.That(mixed.additiveEntries, Is.Empty); Assert.That(mixed.score, Is.EqualTo("5"));
        }

        [TestCase(1, 100)]
        [TestCase(2, 100)]
        [TestCase(3, 200)]
        [TestCase(4, 300)]
        [TestCase(5, 450)]
        [TestCase(6, 600)]
        [TestCase(7, 800)]
        [TestCase(8, 1100)]
        public void V111_RedGroup_TableByCount(int redDice, int expectedMult100)
        {
            var b = Score(Snap(string.Join(",", Enumerable.Repeat("6R", redDice)), "cap=8"));
            Assert.That(b.redCount, Is.EqualTo(redDice)); Assert.That(b.redValue, Is.EqualTo(6)); Assert.That(b.redMult100, Is.EqualTo(expectedMult100));
        }

        [Test]
        public void V111_RedGroup_SpecExampleWithTheFourRedGroupCards()
        {
            // Submitted red 1, red 4, blue 6; a red 2 stays in the pool. Mixed colours, scatter, base 11.
            // No cards: groups {1} and {4}, the tie takes the larger key 4, count 1, x1: 11.
            var none = Score(Snap("1R,4R,6B", "pool=2R"));
            Assert.That(none.redValue, Is.EqualTo(4)); Assert.That(none.redCount, Is.EqualTo(1)); Assert.That(none.redMult100, Is.EqualTo(100)); Assert.That(none.score, Is.EqualTo("11"));
            // C24 maps key 1 to 4 (group of 2), C73 adds the red pool die (3), C146 one virtual unit (4): x3. C24 adds 10 to the red 1 (RULES_DELTA 4.6): (11 + 10) x 3 = 63.
            var three = Score(Snap("1R,4R,6B", "pool=2R", Cards("C24", "C73", "C146")));
            Assert.That(three.redValue, Is.EqualTo(4)); Assert.That(three.redCount, Is.EqualTo(4)); Assert.That(three.redPoolCount, Is.EqualTo(1)); Assert.That(three.redBonusCount, Is.EqualTo(1));
            Assert.That(three.redMult100, Is.EqualTo(300)); Assert.That(three.colorId, Is.Null); Assert.That(three.score, Is.EqualTo("63"));
            // With C25 every red die has key 0; the count is still 4 and 21 x 3 = 63.
            var merged = Score(Snap("1R,4R,6B", "pool=2R", Cards("C24", "C73", "C146", "C25")));
            Assert.That(merged.redValue, Is.Zero); Assert.That(merged.redCount, Is.EqualTo(4)); Assert.That(merged.score, Is.EqualTo("63"));
            // C69 counts the submitted red members twice more when the red group reaches 3:
            // (1 + 10) x 3 + 4 x 3 + 6 = 51; 51 x 3 = 153. Without C73 and C146, C69 is idle: B = 11 + 4 + 6.
            var again = Score(Snap("1R,4R,6B", "pool=2R", Cards("C24", "C73", "C146", "C69")));
            Assert.That(again.pipRetriggers, Is.EqualTo(new[] { 2, 2, 0 })); Assert.That(again.pipSum, Is.EqualTo("51")); Assert.That(again.score, Is.EqualTo("153"));
            var idle = Score(Snap("1R,4R,6B", "pool=2R", Cards("C24", "C69")));
            Assert.That(idle.redCount, Is.EqualTo(2)); Assert.That(idle.pipRetriggers, Is.EqualTo(new[] { 0, 0, 0 })); Assert.That(idle.pipSum, Is.EqualTo("21"));
            // Two red 4s keep red group x1. RULES_DELTA 2: 8 x (2.5 + 1.5) = 32.
            var two = Score(Snap("4R,4R", "")); Assert.That(two.redCount, Is.EqualTo(2)); Assert.That(two.redMult100, Is.EqualTo(100)); Assert.That(two.score, Is.EqualTo("32"));
        }

        [Test]
        public void V111_C43_ClampsAtLevel12ByTheRealLevel()
        {
            // Section 3.1: level 11 with two C43 requests rises by 1 only.
            var s = Snap("2B,2B", "prev=pair", Cards("C43", "C43")); s.handLevels = new[] { new HandLevel { handId = "pair", level = 11 } };
            var plan = Score(s).afterScorePlan; Assert.That(plan.upgradeHandId, Is.EqualTo("pair")); Assert.That(plan.upgradeRequested, Is.EqualTo(2)); Assert.That(plan.upgradeApplied, Is.EqualTo(1));
            // Really at 12 but scored at level 0 (ZeroLevels, B28): no upgrade. H = 2.5 + 1 (RULES_DELTA 2).
            var capped = Snap("2B,2B", "prev=pair;boss=B28", Cards("C43")); capped.handLevels = new[] { new HandLevel { handId = "pair", level = 12 } };
            var b = Score(capped); Assert.That(b.totalHandMult100, Is.EqualTo(350)); Assert.That(b.afterScorePlan.upgradeRequested, Is.EqualTo(1)); Assert.That(b.afterScorePlan.upgradeApplied, Is.Zero);
            // Level 13 is not a legal normal level any more.
            capped.modifierId = ""; capped.handLevels[0].level = 13; Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(capped, cfg));
        }

        // ---- Section 4: cards ----

        // The bonus of one card in hundredths, straight from the tables of sections 4.2 and 4.4; 0 = the card adds nothing.
        [TestCase("C08", "2B,3R", "", 200)]
        [TestCase("C08", "1R,2B,3B,4R,6B", "", 0)]
        [TestCase("C14", "1R,3B", "", 400)]
        [TestCase("C18", "2R,3B,4R,5B", "", 500)]
        [TestCase("C28", "2B,2B,3R,3R", "", 400)]
        [TestCase("C28", "2B,2B,2B,2B", "", 0)]
        [TestCase("C30", "4B,4B,4B,4R", "", 250)]
        [TestCase("C32", "4R", "", 300)]
        [TestCase("C40", "1R,3B,5B,2B", "", 450)]
        [TestCase("C46", "2B", "", 200)]
        [TestCase("C74", "2B,3R", "pool=1R", 0)]
        [TestCase("C75", "2B", "rollsUsed=1", 700)] // RULES_DELTA 4.3: start +7
        [TestCase("C75", "2B", "rollsUsed=2", 0)]
        [TestCase("C77", "2B", "rolls=0", 400)] // RULES_DELTA 4.3: start +4
        [TestCase("C77", "2B", "rolls=1", 0)]
        [TestCase("C83", "1R,2B,3B,4R,6B", "", 0)]
        [TestCase("C88", "1R,2B,5B,6B", "", 600)]
        [TestCase("C102", "2B", "left=1", 900)] // RULES_DELTA 4.3: start +9
        [TestCase("C102", "2B", "left=2", 0)]
        [TestCase("C104", "2R,3B,4R", "", 700)] // RULES_DELTA 4.4: alternating colours +7
        [TestCase("C105", "2R,3R,4B", "", 500)] // RULES_DELTA 4.4: reds followed by blues +5
        [TestCase("C106", "2B,6R,2B", "", 400)] // RULES_DELTA 4.4: +4 and retrigger each end
        [TestCase("C144", "2B,4R,6B", "", 400)]
        [TestCase("C153", "2B", "ordinal=0", 700)] // RULES_DELTA 4.3: start +7
        [TestCase("C153", "2B", "ordinal=1", 0)]
        [TestCase("C63", "2B", "perm=5", 250)]     // 5 permanent dice x 0.5
        [TestCase("C139", "2B", "wallet=69", 600)] // RULES_DELTA 4.4: floor(69 / 10) x 100
        [TestCase("C139", "2B", "wallet=9", 0)]
        [TestCase("C147", "2B", "pool=1R+2B+3B", 360)] // RULES_DELTA 4.4: 3 x 120, and min(3, 3) retriggers
        [TestCase("C148", "2B", "rolls=2", 200)]   // 2 unused rolls x 1
        [TestCase("C150", "2B", "ordinal=3", 900)] // RULES_DELTA 4.4: fourth submission, 3 x 300
        [TestCase("C150", "2B", "ordinal=0", 0)]
        public void V111_AdditiveCard_AddsItsTableValue(string id, string dice, string extra, int expected100)
        {
            var b = Score(Snap(dice, extra, Card(id, 1)));
            var mine = b.additiveEntries.Where(e => e.kind == "controller").ToArray();
            if (expected100 == 0) { Assert.That(mine, Is.Empty); Assert.That(b.triggeredSourceIds, Is.Empty); Assert.That(b.multiplierFactors, Is.Empty); return; }
            Assert.That(mine.Select(e => e.abilityId + ":" + e.emitterId + ":" + e.stateOwnerId + ":" + e.amount100), Is.EqualTo(new[] { id + ":c1:c1:" + expected100 }));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1" })); Assert.That(b.multiplierFactors, Is.Empty, "an additive card is not a multiplier any more");
            if (id == "C106") Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 1, 0, 1 })); // RULES_DELTA 4.4: first and last
            if (id == "C147") Assert.That(b.pipRetriggers, Is.EqualTo(new[] { 3 })); // min(3, three pool dice), first die
        }

        // v1.2 (RULES_DELTA 3.1; T-211, T-234): the 6 of each distinct pip lies on the leftmost die of that pip.
        [TestCase("1R,2B,3B", "7,8,9", 18)] // 3 distinct pips x 6
        [TestCase("1R,1B,2B", "7,1,8", 12)] // 2 distinct pips x 6, still triggers
        public void V115_C06_AddsBasePointsPerDistinctPip(string dice, string contributions, int added)
        {
            var b = Score(Snap(dice, "", Card("C06", 1)));
            Assert.That(string.Join(",", b.pipContributions), Is.EqualTo(contributions)); Assert.That(b.controllerBaseAdds, Is.Empty);
            Assert.That(b.pipContributions.Sum() - b.effectivePips.Sum(), Is.EqualTo(added));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1" }));
            Assert.That(b.additiveEntries, Is.Empty); Assert.That(b.multiplierFactors, Is.Empty);
        }

        [TestCase("C11", "2B,2B,3B,3B,6R", 400, 800, 100)]  // RULES_DELTA 4.1: two pair kinds, H = 4 + 4
        [TestCase("C81", "2R,5R", 500, 750, 100)]             // Distinct pips, H = 1 + 1.5 + 5
        [TestCase("C83", "1R,2B,3B,4R,5B", 2000, 3000, 150)] // Straight, H = 10 + 20
        public void V115_HandGrowthCard_AddsItsCurrentValueToTheHandMultiplier(string id, string dice, int add100, int hand100, int growth)
        {
            var s = Snap(dice, "", Card(id, 1)); var b = Score(s);
            Assert.That(b.handMultAdd100, Is.EqualTo(add100)); Assert.That(b.totalHandMult100, Is.EqualTo(hand100));
            Assert.That(ScoreExplanation.Build(s, b, cfg).global.Single(step => step.kind == "hand").note, Is.EqualTo(id + ":" + add100));
            Assert.That(b.afterScorePlan.growthChanges.Select(e => e.abilityId + ":" + e.ownerInstanceId + ":" + e.delta),
                Is.EqualTo(new[] { id + ":c1:" + growth }));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1" }));
            Assert.That(b.additiveEntries, Is.Empty); Assert.That(b.multiplierFactors, Is.Empty);
        }

        [TestCase("C82", "2B,2B,2B,5R,5R", "4/1")] // RULES_DELTA 4.2: full house x4
        [TestCase("C86", "1R,1R,2B,2B,3B,3B", "4/1")] // 3 pair kinds: 2^(3 - 1) = 4
        [TestCase("C149", "3B", "3/1")] // Exactly one die x3
        public void V115_ConvertedMultiplierCard_UsesItsTableFactor(string id, string dice, string expectedFactor)
        {
            var b = Score(Snap(dice, "", Card(id, 1)));
            Assert.That(b.multiplierFactors.Select(f => f.abilityId + ":" + f.emitterId + ":" + f.stateOwnerId + ":" + f.numerator + "/" + f.denominator),
                Is.EqualTo(new[] { id + ":c1:c1:" + expectedFactor }));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1" })); Assert.That(b.additiveEntries, Is.Empty);
        }

        [Test]
        public void V115_C74_AddsAndMultipliesWhenPoolCoversSubmission()
        {
            // RULES_DELTA 4.2: 2 pool dice >= 2 submitted dice, so C74 adds 4 and multiplies by 3/2.
            var b = Score(Snap("2B,3R", "pool=1R+6B", Card("C74", 1)));
            Assert.That(b.additiveEntries.Select(e => e.abilityId + ":" + e.emitterId + ":" + e.stateOwnerId + ":" + e.amount100),
                Is.EqualTo(new[] { "C74:c1:c1:400" }));
            Assert.That(b.triggeredSourceIds, Is.EqualTo(new[] { "c1" })); Assert.That(Factors(b), Is.EqualTo(new[] { "C74=3/2" }));
        }

        [Test]
        public void V111_AdditiveCards_ThatCountCardsAndSlots()
        {
            // C47: 5 live cards (itself, two capacity cards, a disabled card) x 0.6 = +3.
            var c47 = Snap("2B,3R", "boss=B25", Cards("C01", "C03", "C47", "C21", "C22")); c47.disabledControllerIds = new[] { "c1", "c2" };
            Assert.That(Entries(Score(c47)), Is.EqualTo(new[] { "controller:C47:c3:-1:300" }));
            // C151: five ordinary slots, three in use. p1.1.6 (RULES_DELTA v116 6.2-a): 2 x 1.5 = +3 (was 2 x 1.25 = +2.5).
            Assert.That(Entries(Score(Snap("2B,3R", "slots=5", Cards("C151", "C01", "C50")))), Is.EqualTo(new[] { "controller:C151:c1:-1:300" }));
            // With a cultivation card (C38) one of the three rides for free: 3 empty slots = +4.5 (p1.1.6; was +3.75).
            Assert.That(Entries(Score(Snap("2B,3R", "slots=5", Cards("C151", "C01", "C38")))), Is.EqualTo(new[] { "controller:C151:c1:-1:450" }));
            // C152: two common cards (C01, C50) x 1.2 = +2.4 (RULES_DELTA 4.4); C152 itself is uncommon.
            Assert.That(Entries(Score(Snap("2B,3R", "", Cards("C152", "C01", "C50")))), Is.EqualTo(new[] { "controller:C152:c1:-1:240" }));
        }

        [TestCase("C02", "2B", "", "3/1")]
        [TestCase("C02", "2B,3R", "", "")]
        [TestCase("C09", "2B", "", "5/2")]
        [TestCase("C31", "3B,3B,3B,3B,3B", "", "3/1")]
        [TestCase("C31", "3B,3B,3B", "", "")]
        [TestCase("C33", "5B,2R", "", "3/1")]
        [TestCase("C33", "2B,5R", "", "")]
        [TestCase("C42", "2B", "", "4/1")]
        [TestCase("C101", "2B", "", "3/1")]
        [TestCase("C103", "2B", "perm=3", "5/1")] // p1.1.3 (RULES_DELTA 6.3): x5 at three permanent dice or fewer
        [TestCase("C103", "2B", "perm=4", "3/1")] // and x3 at four
        [TestCase("C103", "2B", "perm=5", "3/2")] // RULES_DELTA 4.2: five permanent dice gives x1.5
        [TestCase("C130", "2B", "stage=boss", "3/1")]
        [TestCase("C130", "2B", "stage=pressure", "")]
        [TestCase("C71", "2B", "pool=6R+6B", "9/4")]
        [TestCase("C71", "2B", "pool=5R", "")]
        [TestCase("C87", "3B,3B,3B,3B,3B", "", "9/4")]  // five of a kind: (3/2)^(5-3)
        [TestCase("C87", "3B,3B,3B,3B", "", "3/2")]
        [TestCase("C87", "3B,3B,3B", "", "")]
        [TestCase("C155", "4B,4B,4B,4B,1B,1B,6B", "", "4/1")]
        [TestCase("C155", "4B,4B,4B,4R", "", "2/1")]
        [TestCase("C155", "4B,4B,4B,1B,1B", "", "")]
        public void V111_MultiplierCard_HasItsTableFactor(string id, string dice, string extra, string expectedFactor)
        {
            var b = Score(Snap(dice, extra, Card(id, 1)));
            Assert.That(Factors(b), Is.EqualTo(expectedFactor == "" ? new string[0] : new[] { id + "=" + expectedFactor }));
            Assert.That(b.additiveEntries.Where(e => e.kind == "controller"), Is.Empty);
        }

        [Test]
        public void V111_C155_SevenDiceScoreAndC138BudgetAndC53Tickets()
        {
            // 4,4,4,4,1,1,6 all blue: quads x8 beats full house x6; C155 x4. RULES_DELTA 2: 24 x (8 + 1) x 4 = 864.
            Assert.That(Score(Snap("4B,4B,4B,4B,1B,1B,6B", "", Card("C155", 1))).score, Is.EqualTo("864"));
            // C138: 3 gold pays the left source only (2 gold, x2.5); the second finds 1 gold and does not trigger.
            var spend = Score(Snap("2B", "wallet=3", Cards("C138", "C138")));
            Assert.That(spend.triggeredSourceIds, Is.EqualTo(new[] { "c1" })); Assert.That(Factors(spend), Is.EqualTo(new[] { "C138=5/2" })); Assert.That(spend.afterScorePlan.goldSpent, Is.EqualTo(2));
            // 2 x (1 + 1) x 2.5 = 10.
            Assert.That(spend.score, Is.EqualTo("10"));
            // C53: ticket 0 is x0.5 (unit 1), ticket 8 is x4 (unit 8); the table is [0.5,1,1,1.5,2,2,3,3,4].
            Assert.That(cfg.Controller("C53").parameters.factorUnits2, Is.EqualTo(new[] { 1, 2, 2, 3, 4, 4, 6, 6, 8 }));
            foreach (var pair in new[] { new[] { 1, 1, 2 }, new[] { 8, 4, 1 } })
            {
                var s = Snap("2B", "", Card("C53", 1)); s.resolvedRandomChoices = new[] { new RandomMultiplierChoice { ownerInstanceId = "c1", units2 = pair[0] } };
                Assert.That(Factors(Score(s)), Is.EqualTo(new[] { "C53=" + pair[1] + "/" + pair[2] }));
            }
        }

        // Whole base score of one card, sections 4.3: dice, context, expected base total.
        [TestCase("C10", "1R,1B", "", "32")]               // each 1 contributes 1 + 15
        [TestCase("C13", "1R,2B,3B", "", "22")]            // 1 + 8, 2, 3 + 8
        [TestCase("C17", "3B,4R", "", "16")]               // 3 + 9, 4
        [TestCase("C20", "1R,2B,3B,4R,6B", "", "82")]      // RULES_DELTA 4.5: 1 + 2 + 3 + 4 + (6 + 30) x 2
        [TestCase("C27", "2B,2B,2B,2B", "", "16")]         // 8 + one paired pip x 2 x 4 (v12 3.1; T-234, all six cards)
        [TestCase("C27", "2B,2B,2B,3R,3R,3R", "", "31")]   // 15 + two paired pips x 2 x 4
        [TestCase("C39", "2B,3B,4R", "", "27")]            // 2 + 9, 3 + 9, 4
        [TestCase("C44", "2B", "wallet=4", "10")]          // 2 + 4 gold x 2
        [TestCase("C48", "1R,2B,3B", "", "36")]            // 6 + two empty slots x 15
        [TestCase("C50", "2B", "", "12")]                  // 2 + 10
        [TestCase("C70", "2B", "pool=1R+2B", "8")]         // 2 + two pool dice x 3
        [TestCase("C72", "2B", "pool=2R+6B", "26")]        // 2 + (2 + 6) x 3
        [TestCase("C76", "2B", "rollsUsed=3", "12")]       // 2 + two extra rolls x 5
        [TestCase("C80", "1R,1B,6B", "", "45")]            // RULES_DELTA 4.5: 1 x 2 + 1 + 6 x 2 + 30
        [TestCase("C107", "2B,3B,4R", "", "49")]           // 2, 3 + 20, 4 + 20
        [TestCase("C108", "4R,2B", "", "14")]              // 6 + first die 4 x 2
        [TestCase("C135", "2B", "inv=1", "27")]            // RULES_DELTA 4.4: 2 + one item x 25
        public void V111_BaseCard_AddsItsTableValue(string id, string dice, string extra, string expectedBase)
            => Assert.That(Score(Snap(dice, extra, Card(id, 1))).baseTotal, Is.EqualTo(expectedBase));

        [Test]
        public void V115_BaseCards_ThatReadTheSixPermanentFacesAndHandOrRetriggerCards()
        {
            // C92: a die whose six permanent faces are red adds 15 even when a blue wave covers it: 2 + 15 = 17.
            var mono = Snap("2R", "", Card("C92", 1)); foreach (var f in mono.dice[0].permanentFacesCopy) f.baseColor = "red"; mono.blueWave = true;
            var m = Score(mono); Assert.That(m.effectiveColors, Is.EqualTo(new[] { "blue" })); Assert.That(m.pipContributions, Is.EqualTo(new long[] { 17 }));
            // C93: six faces of pip 5: the contribution 5 becomes 15.
            var same = Snap("5B", "", Card("C93", 1)); foreach (var f in same.dice[0].permanentFacesCopy) f.permanentPip = 5; same.dice[0].permanentSixFaceSum = 30;
            Assert.That(Score(same).pipContributions, Is.EqualTo(new long[] { 15 }));
            // RULES_DELTA 4.1: trips lack exactly two copies, quads lack exactly three. H = 5 + 1 and 8 + 1.
            var trips = Score(Snap("3B,3B,3B", "", Card("C84", 1)));
            Assert.That(trips.totalHandMult100, Is.EqualTo(600)); Assert.That(trips.handMultAdd100, Is.Zero);
            var quads = Score(Snap("3B,3B,3B,3B", "", Card("C85", 1)));
            Assert.That(quads.totalHandMult100, Is.EqualTo(900)); Assert.That(quads.handMultAdd100, Is.Zero);
            // A full house contains both exact counts: H = 6 + 1 + 3 + 4 = 14.
            Assert.That(Score(Snap("3B,3B,3B,2B,2B", "", Cards("C84", "C85"))).totalHandMult100, Is.EqualTo(1400));
            // C143: the two 2s count three times each, the three 3s once.
            Assert.That(Score(Snap("2B,2B,3R,3R,3R", "", Card("C143", 1))).pipRetriggers, Is.EqualTo(new[] { 2, 2, 0, 0, 0 }));
            // RULES_DELTA 3.1 and 4.1: C29 lowers the threshold to 5 - 1 = 4. The straight gives H = 10 + 20 from C83.
            var straight = Score(Snap("2B,3B,4R,5B", "", Cards("C29", "C83")));
            Assert.That(straight.primaryHandId, Is.EqualTo("straight")); Assert.That(straight.totalHandMult100, Is.EqualTo(3000));
            Assert.That(straight.afterScorePlan.growthChanges.Select(e => e.abilityId + ":" + e.ownerInstanceId + ":" + e.delta), Is.EqualTo(new[] { "C83:c2:150" }));
            Assert.That(Entries(straight), Is.Empty);
        }

        [Test]
        public void V111_C19_SmallestPipOneOrTwo()
        {
            // 1,2,5 mixed: smallest pip 1 gives +2.5. v1.2 (RULES_DELTA 3.2; T-212): that die scores again, (8 + 1) x 3.5 = 31.5.
            var one = Score(Snap("1R,2B,5B", "", Card("C19", 1))); Assert.That(Entries(one), Is.EqualTo(new[] { "controller:C19:c1:-1:250" })); Assert.That(one.pipRetriggers, Is.EqualTo(new[] { 1, 0, 0 })); Assert.That(one.score, Is.EqualTo("31"));
            // With C12 the odd pips rise by 1: 2,2,6. Smallest pip 2 gives +1.5; both 2s score again: pair x2.5, base 14: floor(14 x 2.5 x 2.5) = 87 (RULES_DELTA 2.3).
            var two = Score(Snap("1R,2B,5B", "", Cards("C12", "C19")));
            Assert.That(two.effectivePips, Is.EqualTo(new[] { 2, 2, 6 })); Assert.That(Entries(two), Is.EqualTo(new[] { "controller:C19:c2:-1:150" })); Assert.That(two.pipRetriggers, Is.EqualTo(new[] { 1, 1, 0 })); Assert.That(two.score, Is.EqualTo("87"));
            // Smallest pip 3: nothing.
            var none = Score(Snap("3B,4R", "", Card("C19", 1))); Assert.That(none.triggeredSourceIds, Is.Empty); Assert.That(none.score, Is.EqualTo("7"));
        }

        [TestCase("6B,2R,5B,1R,4B", true)]
        [TestCase("2B,6R,1B", true)]
        [TestCase("1B,6R,2B,5R", true)]
        [TestCase("2B,2R,1B", false)]   // a neighbour is equal
        [TestCase("1B,2R,3B", false)]   // the direction does not flip
        [TestCase("6B,2R,5B,5R", false)]
        [TestCase("2B,6R", false)]      // fewer than three dice
        public void V111_C91_AlternatingHighLowWithAtLeastThreeDice(string dice, bool expected)
        {
            var b = Score(Snap(dice, "", Card("C91", 1)));
            Assert.That(Entries(b).Where(e => e.StartsWith("controller")), Is.EqualTo(expected ? new[] { "controller:C91:c1:-1:250" } : new string[0]));
            Assert.That(b.triggeredSourceIds.Length, Is.EqualTo(expected ? 1 : 0));
        }

        [Test]
        public void V111_C137_StarPipPerRealCardSharedByItsMimic()
        {
            // RULES_DELTA 4.4, v12 3.4 (T-234): star 4 adds 1 per match and repeats each match. floor((4 x 2 + 4 x 2 + 1) x 2.5 x (1 + 2)) = 127.
            var one = Card("C137", 1); one.state.starPip = 4;
            var b = Score(Snap("4B,4R,1B", "", one)); Assert.That(Entries(b), Is.EqualTo(new[] { "controller:C137:c1:-1:200" })); Assert.That(b.score, Is.EqualTo("127"));
            // Two stars (1 and 6) add 2 and 1. (1 x 2 + 1 x 2 + 6 x 2) x 2.5 x (1 + 3) = 160.
            ControllerInstance a = Card("C137", 2), c = Card("C137", 3); a.state.starPip = 1; c.state.starPip = 6;
            var two = Score(Snap("1R,1B,6B", "", a, c)); Assert.That(Entries(two), Is.EqualTo(new[] { "controller:C137:c2:-1:200", "controller:C137:c3:-1:100" })); Assert.That(two.score, Is.EqualTo("160"));
            // The mimic adds 2 and repeats each 1 again: (1 x 3 + 1 x 3 + 6 x 2) x 2.5 x (1 + 5) = 270.
            var mimic = Snap("1R,1B,6B", "", Card("C41", 1), a, c);
            var three = Score(mimic); Assert.That(Entries(three), Is.EqualTo(new[] { "controller:C137:c1:-1:200", "controller:C137:c2:-1:200", "controller:C137:c3:-1:100" }));
            Assert.That(three.additiveEntries[0].stateOwnerId, Is.EqualTo("c2")); Assert.That(three.score, Is.EqualTo("270"));
            // When the first owner is disabled, only the 6 repeats: (1 + 1 + 6 x 2) x 2.5 x (1 + 1) = 70.
            mimic.modifierId = "B25"; mimic.disabledControllerIds = new[] { "c2" };
            var disabled = Score(mimic); Assert.That(Entries(disabled), Is.EqualTo(new[] { "controller:C137:c3:-1:100" })); Assert.That(disabled.score, Is.EqualTo("70"));
            // No star drawn yet (0): the card does not trigger. A star on any other card is invalid.
            Assert.That(Score(Snap("4B,4R,1B", "", Card("C137", 1))).triggeredSourceIds, Is.Empty);
            var wrong = Card("C46", 1); wrong.state.starPip = 4; Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B", "", wrong), cfg));
        }

        [TestCase("321", "160", true)]   // 2 x 160 = 320 < 321
        [TestCase("321", "161", false)]  // 322 is not below 321
        [TestCase("320", "160", false)]  // exactly half does not count
        [TestCase("2430", "1214", true)] // stage 6 behind a 150% wall
        [TestCase("2430", "1215", false)]
        public void V111_C156_TriggersStrictlyBelowHalfTheFrozenTarget(string target, string before, bool expected)
        {
            // RULES_DELTA 4.3: C156 starts at +7. Mixed scatter: (2 + 3) x (1 + 7) = 40, or 5 when the condition fails.
            var b = Score(Snap("2B,3R", "target=" + target + ";score=" + before, Card("C156", 1)));
            Assert.That(Entries(b), Is.EqualTo(expected ? new[] { "controller:C156:c1:-1:700" } : new string[0])); Assert.That(b.score, Is.EqualTo(expected ? "40" : "5"));
        }

        [Test]
        public void V111_C156_NeedsTheFrozenStageScoreAndTarget()
        {
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B,3R", "", Card("C156", 1)), cfg));
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B,3R", "target=321", Card("C156", 1)), cfg));
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B,3R", "target=0;score=0"), cfg));
            // Without a C156 source the two fields may be left out.
            Assert.That(Score(Snap("2B,3R", "")).score, Is.EqualTo("5"));
            // A disabled C156 is not an effective source.
            var disabled = Snap("2B,3R", "boss=B25", Card("C156", 1)); disabled.disabledControllerIds = new[] { "c1" };
            Assert.That(Score(disabled).score, Is.EqualTo("5"));
        }

        // ---- Section 5: growth ----

        [Test]
        public void V111_Growth_ValueIsStartPlusCatchUpPlusGrownPart()
        {
            // C56 offered in cycle 5: catch-up 4 x 0.5 = 2, value +3. RULES_DELTA 2: 2 x (1 + 1) x (1 + 3) = 16.
            var deep = Card("C56", 1); deep.state.growthCatchup = 200;
            var first = Score(Snap("2B", "", deep));
            Assert.That(Entries(first), Is.EqualTo(new[] { "controller:C56:c1:-1:300" })); Assert.That(first.score, Is.EqualTo("16"));
            // No red face: the plan grows it by 0.4 after scoring; this hand still used +3.
            Assert.That(first.afterScorePlan.growthChanges.Select(g => g.ownerInstanceId + ":" + g.abilityId + ":" + g.delta + ":" + g.halve + ":" + g.reset), Is.EqualTo(new[] { "c1:C56:40:False:False" }));
            // Next hand reads +3.4: floor(2 x (1 + 1) x 4.4) = 17.
            deep.state.growth = 40; Assert.That(Score(Snap("2B", "", deep)).score, Is.EqualTo("17"));
            // A red face: no growth planned.
            Assert.That(Score(Snap("2R", "", deep)).afterScorePlan.growthChanges, Is.Empty);
            // C55 starts at +12 and plans +3: 2 + 3 + 12 = 17, then 20.
            var pile = Card("C55", 1); var p0 = Score(Snap("2B,3R", "", pile));
            Assert.That(p0.controllerBaseAdds.Select(a => a.abilityId + ":" + a.amount), Is.EqualTo(new[] { "C55:12" })); Assert.That(p0.score, Is.EqualTo("17"));
            Assert.That(p0.afterScorePlan.growthChanges.Select(g => g.delta), Is.EqualTo(new long[] { 3 }));
            pile.state.growth = 3; Assert.That(Score(Snap("2B,3R", "", pile)).score, Is.EqualTo("20"));
            // C57 grows by 0.8 when the final red count is at least 3: two members plus the C146 unit.
            var fire = Score(Snap("4R,4R", "", Cards("C57", "C146")));
            Assert.That(fire.redCount, Is.EqualTo(3)); Assert.That(fire.afterScorePlan.growthChanges.Select(g => g.abilityId + ":" + g.delta), Is.EqualTo(new[] { "C57:80" }));
            Assert.That(Score(Snap("4R,4R", "", Cards("C57"))).afterScorePlan.growthChanges, Is.Empty);
            // A catch-up on a card that does not grow is invalid.
            var wrong = Card("C46", 1); wrong.state.growthCatchup = 50; Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B", "", wrong), cfg));
        }

        [Test]
        public void V111_Growth_C54ReadsItsMultiplierAndPlansGrowthOrHalving()
        {
            // Bought in cycle 3 (catch-up 0.2, baseline x1.45), grown 0.3: x1.75 = 7/4.
            // RULES_DELTA 2: floor(4 x (2.5 + 1) x 1.75) = 24.
            var streak = Card("C54", 1); streak.state.growthCatchup = 20; streak.state.growth = 30;
            var same = Score(Snap("2B,2B", "prev=pair", streak));
            Assert.That(Factors(same), Is.EqualTo(new[] { "C54=7/4" })); Assert.That(same.score, Is.EqualTo("24"));
            Assert.That(same.afterScorePlan.growthChanges.Select(g => g.delta + ":" + g.halve + ":" + g.reset), Is.EqualTo(new[] { "10:False:False" }));
            // Another hand before: the plan halves the grown part and adds nothing.
            Assert.That(Score(Snap("2B,2B", "prev=trips", streak)).afterScorePlan.growthChanges.Select(g => g.delta + ":" + g.halve + ":" + g.reset), Is.EqualTo(new[] { "0:True:False" }));
            // Scatter is a hand like any other.
            Assert.That(Score(Snap("2B,3B", "prev=scatter", streak)).afterScorePlan.growthChanges.Select(g => g.delta + ":" + g.halve), Is.EqualTo(new[] { "10:False" }));
            // The first submission of a run has no previous hand: no entry.
            Assert.That(Score(Snap("2B,2B", "", streak)).afterScorePlan.growthChanges, Is.Empty);
            // After the halvings the card reads x1.60 (0.15 grown) and then x1.52 (0.07 grown).
            streak.state.growth = 15; Assert.That(ControllerRules.GrowthValue(cfg, "C54", streak.state), Is.EqualTo(160));
            streak.state.growth = 7; Assert.That(ControllerRules.GrowthValue(cfg, "C54", streak.state), Is.EqualTo(152));
            // A disabled C54 plans nothing.
            var off = Snap("2B,2B", "prev=pair;boss=B25", streak); off.disabledControllerIds = new[] { "c1" };
            Assert.That(Score(off).afterScorePlan.growthChanges, Is.Empty);
        }

        [Test]
        public void V111_GrowthHalf_HalvesOnlyTheGrownPartWhileScoring()
        {
            // B35 includes GrowthHalf. C55 +12 grown by 3 reads 12 + floor(3 / 2) = 13: 2 + 3 + 13 = 18.
            var pile = Card("C55", 1); pile.state.growth = 3;
            var halved = Score(Snap("2B,3R", "boss=B35", pile)); Assert.That(halved.controllerBaseAdds.Single().amount, Is.EqualTo("13")); Assert.That(halved.score, Is.EqualTo("18"));
            Assert.That(pile.state.growth, Is.EqualTo(3), "the stored value is untouched");
            // Growth still continues: the plan is the normal +3.
            Assert.That(halved.afterScorePlan.growthChanges.Select(g => g.delta), Is.EqualTo(new long[] { 3 }));
            // C56 reads 1 + floor(45 / 2) / 100 = 1.22. RULES_DELTA 2: floor(2 x (1 + 1) x (1 + 1.22)) = 8.
            var deep = Card("C56", 1); deep.state.growth = 45;
            var d = Score(Snap("2B", "boss=B35", deep)); Assert.That(Entries(d), Is.EqualTo(new[] { "controller:C56:c1:-1:122" })); Assert.That(d.score, Is.EqualTo("8"));
            // The catch-up is not halved: C54 with catch-up 0.2 and 0.3 grown reads 1.25 + 0.2 + 0.15 = 1.60 = 8/5.
            var streak = Card("C54", 1); streak.state.growthCatchup = 20; streak.state.growth = 30;
            Assert.That(Factors(Score(Snap("2B,3R", "boss=B35", streak))), Is.EqualTo(new[] { "C54=8/5" }));
            // C141 counts cleared stages in the same field; the half does not touch its countdown: +4 - 3 = +1: 5 x 2 = 10.
            var fade = Card("C141", 1); fade.state.growth = 3;
            Assert.That(Entries(Score(Snap("2B,3R", "boss=B35", fade))), Is.EqualTo(new[] { "controller:C141:c1:-1:100" }));
            fade.state.growth = 0; Assert.That(Score(Snap("2B,3R", "", fade)).score, Is.EqualTo("25")); // +4: 5 x 5
            fade.state.growth = 4; Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(Snap("2B,3R", "", fade), cfg));
        }

        [Test]
        public void V111_Growth_ClassificationMatchesTheConfig()
        {
            foreach (var c in cfg.controllers)
            {
                string kind = c.parameters.growthKind ?? "";
                Assert.That(ControllerRules.IsGrowthAdditive(c.id), Is.EqualTo(kind == "additive"), c.id);
                Assert.That(ControllerRules.IsGrowthMultiplier(c.id), Is.EqualTo(kind == "multiplier"), c.id);
                Assert.That(ControllerRules.IsGrowthBase(c.id), Is.EqualTo(kind == "base"), c.id);
            }
            // Start values of section 5: additive +1, base +12, multiplier x1.25.
            foreach (string id in new[] { "C51", "C56", "C57", "C60", "C61", "C129", "C132", "C134" }) Assert.That(ControllerRules.GrowthValue(cfg, id, new ControllerDynamicState()), Is.EqualTo(100), id);
            foreach (string id in new[] { "C55", "C59", "C62" }) Assert.That(ControllerRules.GrowthValue(cfg, id, new ControllerDynamicState()), Is.EqualTo(12), id);
            foreach (string id in new[] { "C54", "C58", "C100", "C125" }) Assert.That(ControllerRules.GrowthValue(cfg, id, new ControllerDynamicState()), Is.EqualTo(125), id);
            Assert.Throws<ArgumentException>(() => ControllerRules.GrowthValue(cfg, "C46", new ControllerDynamicState()));
            // Event sizes of section 5 in the unit of each card.
            var events = new Dictionary<string, int> { { "C51", 80 }, { "C54", 10 }, { "C55", 3 }, { "C56", 40 }, { "C57", 80 }, { "C58", 15 }, { "C59", 3 }, { "C60", 50 }, { "C61", 50 }, { "C62", 1 }, { "C100", 4 } /* p1.1.3: per gold of the sold card */, { "C125", 20 }, { "C129", 250 }, { "C132", 250 }, { "C134", 40 } };
            foreach (var pair in events) Assert.That(cfg.Controller(pair.Key).parameters.growthEvent, Is.EqualTo(pair.Value), pair.Key);
            // Catch-up per later cycle: additive 0.5, base 6 points, multiplier 0.1.
            Assert.That(cfg.growthCatchupPerCycle.additive, Is.EqualTo(50)); Assert.That(cfg.growthCatchupPerCycle.@base, Is.EqualTo(6)); Assert.That(cfg.growthCatchupPerCycle.multiplier, Is.EqualTo(10));
        }

        // ---- Section 6: cultivation cards ----

        [Test]
        public void V111_Cultivation_TheLeftmostCardWithoutSlotlessRidesForFree()
        {
            // A ordinary card, B cultivation + slotless, C cultivation, D cultivation: B is free by its enchantment,
            // C by the cultivation place, D takes a slot: A and D = 2 ordinary slots.
            ControllerInstance a = Card("C46", 1), b = Card("C26", 2, "slotless"), c = Card("C38", 3), d = Card("C122", 4);
            Assert.That(ControllerRules.FreeCultivationInstanceId(new[] { a, b, c, d }, cfg), Is.EqualTo("c3"));
            Assert.That(ControllerRules.OrdinaryUsed(new[] { a, b, c, d }, cfg), Is.EqualTo(2));
            // D dragged to the left of C: now D rides for free; the count stays 2.
            Assert.That(ControllerRules.FreeCultivationInstanceId(new[] { a, b, d, c }, cfg), Is.EqualTo("c4"));
            Assert.That(ControllerRules.OrdinaryUsed(new[] { a, b, d, c }, cfg), Is.EqualTo(2));
            // C sold: D is the leftmost again. No cultivation card without slotless: nobody rides for free.
            Assert.That(ControllerRules.FreeCultivationInstanceId(new[] { a, b, d }, cfg), Is.EqualTo("c4")); Assert.That(ControllerRules.OrdinaryUsed(new[] { a, b, d }, cfg), Is.EqualTo(1));
            Assert.That(ControllerRules.FreeCultivationInstanceId(new[] { a, b }, cfg), Is.Null); Assert.That(ControllerRules.OrdinaryUsed(new[] { a, b }, cfg), Is.EqualTo(1));
            // A destroyed card no longer counts; C125 left the cultivation list.
            c.alive = false; Assert.That(ControllerRules.FreeCultivationInstanceId(new[] { a, c, d }, cfg), Is.EqualTo("c4")); c.alive = true;
            Assert.That(ControllerRules.OrdinaryUsed(new[] { Card("C125", 1), Card("C46", 2) }, cfg), Is.EqualTo(2));
            Assert.That(cfg.controllers.Where(x => x.isCultivation).Select(x => x.id), Is.EqualTo(new[] { "C07", "C15", "C26", "C36", "C37", "C38", "C115", "C117", "C118", "C119", "C120", "C121", "C122", "C123", "C124", "C126", "C127" }));
            // Equipment limits use the same count: five ordinary cards plus one cultivation card fit five slots, a second one does not.
            var full = new[] { Card("C46", 1), Card("C50", 2), Card("C01", 3), Card("C03", 4), Card("C02", 5), Card("C38", 6) };
            Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(full, cfg));
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(full.Concat(new[] { Card("C122", 7) }), cfg));
        }

        [TestCase(0, 1)]
        [TestCase(3, 1)]   // a third rewritten face is not yet worth anything
        [TestCase(4, 2)]
        [TestCase(23, 6)]
        [TestCase(24, 7)]  // the cap: +6
        public void V111_Cultivation_SalePriceGainsOnePerFourRewrittenFaces(int faces, int expectedPrice)
        {
            // C26 costs 3: the p1.1.0 sale price is max(1, floor(3 / 2)) = 1.
            var card = Card("C26", 1); card.state.cultivationFacesChanged = faces;
            Assert.That(ControllerRules.SalePrice(card, cfg), Is.EqualTo(expectedPrice));
            // Full price (C140): 3 + the same bonus.
            Assert.That(ControllerRules.SalePrice(card, cfg, true), Is.EqualTo(3 + expectedPrice - 1));
        }

        [Test]
        public void V111_Cultivation_CountIsBoundedAndOnlyForCultivationCards()
        {
            var over = Card("C26", 1); over.state.cultivationFacesChanged = 25; Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { over }, cfg));
            var wrong = Card("C46", 1); wrong.state.cultivationFacesChanged = 4; Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { wrong }, cfg));
            // A card that is not a cultivation card sells as before: C46 costs 5 -> 2.
            Assert.That(ControllerRules.SalePrice(Card("C46", 1), cfg), Is.EqualTo(2));
        }

        [Test]
        public void V111_FacePlans_C36AndC37TouchTheFirstThreeDiceAndNameEverySource()
        {
            // Capacity 5, four dice: both C36 trigger, indices 0-2, net +2, one binding per source.
            var four = Score(Snap("5B,2B,6B,1R", "", Cards("C36", "C36"))).afterScorePlan;
            Assert.That(four.growthIndices, Is.EqualTo(new[] { 0, 1, 2 })); Assert.That(four.growthNetDelta, Is.EqualTo(2));
            Assert.That(four.cultivationSourceBindings.Select(b => b.abilityId + ":" + b.emitterId + ":" + b.stateOwnerId), Is.EqualTo(new[] { "C36:c1:c1", "C36:c2:c2" }));
            // Two dice: the third index is ignored.
            Assert.That(Score(Snap("5B,2B", "", Cards("C36"))).afterScorePlan.growthIndices, Is.EqualTo(new[] { 0, 1 }));
            // C36 and C37 cancel: net 0, both sources are still named.
            var net = Score(Snap("5B,2B,6B", "", Cards("C37", "C36"))).afterScorePlan;
            Assert.That(net.growthNetDelta, Is.Zero); Assert.That(net.cultivationSourceBindings.Select(b => b.abilityId), Is.EqualTo(new[] { "C37", "C36" }));
            // RULES_DELTA 4.6: capacity 5 and five submitted dice still meet the minimum of 2.
            Assert.That(Score(Snap("5B,2B,6B,1R,3B", "", Cards("C36"))).afterScorePlan.growthIndices, Is.EqualTo(new[] { 0, 1, 2 }));
            // Order of the older rewrites: C07, C26, C36/C37 in card order, C15, C38; one entry for C38 however many copies.
            var order = Score(Snap("2B,5B", "", Cards("C38", "C37", "C36", "C07", "C38"))).afterScorePlan;
            Assert.That(order.cultivationSourceBindings.Select(b => b.abilityId + ":" + b.emitterId), Is.EqualTo(new[] { "C07:c4", "C37:c2", "C36:c3", "C38:c1" }));
            Assert.That(order.copyFirstToSecond, Is.True); Assert.That(order.blueSpreadIndices, Is.EqualTo(new[] { 0, 1 }));
            // A mimic of C36 is its own source and credits the copied card.
            var mimic = Score(Snap("5B,2B,6B", "", Cards("C41", "C36"))).afterScorePlan;
            Assert.That(mimic.growthNetDelta, Is.EqualTo(2)); Assert.That(mimic.cultivationSourceBindings.Select(b => b.emitterId + ">" + b.stateOwnerId), Is.EqualTo(new[] { "c1>c2", "c2>c2" }));
        }

        private static string[] Changes(ScoreBreakdown b) => b.afterScorePlan.faceChanges.Select(f => f.sourceId + ":" + f.stateOwnerId + ":" + f.dieId + ":" + f.faceId + ":" + f.kind + ":" + f.amount + ":" + (f.text ?? "")).ToArray();

        [Test]
        public void V111_FacePlans_OfTheSubmitCultivationCards()
        {
            // C117: the up faces of the first and the last submitted die turn gold; a single die only once.
            Assert.That(Changes(Score(Snap("2B,3B,4B", "", Card("C117", 1)))), Is.EqualTo(new[] { "C117:c1:d0:F02:gold:1:", "C117:c1:d2:F04:gold:1:" }));
            Assert.That(Changes(Score(Snap("2B", "", Card("C117", 1)))), Is.EqualTo(new[] { "C117:c1:d0:F02:gold:1:" }));
            // C119: first die shows 6, the first two other faces by id (F01, F02) become 6; last die shows 3, F01 and F02 become 3.
            Assert.That(Changes(Score(Snap("6B,5B,3B", "", Card("C119", 1)))), Is.EqualTo(new[] { "C119:c1:d0:F01:pipSet:6:", "C119:c1:d0:F02:pipSet:6:", "C119:c1:d2:F01:pipSet:3:", "C119:c1:d2:F02:pipSet:3:" }));
            // Fewer than two faces differ: only those.
            var few = Snap("6B", "", Card("C119", 1)); foreach (var f in few.dice[0].permanentFacesCopy.Where(f => f.faceId != "F03")) f.permanentPip = 6; few.dice[0].permanentSixFaceSum = 33;
            Assert.That(Changes(Score(few)), Is.EqualTo(new[] { "C119:c1:d0:F03:pipSet:6:" }));
            // C122: every submitted up face is set to 5.
            Assert.That(Changes(Score(Snap("1R,5B", "", Card("C122", 1)))), Is.EqualTo(new[] { "C122:c1:d0:F01:pipSet:5:", "C122:c1:d1:F05:pipSet:5:" }));
            // C123 by the frozen physical pip: 1 plans +1, 2 and 3 nothing, 4 to 6 plan -2.
            Assert.That(Changes(Score(Snap("1R,2B,3B,4R,6B", "", Card("C123", 1)))), Is.EqualTo(new[] { "C123:c1:d0:F01:pipDelta:1:", "C123:c1:d3:F04:pipDelta:-2:", "C123:c1:d4:F06:pipDelta:-2:" }));
            // C124: weight +2 on every submitted up face. C126: +2 pips on every pool die's up face.
            Assert.That(Changes(Score(Snap("2B,3B", "", Card("C124", 1)))), Is.EqualTo(new[] { "C124:c1:d0:F02:weightDelta:2:", "C124:c1:d1:F03:weightDelta:2:" }));
            Assert.That(Changes(Score(Snap("2B", "pool=4R+6B", Card("C126", 1)))), Is.EqualTo(new[] { "C126:c1:p0:F04:pipDelta:2:", "C126:c1:p1:F06:pipDelta:2:" }));
            // C127: every hand of at least two dice (here the second of the stage) copies pip, colour, texture and gold
            // of the first up face to the last one; the weight is not part of the plan.
            Assert.That(Changes(Score(Snap("4Rg,2B", "ordinal=1", Card("C127", 1)))), Is.EqualTo(new[] { "C127:c1:d1:F02:pipSet:4:", "C127:c1:d1:F02:color:0:red", "C127:c1:d1:F02:texture:0:none", "C127:c1:d1:F02:gold:1:" }));
            Assert.That(Changes(Score(Snap("4R", "", Card("C127", 1)))), Is.Empty);
            // C125 is a growth multiplier now and plans no face change. A mimic's change credits the copied card.
            Assert.That(Changes(Score(Snap("2B,3B", "", Card("C125", 1)))), Is.Empty);
            Assert.That(Changes(Score(Snap("2B", "", Cards("C41", "C122")))), Is.EqualTo(new[] { "C122:c2:d0:F02:pipSet:5:", "C122:c2:d0:F02:pipSet:5:" }));
        }

        // ---- Section 7.3: glass ----

        [Test]
        public void V111_Glass_TriplesTheDieAndListsTheSubmittedGlassDiceForTheBreakDraw()
        {
            var b = Score(Snap("2Bx,3B,4Bx", "pool=6R"));
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 6, 3, 12 })); Assert.That(b.afterScorePlan.glassRiskDieIds, Is.EqualTo(new[] { "d0", "d2" }));
            // A sealed glass die is still at risk.
            Assert.That(Score(Snap("2Bx,3B", "boss=B05")).afterScorePlan.glassRiskDieIds, Is.EqualTo(new[] { "d0" }));
            Assert.That(Score(Snap("2B,3B", "")).afterScorePlan.glassRiskDieIds, Is.Empty);
            Assert.That(cfg.glassBreakPercent, Is.EqualTo(15)); Assert.That(cfg.glassContributionMultiplier, Is.EqualTo(3));
        }

        // ---- Section 10: boss modifiers that disable cards ----
        // p1.1.2 retired the positional disabling of B25, B29 and B37 (docs/specs/v112/RULES_DELTA.md 3.3, 3.5); the
        // candidates of the per-hand draw are covered by V112BossModifierTests (registered in docs/specs/v112/TEST_CHANGES.md).

        // ---- Section 13: the explanation ----

        [Test]
        public void V111_Explanation_OneAdditiveLineThatExpandsIntoItsEntries()
        {
            // +0.5 (gold), +2 (C46), +1.5 (its score enchantment): the line is x5. Base 5, scatter, mixed: 25.
            var s = Snap("2Rg,3B", "", Card("C46", 1, "mult2")); var b = Score(s); var trace = ScoreExplanation.Build(s, b, cfg);
            Assert.That(trace.global.Select(x => x.kind), Is.EqualTo(new[] { "unused_rolls", "hand", "red_group", "additive", "floor" }));
            var line = trace.global.Single(x => x.kind == "additive");
            Assert.That(line.operation, Is.EqualTo("×")); Assert.That(line.before, Is.EqualTo("5")); Assert.That(line.operand, Is.EqualTo("5")); Assert.That(line.after, Is.EqualTo("25"));
            Assert.That(line.entries.Select(e => e.kind + ":" + e.amount100), Is.EqualTo(new[] { "gold:50", "controller:200", "enchantment:150" }));
            Assert.That(trace.global.Where(x => x.kind != "additive").All(x => x.entries == null), Is.True);
            // No gold step on the die any more.
            Assert.That(trace.dice[0].steps, Is.Empty); Assert.That(b.score, Is.EqualTo("25"));
            // Nothing to add: the line is still shown, as x1.
            var plain = Snap("2R,3B", ""); var empty = ScoreExplanation.Build(plain, Score(plain), cfg).global.Single(x => x.kind == "additive");
            Assert.That(empty.operand, Is.EqualTo("1")); Assert.That(empty.entries, Is.Empty);
            // Controller factors follow the additive line; item and boss factors come last before the floor.
            var full = Snap("2Rg,3B", "boss=B26", Card("C46", 1, "mult2"), Card("C09", 2)); full.scoreItemMultiplier = 2;
            Assert.That(ScoreExplanation.Build(full, Score(full), cfg).global.Select(x => x.kind), Is.EqualTo(new[] { "unused_rolls", "hand", "red_group", "additive", "controller", "item", "boss", "floor" }));
        }

        [TestCase("total")]
        [TestCase("amount")]
        [TestCase("order")]
        [TestCase("missing")]
        [TestCase("colour", TestName = "V115_Explanation_RejectsColourInTheAdditiveBreakdown")]
        public void V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(string tamper)
        {
            var s = Snap("2Bg,3B", "", Card("C46", 1, "mult2")); var b = ScoreCalculator.Evaluate(s, cfg);
            // RULES_DELTA 2.1: A contains gold 50, C46 200 and enchantment 150 in that order. Blue goes in H.
            Assert.That(b.additiveEntries.Select(e => e.kind), Is.EqualTo(new[] { "gold", "controller", "enchantment" }));
            switch (tamper)
            {
                case "total": b.additiveTotal100++; break;
                case "amount": b.additiveEntries[0].amount100 = 60; b.additiveTotal100 += 10; break;
                case "order": Array.Reverse(b.additiveEntries); break;
                case "missing": b.additiveTotal100 -= b.additiveEntries[2].amount100; b.additiveEntries = b.additiveEntries.Take(2).ToArray(); break;
                case "colour":
                    b.additiveEntries = new[] { new AdditiveEntry { kind = "color", abilityId = "all_blue", dieIndex = -1, amount100 = 100 } }.Concat(b.additiveEntries).ToArray();
                    b.additiveTotal100 += 100;
                    break;
            }
            Assert.Throws<ArgumentException>(() => ScoreExplanation.Build(s, b, cfg));
        }

        // ---- Section 12.3: the configuration contract ----

        [Test]
        public void V111_Config_RejectsOldKeysMissingContentAndChangedLists()
        {
            string json = File.ReadAllText(DataPath("P0Config.json"));
            // A leftover p1.1.0 key is an unknown field.
            string old = json.Replace("\"goldAdd100\": 50,", "\"goldContributionMultiplier\": 2, \"goldAdd100\": 50,"); Assert.That(old, Is.Not.EqualTo(json));
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(old));
            string oldParameter = json.Replace("\"additivePerController100\": 60", "\"perControllerUnits2\": 1"); Assert.That(oldParameter, Is.Not.EqualTo(json));
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(oldParameter));
            Func<GameConfig> read = () => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json));
            var c = read(); c.consumables = c.consumables.Where(i => i.id != "I13").ToArray(); Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); c.Controller("C125").isCultivation = true; Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); var table = c.Controller("C53").parameters.factorUnits2; int swap = table[0]; table[0] = table[1]; table[1] = swap; Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); c.redRewards.Single(r => r.count == 2).factor100 = 175; Assert.Throws<InvalidOperationException>(() => c.Validate());
            // p1.1.2: B29 no longer reads an amount; a per-hand disable needs a positive one.
            c = read(); c.Modifier("B25").amount = 0; Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); c.difficulties[0].normalTargets[1] = "241"; Assert.Throws<InvalidOperationException>(() => c.Validate()); // v1.1.5: targets live in difficulties (TEST_CHANGES T-001)
            c = read(); c.difficulties[0].normalTargets[0] = "161"; Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); c.shop.uniqueControllerIds = c.shop.uniqueControllerIds.Take(18).ToArray(); Assert.Throws<InvalidOperationException>(() => c.Validate());
            c = read(); c.Controller("C56").parameters.growthKind = "multiplier"; Assert.Throws<InvalidOperationException>(() => c.Validate());
            Assert.DoesNotThrow(() => read().Validate());
        }

        [Test]
        public void V111_Config_VersionContentAndCardIdentity()
        {
            // RULES_DELTA 5 and 9: p1.1.5, schema 11. Three new cards give 150 + 3 controllers and 184 + 3 items.
            // p1.1.6 (RULES_DELTA v116 1): p1.1.6, schema 12; the cards and the content count stay.
            // p1.1.7 (RULES_DELTA v117 1; T-103): p1.1.7, schema 13; the cards and the content count stay.
            // p1.2.0 (RULES_DELTA v12 1; T-201): p1.2.0, schema 14; the cards and the content count stay.
            Assert.That(cfg.configVersion, Is.EqualTo("p1.2.0")); Assert.That(cfg.saveSchemaVersion, Is.EqualTo(14));
            Assert.That(cfg.controllers.Length, Is.EqualTo(153)); Assert.That(cfg.consumables.Length, Is.EqualTo(13)); Assert.That(cfg.activeContentCount, Is.EqualTo(187));
            Assert.That(cfg.maxHandLevel, Is.EqualTo(12)); Assert.That(cfg.maxColorLevel, Is.EqualTo(12)); Assert.That(cfg.goldAdd100, Is.EqualTo(50));
            // The removed cards are not valid instances; the new ones are.
            foreach (string id in new[] { "C78", "C79", "C90", "C128", "C145" }) Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card(id, 1) }, cfg, true), id);
            foreach (string id in new[] { "C154", "C155", "C156", "C157", "C158", "C159", "C160", "C161" }) Assert.DoesNotThrow(() => ControllerRules.ValidateEquipment(new[] { Card(id, 1) }, cfg), id);
            Assert.Throws<ArgumentException>(() => ControllerRules.ValidateEquipment(new[] { Card("C162", 1) }, cfg, true));
            // C154 is not a scoring card: it never triggers and cannot carry a scoring enchantment.
            Assert.That(Score(Snap("2B,3R", "", Card("C154", 1))).triggeredSourceIds, Is.Empty);
            Assert.That(ControllerRules.IsEnchantmentLegal("C154", "mult2", cfg), Is.False); Assert.That(ControllerRules.IsEnchantmentLegal("C155", "mult2", cfg), Is.True); Assert.That(ControllerRules.IsEnchantmentLegal("C156", "base10", cfg), Is.True);
            // RULES_DELTA 4.2 and 5: the 24 prior unique cards plus C159.
            Assert.That(cfg.controllers.Where(c => ControllerRules.IsUniqueController(c.id, cfg)).Select(c => c.id), Is.EqualTo(new[] { "C02", "C09", "C31", "C33", "C41", "C42", "C47", "C53", "C54", "C58", "C71", "C74", "C82", "C86", "C87", "C89", "C100", "C101", "C103", "C125", "C130", "C138", "C142", "C149", "C151", "C155", "C157", "C158", "C159" })); // p1.1.6 (RULES_DELTA v116 5-a): + C74, C82, C86, C149 (29 cards, in card order)
            var owned = Cards("C53", "C49");
            Assert.That(ControllerRules.OwnsUniqueController(owned, "C53", cfg), Is.True); Assert.That(ControllerRules.OwnsUniqueController(owned, "C49", cfg), Is.False); Assert.That(ControllerRules.OwnsUniqueController(owned, "C02", cfg), Is.False);
            owned[0].alive = false; Assert.That(ControllerRules.OwnsUniqueController(owned, "C53", cfg), Is.False);
        }
    }
}
