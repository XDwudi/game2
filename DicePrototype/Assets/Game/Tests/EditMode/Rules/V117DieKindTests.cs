using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 2.1, 2.3, 4, 6): the two kinds of dice, the configuration of the kinds, the
    /// sets and the traits, and the probability vectors of eight-sided dice. The vectors are worked out by hand: the exact
    /// share of each side, rounded down to millionths, the missing millionths to the largest remainders (the lower face id on
    /// a tie).
    /// </summary>
    public sealed class V117DieKindTests
    {
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        private static GameConfig Read() => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(DataPath("P0Config.json"))));
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }
        private static void Rejects(Action<GameConfig> edit, string why)
        {
            var c = Read(); edit(c); var e = Assert.Throws<InvalidOperationException>(() => c.Validate(), why); Assert.That(e.Message, Does.Contain(why));
        }

        // ---- 2.1 ----

        [Test] public void V117_AStandardDieOfEitherKind()
        {
            Func<string, string> text = kind => string.Join(" ", DiceFactory.StandardFaces(cfg.DieKind(kind)).Select(f => f.faceId + ":" + f.permanentPip + (f.baseColor == "red" ? "r" : "b") + f.baseWeight + (f.isGold ? "$" : "") + (f.texture == "none" ? "" : f.texture)));
            Assert.That(text("d6"), Is.EqualTo("F01:1r1 F02:2b1 F03:3b1 F04:4r1 F05:5b1 F06:6b1"));
            Assert.That(text("d8"), Is.EqualTo("E01:1r1 E02:2b1 E03:3b1 E04:4r1 E05:5b1 E06:6b1 E07:7r1 E08:8b1"));
            Assert.That(DiceFactory.CreateStandard(cfg, 1).faces.Select(f => f.faceId + f.permanentPip + f.baseColor), Is.EqualTo(DiceFactory.StandardFaces(cfg.DieKind("d6")).Select(f => f.faceId + f.permanentPip + f.baseColor)));
            Assert.That(cfg.HighestPip, Is.EqualTo(8)); Assert.That(cfg.maxPipValue, Is.EqualTo(6), "6-b: the maximum of a six-sided die");
        }
        [Test] public void V117_TheOppositeOfSideKIsSideNPlusOneMinusK()
        {
            Assert.That(new[] { "F01", "F02", "F03", "F04", "F05", "F06" }.Select(cfg.Opposite), Is.EqualTo(new[] { "F06", "F05", "F04", "F03", "F02", "F01" }));
            Assert.That(new[] { "E01", "E02", "E03", "E04", "E05", "E06", "E07", "E08" }.Select(cfg.Opposite), Is.EqualTo(new[] { "E08", "E07", "E06", "E05", "E04", "E03", "E02", "E01" }));
            foreach (string bad in new[] { "F07", "F00", "E09", "E00", "G01", "F1", "E011", "e01", "", null }) { Assert.Throws<ArgumentException>(() => cfg.Opposite(bad), bad); Assert.Throws<ArgumentException>(() => cfg.KindOfFace(bad), bad); }
        }
        /// <summary>2.1-a: the kind is read from the face ids, in whatever order; anything but one whole set of ids is refused.</summary>
        [Test] public void V117_TheKindOfADieIsItsFaceIds()
        {
            var six = DiceFactory.StandardFaces(cfg.DieKind("d6")); var eight = DiceFactory.StandardFaces(cfg.DieKind("d8"));
            Assert.That(cfg.KindOf(six).id, Is.EqualTo("d6")); Assert.That(cfg.KindOf(eight.Reverse().ToArray()).id, Is.EqualTo("d8"));
            Assert.That((cfg.MaxPip(new DieInstance { faces = six }), cfg.MaxPip(new DieInstance { faces = eight })), Is.EqualTo((6, 8)));
            Assert.That((cfg.KindOfFace("F06").id, cfg.KindOfFace("E08").id, cfg.MaxPipOfFace("F01"), cfg.MaxPipOfFace("E01")), Is.EqualTo(("d6", "d8", 6, 8)));
            foreach (var bad in new[] { null, new FaceState[0], six.Take(5).ToArray(), eight.Take(6).ToArray(), six.Concat(eight.Skip(6)).ToArray(), six.Take(5).Concat(eight.Take(1)).ToArray(), eight.Take(7).Concat(eight.Take(1)).ToArray(), six.Concat(six.Take(2)).ToArray(), new FaceState[] { null } })
                Assert.Throws<InvalidOperationException>(() => cfg.KindOf(bad));
        }
        /// <summary>2.1-c, 7-c: pips from 1 to the highest of the kind.</summary>
        [Test] public void V117_ASideCarriesPipsOfItsKind()
        {
            Action<string, int, bool> check = (kind, pip, legal) =>
            {
                var faces = DiceFactory.StandardFaces(cfg.DieKind(kind)); faces[2].permanentPip = pip;
                if (legal) Assert.DoesNotThrow(() => cfg.ValidateFaces(faces), kind + pip); else Assert.Throws<InvalidOperationException>(() => cfg.ValidateFaces(faces), kind + pip);
            };
            check("d8", 8, true); check("d8", 7, true); check("d8", 1, true); check("d8", 9, false); check("d8", 0, false); check("d6", 6, true); check("d6", 7, false); check("d6", 8, false);
        }

        // ---- 2.3: probability vectors ----

        private static FaceState[] Eight(GameConfig cfg, Action<FaceState[]> edit = null) { var f = DiceFactory.StandardFaces(cfg.DieKind("d8")); edit?.Invoke(f); return f; }
        private static int[] Repeat(int value, int count) => Enumerable.Repeat(value, count).ToArray();

        [Test] public void V117_AStandardEightSidedDieIsEven()
            => Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg), false, false, cfg), Is.EqualTo(Repeat(125000, 8)));

        /// <summary>2.3-b: smooth, the opposite side x0.8, every other x1.04 (the textured side too): 0.8 / 8.08 = 9.90099%, 1.04 / 8.08 =
        /// 12.87129%. Rough: 1.2 / 7.92 = 15.15152%, 0.96 / 7.92 = 12.12121%.</summary>
        [Test] public void V117_TexturesOnAnEightSidedDie()
        {
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => f[0].texture = "smooth"), false, false, cfg), Is.EqualTo(new[] { 128713, 128713, 128713, 128713, 128713, 128713, 128712, 99010 }));
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => f[2].texture = "rough"), false, false, cfg), Is.EqualTo(new[] { 121212, 121212, 121212, 121212, 121212, 151516, 121212, 121212 }));
            // Smooth on E1 and rough on E8: E8 0.8 x 0.96 = 0.768, E1 1.04 x 1.2 = 1.248, the six others 1.04 x 0.96 = 0.9984; together 8.0064: 15.58753%, 9.59233%, 12.47002%.
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => { f[0].texture = "smooth"; f[7].texture = "rough"; }), false, false, cfg), Is.EqualTo(new[] { 155876, 124700, 124700, 124700, 124700, 124700, 124700, 95924 }));
        }

        /// <summary>2.3-a: the weights 1, 1, 1, 1, 1, 1, 2, 5 of thirteen.</summary>
        [Test] public void V117_UnequalWeightsOnAnEightSidedDie()
        {
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => { f[6].baseWeight = 2; f[7].baseWeight = 5; }), false, false, cfg), Is.EqualTo(new[] { 76923, 76923, 76923, 76923, 76923, 76923, 153846, 384616 }));
            // With E8 smooth, its opposite E1 weighs 0.8 and the others 1.04 times their weight: 0.8 + 1.04 x 12 = 13.28.
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => { f[6].baseWeight = 2; f[7].baseWeight = 5; f[7].texture = "smooth"; }), false, false, cfg), Is.EqualTo(new[] { 60241, 78313, 78313, 78313, 78313, 78313, 156627, 391567 }));
        }

        /// <summary>2.3-c: I04 weighs the sides with the highest pip of the die's own kind x1.5; I05 the 1s, as before.</summary>
        [Test] public void V117_TheHighItemLooksAtTheHighestPipOfTheKind()
        {
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg), true, false, cfg), Is.EqualTo(Repeat(117647, 7).Concat(new[] { 176471 }))); // 1.5 / 8.5
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => f[7].permanentPip = 6), true, false, cfg), Is.EqualTo(Repeat(125000, 8)), "a 6 is not the highest of an eight-sided die");
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => f[6].permanentPip = 8), true, false, cfg), Is.EqualTo(Repeat(111111, 6).Concat(new[] { 166667, 166667 })));
            Assert.That(ProbabilityCalculator.BuildUnits(DiceFactory.StandardFaces(cfg.DieKind("d6")), true, false, cfg), Is.EqualTo(Repeat(153846, 5).Concat(new[] { 230770 })), "six-sided as before: 1.5 / 6.5");
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg), false, true, cfg), Is.EqualTo(new[] { 176471 }.Concat(Repeat(117647, 7))));
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg), true, true, cfg), Is.EqualTo(new[] { 166667 }.Concat(Repeat(111111, 6)).Concat(new[] { 166667 })), "both items: 1.5 / 9");
        }

        /// <summary>2.3-e: C34 moves 25 points of probability from 1-3 to 4 and above, the same to every target pip; C35 from 4 and
        /// above to 1-3.</summary>
        [Test] public void V117_TheProbabilityCardsOnAnEightSidedDie()
        {
            // 37.5% - 25% = 12.5% on three sides: 4.16667% each; the five targets 12.5% + 5%.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, false, cfg, 25), Is.EqualTo(new[] { 41667, 41667, 41666, 175000, 175000, 175000, 175000, 175000 }));
            // Two sources ask for 50 points; only 37.5 are there.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, false, cfg, 50), Is.EqualTo(new[] { 0, 0, 0, 200000, 200000, 200000, 200000, 200000 }));
            // C35: 62.5% - 25% on five sides: 7.5% each; the three targets 12.5% + 8.33333%.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, false, cfg, -25), Is.EqualTo(new[] { 208334, 208333, 208333, 75000, 75000, 75000, 75000, 75000 }));
            // The same through the sources: C34, C35 and both, which cancel out.
            Func<string, int[]> cards = ids => ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, false, cfg, ProbabilityCalculator.NetBiasPoints(cfg, ControllerRules.ResolveSources(V117Hand.Cards(ids), null, null, null)));
            Assert.That(cards("C34"), Is.EqualTo(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, false, cfg, 25))); Assert.That(cards("C34 C35"), Is.EqualTo(Repeat(125000, 8)));
            // Six 8s, a 1 and a 2: all of their 25% goes to the one target pip and is shared by its sides.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg, f => { foreach (var x in f.Take(6)) x.permanentPip = 8; f[6].permanentPip = 1; f[7].permanentPip = 2; }), false, false, cfg, 25), Is.EqualTo(new[] { 166667, 166667, 166667, 166667, 166666, 166666, 0, 0 }));
            // A six-sided die as before: 8.33333% and 25%.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(DiceFactory.StandardFaces(cfg.DieKind("d6")), false, false, cfg, 25), Is.EqualTo(new[] { 83334, 83333, 83333, 250000, 250000, 250000 }));
        }

        /// <summary>9.1: two biases at once, and a bias on a textured die.</summary>
        [Test] public void V117_BiasesTogetherOnAnEightSidedDie()
        {
            // I04 and C34: 1 / 8.5 each and 1.5 / 8.5 for the 8; the three low sides give 25 of their 35.29412 points (3.43137% stay on each), each target gets 5.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), true, false, cfg, 25), Is.EqualTo(new[] { 34314, 34314, 34314, 167647, 167647, 167647, 167647, 226470 }));
            // I04 on a die with a smooth E1: the 8 weighs 0.8 x 1.5 = 1.2, the seven others 1.04: 14.15094% and 12.26415%.
            Assert.That(ProbabilityCalculator.BuildUnits(Eight(cfg, f => f[0].texture = "smooth"), true, false, cfg), Is.EqualTo(new[] { 122642, 122642, 122642, 122642, 122641, 122641, 122641, 141509 }));
            // I05 and C35: 1.5 / 8.5 for the 1; the five high sides (58.82353%) give 25 points (6.76471% stay on each), each target gets 8.33333.
            Assert.That(ProbabilityCalculator.BuildUnitsForBias(Eight(cfg), false, true, cfg, -25), Is.EqualTo(new[] { 259804, 200981, 200980, 67647, 67647, 67647, 67647, 67647 }));
        }

        /// <summary>2.3-a: the sampling walks the sides in the order of their ids.</summary>
        [Test] public void V117_SamplingAnEightSidedDieReachesEverySide()
        {
            var faces = Eight(cfg).Reverse().ToArray(); var units = ProbabilityCalculator.BuildUnits(faces, false, false, cfg); var rng = new GameRng(1); var seen = new int[9];
            for (int i = 0; i < 4000; i++) { var twin = new GameRng(rng.State); int expected = twin.NextIndex(cfg.probabilityUnits) / 125000 + 1; var side = ProbabilityCalculator.Sample(faces, units, rng, cfg); Assert.That(side.faceId, Is.EqualTo("E0" + expected)); Assert.That(rng.State, Is.EqualTo(twin.State)); seen[side.permanentPip]++; }
            Assert.That(seen.Skip(1).All(n => n > 380 && n < 620), Is.True, string.Join(",", seen));
        }

        // ---- 4, 6: the configuration ----

        [Test] public void V117_TheDieKindsAreTheOnesOfTheRules()
        {
            Func<DieKindDefinition, string> text = k => string.Join("|", k.id, k.faceIdPrefix, k.faceCount, k.maxPip, string.Join(",", k.redPips), string.Join("-", k.pipRange), string.Join("-", k.lowRange), string.Join("-", k.highRange), k.highSumThreshold, k.smallSumThreshold, k.maxRepeatThreshold, k.sameColorThreshold);
            Assert.That(cfg.dieKinds.Select(text), Is.EqualTo(new[] { "d6|F|6|6|1,4|1-6|1-3|4-6|24|13|3|5", "d8|E|8|8|1,4,7|1-8|1-4|5-8|40|22|3|6" }));
            Rejects(c => c.dieKinds = null, "Die kinds."); Rejects(c => c.dieKinds = c.dieKinds.Reverse().ToArray(), "Die kinds."); Rejects(c => c.dieKinds = c.dieKinds.Take(1).ToArray(), "Die kinds.");
            Rejects(c => c.dieKinds[0].highSumThreshold = 25, "d6 must equal generation"); Rejects(c => c.dieKinds[0].redPips = new[] { 1, 2 }, "d6 must equal diceDefinition"); Rejects(c => c.dieKinds[1].redPips = new[] { 1, 4 }, "d8 (RULES_DELTA 2.1).");
            Rejects(c => c.dieKinds[1].lowRange = new[] { 1, 3 }, "Die kind ranges: d8"); Rejects(c => c.dieKinds[1].maxPip = 7, "Die kind ranges: d8"); Rejects(c => c.dieKinds[1].smallSumThreshold = 41, "Die kind price thresholds: d8"); Rejects(c => c.dieKinds[1].sameColorThreshold = 9, "Die kind price thresholds: d8");
            Rejects(c => c.Controller("C34").parameters.targetPips = new[] { 4, 5, 6 }, "Probability target pips.");
        }

        /// <summary>4, 6-c, 6-d: the table of the seven sets, and what the configuration check refuses.</summary>
        [Test] public void V117_TheSevenStartingSets()
        {
            Func<StartingSetDie, string> die = d => string.Concat(d.faces.Select(f => f.pipValue + (f.colorId == "red" ? "r" : "b") + (f.isGold ? "$" : "")));
            Func<StartingSetDefinition, string> text = s => string.Join("|", s.id, s.displayName, s.traitControllerId, s.initialControllerSlots + "-" + s.maxOrdinaryControllerSlots, s.shopD8Percent, s.submitCapacityDelta, s.dice.Length, string.Join(" ", s.dice.Select(die).Distinct()));
            const string standard = "1r2b3b4r5b6b";
            Assert.That(cfg.startingSets.Select(text), Is.EqualTo(new[]
            {
                "std|标准骰组||5-7|0|0|5|" + standard, "red|赤红骰组|C25|3-5|0|0|5|1r2r3b4r5b6b", "elite|精兵骰组|C103|2-4|0|0|3|" + standard, // T-235
                // T-210 (RULES_DELTA v12 4): one card slot less, one submit cell more, and dice 1/6, 2/3, 2/3, 4/5, 4/5 (three different ones).
                "ladder|阶梯骰组|C83|2-5|0|1|5|1r1r1r6b6b6b 2b2b2b3b3b3b 4r4r4r5b5b5b", "pairs|成双骰组|C86|3-5|0|0|5|" + standard, // T-235
                "gold|黄金骰组|C89|2-5|0|0|5|1r2b3b4r5b6b$", "oct|八面骰组|C81|2-4|50|0|5|1r2b3b4r5b6b7r8b"
            }));
            Assert.That(cfg.startingSets.All(s => s.startControllerIds.Length == 0 && s.rollsPerHandDelta == 0 && s.colorLevels.all_blue == 0 && s.colorLevels.all_red == 0), Is.True, "4-d");
            Assert.That(string.Join(" ", cfg.StartingSet("ladder").dice.Select(d => d.faces[0].pipValue + "/" + d.faces[5].pipValue)), Is.EqualTo("1/6 2/3 2/3 4/5 4/5"));
            // 4-b: every side of a ladder die lies opposite the other pip.
            foreach (var d in cfg.StartingSet("ladder").dice.Select((x, i) => DiceFactory.CreateFromSet(cfg, i + 1, x))) foreach (var f in d.faces) Assert.That(d.faces.Single(x => x.faceId == cfg.Opposite(f.faceId)).permanentPip, Is.Not.EqualTo(f.permanentPip));
            // 4-c: the golden 6 has weight 1.
            foreach (var d in cfg.StartingSet("gold").dice.Select((x, i) => DiceFactory.CreateFromSet(cfg, i + 1, x))) Assert.That(d.faces.Select(f => f.faceId + f.isGold + f.baseWeight), Is.EqualTo(new[] { "F01False1", "F02False1", "F03False1", "F04False1", "F05False1", "F06True1" }));

            Rejects(c => c.startingSets = c.startingSets.Take(6).ToArray(), "Missing/wrong entry count."); Rejects(c => { var x = c.startingSets[1]; c.startingSets[1] = c.startingSets[2]; c.startingSets[2] = x; }, "Starting set order.");
            Rejects(c => c.StartingSet("std").traitControllerId = "C25", "The standard set must equal"); Rejects(c => c.StartingSet("std").shopD8Percent = 1, "The standard set must equal"); Rejects(c => c.StartingSet("std").dice[0].faces[5].isGold = true, "The standard set must equal");
            Rejects(c => c.StartingSet("std").initialControllerSlots = 4, "The standard set must equal");
            Rejects(c => c.StartingSet("red").traitControllerId = null, "Starting set trait: red"); Rejects(c => c.StartingSet("red").traitControllerId = "C999", "Starting set trait: red"); Rejects(c => c.StartingSet("red").startControllerIds = new[] { "C25" }, "Starting set trait: red");
            Rejects(c => c.StartingSet("oct").shopD8Percent = 101, "Starting set d8 share: oct"); Rejects(c => c.StartingSet("oct").shopD8Percent = -1, "Starting set d8 share: oct");
            Rejects(c => c.StartingSet("oct").dice[0].faces = c.StartingSet("oct").dice[0].faces.Take(7).ToArray(), "Starting set dice: oct"); Rejects(c => c.StartingSet("oct").dice[0].faces[0].pipValue = 9, "Starting set dice: oct"); Rejects(c => c.StartingSet("red").dice[0].faces[0].pipValue = 7, "Starting set dice: red");
            // 6-d: the other sets' slots only have to lie in range.
            var other = Read(); other.StartingSet("oct").initialControllerSlots = 1; other.StartingSet("oct").maxOrdinaryControllerSlots = 1; Assert.DoesNotThrow(() => other.Validate());
            Rejects(c => c.StartingSet("oct").initialControllerSlots = 0, "Starting set limits: oct"); Rejects(c => c.StartingSet("oct").maxOrdinaryControllerSlots = 1, "Starting set limits: oct"); /* T-235: one below its start */ Rejects(c => c.StartingSet("oct").maxOrdinaryControllerSlots = 8, "Starting set limits: oct");
        }

        /// <summary>7-a, 7-c: a trait keeps growth and nothing else, in whole steps of its own scored submissions; cards that need more
        /// are refused as a trait (a guard of this implementation, listed in R1_NOTES.md).</summary>
        [Test] public void V117_ACardThatNeedsMoreThanGrowthCannotBeATrait()
        {
            foreach (string id in new[] { "C25", "C103", "C83", "C86", "C89", "C81", "C02", "C11", "C14", "C84" }) Assert.That(ControllerRules.CanBeTrait(cfg, id), Is.True, id);
            foreach (string id in new[] { "C41", "C45", "C53", "C54", "C100", "C131", "C137", "C161", "C57", "C36", "C04", "", "C999" }) Assert.That(ControllerRules.CanBeTrait(cfg, id), Is.False, id);
            Rejects(c => c.StartingSet("red").traitControllerId = "C41", "Starting set trait: red");
        }

        /// <summary>The trait counts in the budgets and in the handbook like a card on the left; with C12 an eight-sided die leaves
        /// four even pips, so four pairs are possible again.</summary>
        [Test] public void V117_BudgetsAndTheHandbookReadTheTrait()
        {
            var none = new ControllerInstance[0];
            Assert.That(ControllerRules.SubmissionBudget(none, cfg, null, null, V117Hand.Trait("C101")), Is.EqualTo(cfg.submissionsPerStage - 1)); Assert.That(ControllerRules.SubmissionBudget(none, cfg), Is.EqualTo(cfg.submissionsPerStage));
            Assert.That(ControllerRules.Capacity(none, cfg, false, null, null, V117Hand.Trait("C21")), Is.EqualTo(ControllerRules.Capacity(V117Hand.Cards("C21"), cfg))); Assert.That(ControllerRules.HandCapacity(none, cfg, null, null, null, 0, false, out _, V117Hand.Trait("C21")), Is.EqualTo(6));
            Assert.That(HandbookRules.MinimumDice("straight", none, cfg, null, V117Hand.Trait("C29")), Is.EqualTo(4)); Assert.That(HandbookRules.MinimumDice("straight", none, cfg), Is.EqualTo(5));
            var levels = cfg.handDefinitions.Select(h => new HandLevel { handId = h.id }).ToArray(); var colors = cfg.colorDefinitions.Select(h => new HandLevel { handId = h.id }).ToArray();
            Func<int, string, HandbookRow> row = (highest, hand) => HandbookRules.Build(cfg, levels, colors, V117Hand.Cards("C12"), 8, 8, 8, highestPip: highest).Single(x => x.handId == hand);
            Assert.That((row(6, "four_pair").canForm, row(6, "four_pair").formReason), Is.EqualTo((false, "有“不要奇数”时只会出现 2、4、6，凑不成四对子"))); Assert.That(row(8, "four_pair").canForm, Is.True);
            Assert.That((row(8, "straight").canForm, row(8, "straight").formReason), Is.EqualTo((false, "有“不要奇数”时只会出现 2、4、6、8，凑不成顺子")));
        }
    }
}
