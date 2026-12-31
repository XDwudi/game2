using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.2 rules-layer examples of docs/specs/v112/RULES_DELTA.md sections 2, 3, 4 and 7, worked out by hand from the
    // rule text. Every expected value is derived in the comment next to it; none is copied from the scorer's output.
    //
    // Fixture conventions (as V111ScoringTests). Dice are written "4Rg,1Bx": pip, effective colour (R red, B blue), then
    // g = gold face up, x = glass die. Unless a test says otherwise: level 0 everywhere (RULES_DELTA 2: scatter x1, pair x2.5, two pair x4, trips x5,
    // full house x6, quads x8, five of a kind x12, straight x10; blue adds 1 to H, red adds 1.5), no rolls left, capacity
    // 5, 5 ordinary slots, 5 permanent dice, 3 rolls used, 3 submissions left, empty wallet. The red group of 0-2 dice is x1.
    public sealed class V112BossModifierTests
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
        private SubmissionDie Die(int index, string token)
        {
            int pip = token[0] - '0'; string color = token[1] == 'R' ? "red" : "blue"; string flags = token.Substring(2);
            var faces = DiceFactory.CreateStandard(cfg, 1).faces; var up = faces.Single(f => f.permanentPip == pip);
            up.baseColor = color; up.isGold = flags.Contains("g");
            return new SubmissionDie { dieId = "d" + index, faceId = up.faceId, currentPip = pip, currentColor = color, isGold = up.isGold, isGlass = flags.Contains("x"), permanentSixFaceSum = 21, permanentFacesCopy = faces, lifetime = "permanent" };
        }
        private SubmissionSnapshot Snap(string dice, string boss, params ControllerInstance[] cards)
        {
            var tokens = dice.Split(',');
            return new SubmissionSnapshot
            {
                configVersion = cfg.configVersion, capacity = Math.Max(5, tokens.Length), rollsRemaining = 0, rollsUsed = 3, submissionsRemainingBefore = 3,
                permanentDiceCount = 5, ordinaryControllerSlots = 5, stageKind = boss == "" ? "normal" : "boss", modifierId = boss, equippedControllers = cards,
                dice = tokens.Select((t, i) => Die(i, t)).ToArray()
            };
        }
        private static PoolDie[] Pool(params int[] pips) => pips.Select((p, i) => new PoolDie { dieId = "p" + i, faceId = "F0" + p, currentPip = p, currentColor = "blue" }).ToArray();
        private ScoreBreakdown Score(SubmissionSnapshot s)
        {
            string before = JsonUtility.ToJson(s);
            var result = ScoreCalculator.Evaluate(s, cfg);
            Assert.That(JsonUtility.ToJson(s), Is.EqualTo(before), "scoring must not change its input");
            Assert.That(ScoreExplanation.Build(s, result, cfg).global.Last().after, Is.EqualTo(result.score));
            return result;
        }
        private static string[] Factors(ScoreBreakdown b) => b.multiplierFactors.Select(f => f.abilityId + "=" + f.numerator + "/" + f.denominator).ToArray();
        private static HandLevel[] Levels(params string[] pairs) => pairs.Select(p => new HandLevel { handId = p.Split('=')[0], level = int.Parse(p.Split('=')[1]) }).ToArray();

        // ---- Section 4.1: SealHighest (B05) ----

        [Test]
        public void V112_SealHighest_SealsTheOneHighestDieAndTheLeftmostOnATie()
        {
            // 6,3,6,2 all blue: a pair of 6. The first 6 is sealed: B = 0 + 3 + 6 + 2 = 11; floor(11 x (2.5 + 1)) = 38.
            var b = Score(Snap("6B,3B,6B,2B", "B05"));
            Assert.That(b.sealedDice, Is.EqualTo(new[] { true, false, false, false })); Assert.That(b.pipSum, Is.EqualTo("11"));
            Assert.That(b.chosenGroupId, Is.EqualTo("pair"), "a sealed die still counts for the hand"); Assert.That(b.score, Is.EqualTo("38"));
            // 3,6,6: the first 6 is the second die.
            Assert.That(Score(Snap("3B,6B,6B", "B05")).sealedDice, Is.EqualTo(new[] { false, true, false }));
            // A single die is always the highest one.
            Assert.That(Score(Snap("2B", "B05")).sealedDice, Is.EqualTo(new[] { true }));
        }

        [Test]
        public void V112_SealHighest_ComparesEffectivePipsAndKeepsGoldAndRetriggers()
        {
            // C12 turns 5 into 6 before the comparison. The first 6 is sealed, so (0 + 6 + 2) x (2.5 + 1) = 28.
            var odd = Score(Snap("5B,6B,2B", "B05", Card("C12", 1)));
            Assert.That(odd.effectivePips, Is.EqualTo(new[] { 6, 6, 2 })); Assert.That(odd.sealedDice, Is.EqualTo(new[] { true, false, false })); Assert.That(odd.score, Is.EqualTo("28"));
            // RULES_DELTA 4.5 and 4.7: C67 repeats the sealed gold 6 and the 2. The 6 still contributes 0,
            // and its gold face adds 0.5 to A. (0 x 2 + 2 x 2) x (1 + 1) x (1 + 0.5) = 12.
            var gold = Score(Snap("6Bg,2B", "B05", Card("C67", 1)));
            Assert.That(gold.sealedDice, Is.EqualTo(new[] { true, false })); Assert.That(gold.pipRetriggers, Is.EqualTo(new[] { 1, 1 }));
            Assert.That(gold.pipContributions, Is.EqualTo(new long[] { 0, 2 })); Assert.That(gold.additiveTotal100, Is.EqualTo(50)); Assert.That(gold.score, Is.EqualTo("12"));
        }

        // ---- Section 4.3: LevelsDown (B24, B35) ----

        [Test]
        public void V112_LevelsDown_ReadsHandsAndColoursThreeLevelsLowerButNeverBelowZero()
        {
            // RULES_DELTA 2 and 7: trips at level 5 is read at 2 (5 + 2 x 1.5 = 8);
            // blue at level 4 is read at 1 (1 + 1 = 2). (4 + 4 + 4 + 2 + 1) x (8 + 2) = 150.
            var s = Snap("4B,4B,4B,2B,1B", "B24"); s.handLevels = Levels("trips=5"); s.colorLevels = Levels("all_blue=4");
            var b = Score(s); Assert.That(b.groupMult100, Is.EqualTo(800)); Assert.That(b.colorHandMult100, Is.EqualTo(200)); Assert.That(b.colorAdd100, Is.Zero); Assert.That(b.score, Is.EqualTo("150"));
            // Without the boss: floor(15 x ((5 + 5 x 1.5) + (1 + 4 x 1))) = 262.
            var free = Snap("4B,4B,4B,2B,1B", ""); free.handLevels = Levels("trips=5"); free.colorLevels = Levels("all_blue=4");
            Assert.That(Score(free).score, Is.EqualTo("262"));
            // A pair at level 2 is read at 0: (4 + 4) x (2.5 + 1) = 28.
            var low = Snap("4B,4B", "B24"); low.handLevels = Levels("pair=2"); Assert.That(Score(low).score, Is.EqualTo("28"));
        }

        [Test]
        public void V112_LevelsDown_CanChangeTheScoringGroupAndLeavesTheUpgradeCapToTheRealLevel()
        {
            // RULES_DELTA 2.3 and 7: trips at level 3 is 5 + 3 x 1.5 = 9.5, ahead of full house 6.
            // Read 3 lower, trips is 5, so full house wins. B = 16: 16 x (9.5 + 1) = 168 or 16 x (6 + 1) = 112.
            var s = Snap("4B,4B,4B,2B,2B", "B24"); s.handLevels = Levels("trips=3");
            var b = Score(s); Assert.That(b.chosenGroupId, Is.EqualTo("full_house")); Assert.That(b.score, Is.EqualTo("112"));
            var free = Snap("4B,4B,4B,2B,2B", ""); free.handLevels = Levels("trips=3");
            var f = Score(free); Assert.That(f.chosenGroupId, Is.EqualTo("trips")); Assert.That(f.score, Is.EqualTo("168"));
            // C43 asks for +1 on a five of a kind that really is at the cap (12): nothing is applied, although it scored at 9.
            var cap = Snap("4B,4B,4B,4B,4B", "B24", Card("C43", 1)); cap.handLevels = Levels("five_kind=12"); cap.previousPrimaryHandId = "five_kind";
            var c = Score(cap); Assert.That(c.groupMult100, Is.EqualTo(1200 + 400 * 9));
            Assert.That(c.afterScorePlan.upgradeRequested, Is.EqualTo(1)); Assert.That(c.afterScorePlan.upgradeApplied, Is.Zero);
            // B35 reads the levels 3 lower too.
            var final = Snap("4B,4B", "B35"); final.handLevels = Levels("pair=5"); Assert.That(Score(final).groupMult100, Is.EqualTo(250 + 100 * 2));
        }

        // ---- Section 4.5: MultiplierHalf (B29) ----

        [Test]
        public void V112_MultiplierHalf_HalvesEveryCardFactorAboveOneOnly()
        {
            // 2,3 all blue: C02 x3 becomes x2. 5 x (1 + 1) x 2 = 20, or 5 x (1 + 1) x 3 = 30 without the boss.
            Assert.That(Factors(Score(Snap("2B,3B", "B29", Card("C02", 1)))), Is.EqualTo(new[] { "C02=2/1" }));
            Assert.That(Score(Snap("2B,3B", "B29", Card("C02", 1))).score, Is.EqualTo("20")); Assert.That(Score(Snap("2B,3B", "", Card("C02", 1))).score, Is.EqualTo("30"));
            // C09 x2.5 -> x1.75; C54 at its start x1.25 -> x1.125; C49 without a 5 keeps x0.5.
            Assert.That(Factors(Score(Snap("2B,3B", "B29", Cards("C09", "C54", "C49")))), Is.EqualTo(new[] { "C09=7/4", "C54=9/8", "C49=1/2" }));
            // C71 with two 6s in the pool: (3/2)^2 = 9/4 is halved once as a whole: (9/4 + 1) / 2 = 13/8.
            var pool = Snap("2B,3B", "B29", Card("C71", 1)); pool.poolDice = Pool(6, 6);
            Assert.That(Factors(Score(pool)), Is.EqualTo(new[] { "C71=13/8" }));
            // A mimic of C02 is a second x2.
            Assert.That(Factors(Score(Snap("2B,3B", "B29", Cards("C41", "C02")))), Is.EqualTo(new[] { "C02=2/1", "C02=2/1" }));
        }

        [Test]
        public void V112_MultiplierHalf_LeavesTheItemFactorAndMarksHalvedStepsInTheExplanation()
        {
            // C02 x2 after halving, C49 x0.5 and the item x2: 5 x (1 + 1) x 2 x 0.5 x 2 = 20.
            var s = Snap("2B,3B", "B29", Cards("C02", "C49")); s.scoreItemMultiplier = 2;
            var b = Score(s); Assert.That(b.globalFactors.Select(f => f.numerator + "/" + f.denominator), Is.EqualTo(new[] { "2/1" })); Assert.That(b.score, Is.EqualTo("20"));
            var steps = ScoreExplanation.Build(s, b, cfg).global.Where(x => x.kind == "controller").ToArray();
            Assert.That(steps.Select(x => x.sourceId + ":" + (x.note ?? "")), Is.EqualTo(new[] { "C02:B29", "C49:" }), "only the halved factor is marked");
        }

        // ---- Section 4.7: BaseAddHalf (B39) ----

        [Test]
        public void V112_BaseAddHalf_HalvesEachAddRoundedDownAndKeepsPipsMultipliersAndTheRollBonus()
        {
            // 1 (glass), 4, 4 all blue: H = pair 2.5 + blue 1. Cards C10 (+15 on a 1), C17 (+9 on 1-3), C27 (+4 on
            // each of the first two dice of a paired pip), C50 (+10 on the last die) with a base enchantment (+15); v12 3.1, T-234.
            // Without the boss: die 1 = (1 + 15 + 9) x 3 = 75; base 75 + 8 + 18 + 15 = 116; 116 x (2.5 + 1) = 406.
            // With it: die 1 = (1 + 7 + 4) x 3 = 36; base 36 + (4 + 2) + (4 + 2 + 5) + 7 = 60; 60 x (2.5 + 1) = 210.
            var cards = new[] { Card("C10", 1), Card("C17", 2), Card("C27", 3), Card("C50", 4, "base10") };
            Assert.That(Score(Snap("1Bx,4B,4B", "", cards)).score, Is.EqualTo("406"));
            var s = Snap("1Bx,4B,4B", "B39", cards); var b = Score(s);
            Assert.That(b.pipContributions, Is.EqualTo(new long[] { 36, 6, 11 }));
            Assert.That(b.enchantBaseAdd, Is.EqualTo(7)); Assert.That(b.baseTotal, Is.EqualTo("60")); Assert.That(b.score, Is.EqualTo("210"));
            var trace = ScoreExplanation.Build(s, b, cfg);
            Assert.That(trace.dice[0].steps.Select(x => x.kind + ":" + x.operand + ":" + (x.note ?? "")), Is.EqualTo(new[] { "contribution:7:B39", "contribution:4:B39", "glass:3:" }));
            Assert.That(trace.dice[2].steps.Select(x => x.sourceId + ":" + x.operand + ":" + (x.note ?? "")), Is.EqualTo(new[] { "C27:2:B39", "C50:5:B39" }));
            Assert.That(trace.global.Where(x => x.kind == "controller_base" || x.kind == "enchantment_base").Select(x => x.operand + ":" + x.note), Is.EqualTo(new[] { "7:B39" }));
        }

        [Test]
        public void V112_BaseAddHalf_HalvesGrowthBaseCardsButNotTheRetriggerOrTheUnusedRolls()
        {
            // C55 starts at +12, halved to +6. The unused roll adds 3. (2 + 3 + 3 + 6) x (1 + 1) = 28.
            var s = Snap("2B,3B", "B39", Card("C55", 1)); s.rollsRemaining = 1;
            var b = Score(s); Assert.That(b.controllerBaseAdds.Single().amount, Is.EqualTo("6")); Assert.That(b.unusedRollBonus, Is.EqualTo(3)); Assert.That(b.score, Is.EqualTo("28"));
            // C66 repeats a 1 once; its halved contribution is 1 + 7 from C10. (1 + 7) x 2 x (1 + 1) = 32.
            var again = Score(Snap("1B", "B39", Cards("C10", "C66")));
            Assert.That(again.pipContributions, Is.EqualTo(new long[] { 8 })); Assert.That(again.pipSum, Is.EqualTo("16")); Assert.That(again.score, Is.EqualTo("32"));
        }

        // ---- Section 4.8: PipFlip (B40) ----

        [Test]
        public void V112_PipFlip_TurnsEveryFaceUpPipIntoSevenMinusItBeforeTheOtherPipChanges()
        {
            // 1,1,6,2 read as 6,6,1,5: (6 + 6 + 1 + 5) x (2.5 + 1) = 63.
            var b = Score(Snap("1B,1B,6B,2B", "B40"));
            Assert.That(b.effectivePips, Is.EqualTo(new[] { 6, 6, 1, 5 })); Assert.That(b.chosenGroupId, Is.EqualTo("pair")); Assert.That(b.score, Is.EqualTo("63"));
            // C144 (RULES_DELTA 4.3) sees 6,4,2 after the flip: (6 + 4 + 2) x (1 + 1) x (1 + 4) = 120.
            Assert.That(Score(Snap("1B,3B,5B", "B40", Card("C144", 1))).score, Is.EqualTo("120"));
            // C12 acts after the flip: 2 reads 5, then 6.
            Assert.That(Score(Snap("2B", "B40", Card("C12", 1))).effectivePips, Is.EqualTo(new[] { 6 }));
        }

        [Test]
        public void V112_PipFlip_ReadsThePoolFlippedAndLeavesPrintedPipReadersAlone()
        {
            // C72 adds 3 x the pool pip sum: pool 1 + 2 reads 6 + 5 = 11 -> +33. Die 3 reads 4: (4 + 33) x (1 + 1) = 74.
            var pool = Snap("3B", "B40", Card("C72", 1)); pool.poolDice = Pool(1, 2);
            Assert.That(Score(pool).baseTotal, Is.EqualTo("37")); Assert.That(Score(pool).score, Is.EqualTo("74"));
            // C94 adds the printed opposite pip of the face that is up. A 1 is up (opposite 6): it reads 6 and adds 6 -> 12.
            var mirror = Score(Snap("1B", "B40", Card("C94", 1)));
            Assert.That(mirror.pipContributions, Is.EqualTo(new long[] { 12 })); Assert.That(Score(Snap("1B", "", Card("C94", 1))).pipContributions, Is.EqualTo(new long[] { 7 }));
            // C137 sees the flipped 6: one match adds 1 and retriggers once (RULES_DELTA 4.4, v12 3.4; T-234).
            var star = Card("C137", 1); star.state.starPip = 6;
            var matched = Score(Snap("1B", "B40", star));
            Assert.That(matched.additiveEntries.Any(e => e.abilityId == "C137" && e.amount100 == 100), Is.True);
            Assert.That(matched.pipRetriggers, Is.EqualTo(new[] { 1 }));
        }

        // ---- Section 4.4: candidates of DisableRandomPerHand ----

        [Test]
        public void V112_HandDisableCandidates_AreTheLiveCardsInRowOrderWithoutTheStageList()
        {
            var row = new[] { Card("C38", 1), Card("C46", 2, "slotless"), Card("C02", 3), Card("C50", 4) }; row[2].alive = false;
            Assert.That(ControllerRules.HandDisableCandidates(row, null), Is.EqualTo(new[] { "c1", "c2", "c4" }));
            Assert.That(ControllerRules.HandDisableCandidates(row, new[] { "c2" }), Is.EqualTo(new[] { "c1", "c4" }));
            Assert.That(ControllerRules.HandDisableCandidates(Array.Empty<ControllerInstance>(), null), Is.Empty);
            // No modifier disables a card for the whole stage any more.
            foreach (var m in cfg.bossModifiers) Assert.That(ControllerRules.DisabledBy(row, cfg, m.id), Is.Empty, m.id);
            // A cultivation card rides for free whether it is disabled or not.
            Assert.That(ControllerRules.OrdinaryUsed(row.Take(2), cfg), Is.EqualTo(0));
        }

        // ---- Sections 2, 3 and 7.2: the configuration ----

        [Test]
        public void V112_Config_HasThe31ModifiersWithWindowsAndHints()
        {
            Assert.That(cfg.configVersion, Is.EqualTo("p1.2.0")); Assert.That(cfg.saveSchemaVersion, Is.EqualTo(14)); // RULES_DELTA 9; p1.2.0 (RULES_DELTA v12 1; T-201)
            Assert.That(cfg.removedBossModifierIds, Is.EqualTo(new[] { "B01", "B03", "B04", "B07", "B08", "B14", "B15", "B18", "B23" }));
            Assert.That(cfg.bossModifiers.Length, Is.EqualTo(31)); Assert.That(cfg.bossModifiers.Count(m => m.IsFinal), Is.EqualTo(9));
            Assert.That(cfg.bossModifiers.All(m => !string.IsNullOrWhiteSpace(m.hint)), Is.True);
            Assert.That(GameConfig.ModifierEffects, Does.Not.Contain("DisableLeftmost")); Assert.That(GameConfig.ModifierEffects, Does.Not.Contain("DisableRarity"));
            // Section 3: windows of a few of them, and the counts per cycle after the W6 window fixes (B10 1-1, B40 2-2, B28 3-5).
            Func<string, string> window = id => cfg.Modifier(id).minCycle + "-" + cfg.Modifier(id).maxCycle;
            Assert.That(new[] { "B20", "B21", "B28", "B19", "B11", "B40", "B25", "B34" }.Select(window), Is.EqualTo(new[] { "1-2", "1-3", "3-5", "5-7", "2-7", "2-2", "2-5", "8-8" }));
            Assert.That(Enumerable.Range(1, 7).Select(c => cfg.bossModifiers.Count(m => !m.IsFinal && m.minCycle <= c && c <= m.maxCycle)), Is.EqualTo(new[] { 8, 15, 14, 11, 8, 5, 5 }));
            Assert.That(cfg.Modifier("B11").amount, Is.EqualTo(160)); Assert.That(cfg.Modifier("B31").amount, Is.EqualTo(250)); Assert.That(cfg.Modifier("B32").amount, Is.EqualTo(2));
            Assert.That(cfg.Modifier("B35").effects, Is.EqualTo(new[] { "GrowthHalf", "LevelsDown" })); Assert.That(cfg.Modifier("B37").effects, Is.EqualTo(new[] { "EnchantSilence", "SealHighest" }), "W6, user 2026-11-29: 万籁俱寂 second version");
            Assert.That(cfg.bossModifiers.Where(m => !m.IsFinal).Select(m => m.tier), Is.EqualTo(cfg.bossModifiers.Where(m => !m.IsFinal).Select(m => m.minCycle == 1 ? 1 : m.minCycle <= 3 ? 2 : 3)));
            Assert.That(() => cfg.Modifier("B01"), Throws.ArgumentException);
        }

        [TestCase("window")]
        [TestCase("tier")]
        [TestCase("final")]
        [TestCase("retired")]
        [TestCase("levels")]
        [TestCase("amount")]
        [TestCase("hint")]
        [TestCase("target")]
        [TestCase("thin")]
        public void V112_Config_RejectsBrokenModifiers(string broken)
        {
            Func<GameConfig> read = () => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(DataPath("P0Config.json"))));
            var c = read();
            switch (broken)
            {
                case "window": c.Modifier("B20").maxCycle = 0; break;
                case "tier": c.Modifier("B20").tier = 2; break;
                case "final": c.Modifier("B31").maxCycle = 7; break;
                case "retired": c.removedBossModifierIds = c.removedBossModifierIds.Skip(1).ToArray(); break;
                case "levels": c.Modifier("B28").effects = new[] { "ZeroLevels", "LevelsDown" }; break;
                case "amount": c.Modifier("B25").amount = 0; break;
                case "hint": c.Modifier("B40").hint = " "; break;
                case "target": c.difficulties[0].normalTargets[5] = "4001"; break; // v1.1.5 (TEST_CHANGES T-001)
                case "thin": foreach (var m in c.bossModifiers.Where(m => !m.IsFinal && m.maxCycle == 7)) m.maxCycle = 6; break;
            }
            Assert.Throws<InvalidOperationException>(() => c.Validate(), broken);
            Assert.DoesNotThrow(() => read().Validate());
        }
    }
}
